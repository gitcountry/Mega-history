// ◆ A controlled clock for the final wait: readings move only when the case advances them or a timer is armed.
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Mega.Tests.TestExecutionReview.Serves_ReviewReads.Waits_ForFinalReadiness
{
    // [Constraint] an armed timer moves the reading by its due time and fires once, at once, so a Delay completes in
    //   logical time with no real sleep; with HoldTimers set it is armed and never fires, so only a withdrawal ends it.
    internal sealed class SteppingClock : TimeProvider
    {
        private static readonly DateTimeOffset Origin = new DateTimeOffset(2026, 10, 26, 12, 0, 0, TimeSpan.Zero);
        private readonly object _gate = new object();
        private readonly List<TimeSpan> _armed = new List<TimeSpan>();
        private long _ticks;

        internal bool HoldTimers { get; set; }

        internal TimeSpan Elapsed { get { return TimeSpan.FromTicks(Interlocked.Read(ref _ticks)); } }

        internal TimeSpan[] Armed { get { lock (_gate) return _armed.ToArray(); } }

        public override long TimestampFrequency { get { return TimeSpan.TicksPerSecond; } }

        public override long GetTimestamp() { return Interlocked.Read(ref _ticks); }

        public override DateTimeOffset GetUtcNow() { return Origin + Elapsed; }

        internal void Advance(TimeSpan by) { Interlocked.Add(ref _ticks, by.Ticks); }

        public override ITimer CreateTimer(TimerCallback callback, object state, TimeSpan dueTime, TimeSpan period)
        {
            if (callback == null) throw new ArgumentNullException(nameof(callback));
            lock (_gate) _armed.Add(dueTime);
            if (!HoldTimers)
            {
                Advance(dueTime);
                callback(state);
            }
            return new InertTimer();
        }

        private sealed class InertTimer : ITimer
        {
            public bool Change(TimeSpan dueTime, TimeSpan period) { return true; }
            public void Dispose() { }
            public ValueTask DisposeAsync() { return default(ValueTask); }
        }
    }
}
