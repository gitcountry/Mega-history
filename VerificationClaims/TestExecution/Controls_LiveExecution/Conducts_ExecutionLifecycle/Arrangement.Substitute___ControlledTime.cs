//◆ Scope: Provides case-local time and deliberate timer delivery independent of host speed.
//◆ Best-known arts: injected time; deterministic callback delivery; explicit resource lifetime.
//◇ Minimal sufficiency: the pinned TimeProvider abstraction already models this; no scheduler library is added.
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Mega.Tests.TestExecution.Controls_LiveExecution.Conducts_ExecutionLifecycle
{
    //◇ JustifyNonobviousChoice:
    //◇   Choice:     Keep a locked case-local clock with raw units distinct from stored units.
    //◇   Because:    Concurrent cases use independent instances and timestamp conversions cannot pass by coincidence.
    internal sealed class ControlledTime : TimeProvider
    {
        //◆ Invariant:    One raw tick is one millisecond. The persisted unit is 100 ns.
        internal const long RawTicksPerSecond = 1000L;
        private readonly object _custody = new object();
        private readonly List<ControlledTimer> _timers = new List<ControlledTimer>();
        private long _timestamp;
        private DateTimeOffset _utc = new DateTimeOffset(2026, 10, 31, 18, 0, 0, TimeSpan.Zero);

        public override long TimestampFrequency { get { return RawTicksPerSecond; } }

        public override long GetTimestamp()
        { lock (_custody) { return _timestamp; } }

        public override DateTimeOffset GetUtcNow()
        { lock (_custody) { return _utc; } }

        internal void StartAt(long rawTimestamp)
        {
            lock (_custody)
            {
                _timestamp = rawTimestamp;
                _utc = _utc.Add(TimeSpan.FromTicks(rawTimestamp * (TimeSpan.TicksPerSecond / RawTicksPerSecond)));
            }
        }

        internal void Advance(TimeSpan by)
        {
            lock (_custody)
            {
                _timestamp += by.Ticks / (TimeSpan.TicksPerSecond / RawTicksPerSecond);
                _utc = _utc.Add(by);
            }
        }

        //◆ BoundInference:
        //◆   From:       Scripted timer creation refusal.
        //◆   Warrants:   The arranged host could not provide a timer.
        //◆   LeavesOpen: A product outcome.
        internal bool CreateTimerThrows { get; set; }

        public override ITimer CreateTimer(TimerCallback callback, object state, TimeSpan dueTime, TimeSpan period)
        {
            if (CreateTimerThrows) throw new InvalidOperationException("this host granted no timer");
            ControlledTimer timer = new ControlledTimer(callback, state);
            lock (_custody) { _timers.Add(timer); }
            timer.Change(dueTime, period);
            return timer;
        }

        internal int TimerCount { get { lock (_custody) { return _timers.Count; } } }

        internal ControlledTimer TimerAt(int index)
        { lock (_custody) { return _timers[index]; } }

        //◆ Invariant:    Deliver one wake per enabled timer on the calling thread. Withhold a wake by leaving it
        //◆               unfired.
        internal int FireEnabledTimers()
        {
            ControlledTimer[] snapshot = Snapshot();
            int fired = 0;
            for (int index = 0; index < snapshot.Length; index++)
                if (snapshot[index].Fire()) fired++;
            return fired;
        }

        internal bool AllTimersDisposed()
        {
            ControlledTimer[] snapshot = Snapshot();
            for (int index = 0; index < snapshot.Length; index++)
                if (!snapshot[index].Disposed) return false;
            return true;
        }

        internal int DisposeCount()
        {
            ControlledTimer[] snapshot = Snapshot();
            int disposals = 0;
            for (int index = 0; index < snapshot.Length; index++) disposals += snapshot[index].Disposals;
            return disposals;
        }

        private ControlledTimer[] Snapshot()
        { lock (_custody) { return _timers.ToArray(); } }

        //◆ BoundInference:
        //◆   From:       Recorded re-arm values.
        //◆   Warrants:   Exactly what the owner requested, including an excessive or missing re-arm.
        internal sealed class ControlledTimer : ITimer
        {
            private readonly TimerCallback _callback;
            private readonly object _state;
            private readonly List<TimeSpan> _asked = new List<TimeSpan>();
            private bool _enabled;

            internal ControlledTimer(TimerCallback callback, object state)
            { _callback = callback; _state = state; }

            internal bool Disposed { get; private set; }
            internal int Disposals { get; private set; }
            internal int Fires { get; private set; }
            internal TimeSpan DueTime { get; private set; }
            internal TimeSpan Period { get; private set; }
            internal int ChangeCount { get { return _asked.Count; } }
            internal TimeSpan AskedAt(int index) { return _asked[index]; }

            public bool Change(TimeSpan dueTime, TimeSpan period)
            {
                if (Disposed) return false;
                DueTime = dueTime;
                Period = period;
                _asked.Add(dueTime);
                _enabled = dueTime != Timeout.InfiniteTimeSpan;
                return true;
            }

            //◆ Invariant:    A disabled or disposed timer delivers nothing. A one-shot remains enabled in this fake
            //◆               until changed.
            internal bool Fire()
            {
                if (Disposed || !_enabled) return false;
                Fires++;
                _callback(_state);
                return true;
            }

            public void Dispose()
            {
                Disposals++;
                Disposed = true;
                _enabled = false;
            }

            public ValueTask DisposeAsync()
            {
                Dispose();
                return default(ValueTask);
            }
        }
    }
}
