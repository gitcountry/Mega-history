//◆ Supplies one case-local clock and its timers so wakes are delivered deliberately, never by host speed.
//◆ Best-known arts: injected time; deterministic callback delivery; explicit resource lifetime.
//◇ Minimal sufficiency: the pinned TimeProvider abstraction already models this; no scheduler library is added.
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Mega.Tests.TestExecution.Controls_LiveExecution.Conducts_ExecutionLifecycle
{
    //◆ Neutral mechanics only: it holds no product knowledge and each case owns its own instance.
    //◆ Its raw timestamp unit is deliberately NOT the persisted 100 ns unit, so a body that confuses a raw
    //◆ TimeProvider timestamp with a persisted monotonic coordinate cannot pass by coincidence.
    //◇ Its own state is locked because one case deliberately records faults from overlapping threads; without
    //◇ that, the substitute itself would be the race rather than the subject.
    internal sealed class ControlledTime : TimeProvider
    {
        //◆ One raw tick is one millisecond, so raw ticks and persisted 100 ns units differ by 10 000.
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

        //◆ Start from a nonzero origin so a body that stamps zero or default cannot match a real reading.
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

        //◆ A host that cannot hand out a timer at all: the platform's own refusal, with no product meaning here.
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

        //◆ Deliver one wake to every enabled timer created so far, on the calling thread: an undelivered wake is
        //◆ simply not fired, which is how a timer that never arrives is arranged.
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

        //◆ Retains exactly what its owner asked for, so an owner that rearms at a hot interval, far past its cut
        //◆ or not at all is visible instead of being hidden behind an eventual fire.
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

            //◆ A disabled or disposed timer delivers nothing; a one-shot stays enabled until its owner changes it,
            //◆ so a rearming owner keeps receiving wakes exactly as it asked.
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
