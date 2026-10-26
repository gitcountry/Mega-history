// ◆ A manual clock for this unit's wake Lifetimes: readings move only by Advance, and every timer is recorded (its
//   changes, disposals and their order) and fires only when a case delivers it.
using System;
using System.Collections.Generic;
using System.Threading;

namespace Mega.Tests.TestExecution.Controls_LiveExecution.Conducts_ExecutionLifecycle
{
    // [Constraint] Deliver runs, on the calling thread, the callback of each armed timer whose due reading was reached;
    //   DeliverEarly runs every armed timer's callback now (an early or spurious wake). A delivered timer is disarmed
    //   first, like a one-shot timer. BeforeCreate runs inside CreateTimer before the timer exists, BeforeChange inside
    //   Change before it applies, BeforeReading inside GetTimestamp before the reading, and BeforeFrequency inside
    //   TimestampFrequency (every elapsed-time conversion reads it), each on the calling thread and outside this
    //   clock's lock, so a case can act exactly there. It decides nothing. A Change after disposal is recorded and
    //   throws ObjectDisposedException, as a disposed runtime timer does.
    internal sealed class WakeClock : TimeProvider
    {
        private readonly object _gate = new object();
        private readonly List<WakeTimer> _timers = new List<WakeTimer>();
        private long _now = 1000000000L;

        internal Action BeforeCreate { get; set; }
        internal Action<WakeTimer> BeforeChange { get; set; }
        internal Action BeforeReading { get; set; }
        internal Action BeforeFrequency { get; set; }

        internal int Created { get { lock (_gate) return _timers.Count; } }

        internal WakeTimer Timer(int index)
        {
            lock (_gate) return _timers[index];
        }

        internal void Advance(TimeSpan by)
        {
            lock (_gate) _now += by.Ticks;
        }

        internal int Deliver()
        {
            return Fire(false);
        }

        internal int DeliverEarly()
        {
            return Fire(true);
        }

        public override long TimestampFrequency
        {
            get
            {
                Action before = BeforeFrequency;
                if (before != null) before();
                return TimeSpan.TicksPerSecond;
            }
        }

        public override long GetTimestamp()
        {
            Action before = BeforeReading;
            if (before != null) before();
            lock (_gate) return _now;
        }

        public override DateTimeOffset GetUtcNow()
        {
            return new DateTimeOffset(2026, 10, 25, 0, 0, 0, TimeSpan.Zero);
        }

        public override ITimer CreateTimer(TimerCallback callback, object state, TimeSpan dueTime, TimeSpan period)
        {
            if (callback == null) throw new ArgumentNullException(nameof(callback));
            Action before = BeforeCreate;
            if (before != null) before();
            lock (_gate)
            {
                var timer = new WakeTimer(this, callback, state);
                _timers.Add(timer);
                timer.Set(dueTime, _now);
                return timer;
            }
        }

        private int Fire(bool early)
        {
            var due = new List<WakeTimer>();
            lock (_gate)
            {
                foreach (WakeTimer timer in _timers)
                {
                    if (timer.Armed && (early || timer.DueAt <= _now))
                    {
                        timer.Armed = false;
                        due.Add(timer);
                    }
                }
            }
            foreach (WakeTimer timer in due) timer.Fire();
            return due.Count;
        }

        internal sealed class WakeTimer : ITimer
        {
            private readonly WakeClock _clock;
            private readonly TimerCallback _callback;
            private readonly object _state;
            private readonly List<string> _events = new List<string>();
            private readonly List<TimeSpan> _dues = new List<TimeSpan>();

            internal WakeTimer(WakeClock clock, TimerCallback callback, object state)
            {
                _clock = clock;
                _callback = callback;
                _state = state;
            }

            internal bool Armed { get; set; }
            internal long DueAt { get; private set; }
            internal int Disposals { get { lock (_clock._gate) return Count("Dispose"); } }
            internal int Changes { get { lock (_clock._gate) return Count("Change"); } }
            internal bool ChangedAfterDisposal { get; private set; }
            internal IReadOnlyList<string> Events { get { lock (_clock._gate) return _events.ToArray(); } }
            internal IReadOnlyList<TimeSpan> Dues { get { lock (_clock._gate) return _dues.ToArray(); } }

            // [Constraint] Runs the callback as a delivered timer would, also after disposal (a callback already queued
            //   when the timer was disposed may still begin).
            internal void Fire()
            {
                _callback(_state);
            }

            internal void Set(TimeSpan dueTime, long now)
            {
                Armed = dueTime != Timeout.InfiniteTimeSpan;
                DueAt = Armed ? now + dueTime.Ticks : long.MaxValue;
            }

            public bool Change(TimeSpan dueTime, TimeSpan period)
            {
                Action<WakeTimer> before = _clock.BeforeChange;
                if (before != null) before(this);
                lock (_clock._gate)
                {
                    if (Count("Dispose") > 0)
                    {
                        ChangedAfterDisposal = true;
                        throw new ObjectDisposedException(nameof(WakeTimer));
                    }
                    _events.Add("Change");
                    _dues.Add(dueTime);
                    Set(dueTime, _clock._now);
                }
                return true;
            }

            public void Dispose()
            {
                lock (_clock._gate)
                {
                    _events.Add("Dispose");
                    Armed = false;
                }
            }

            public System.Threading.Tasks.ValueTask DisposeAsync()
            {
                Dispose();
                return default(System.Threading.Tasks.ValueTask);
            }

            private int Count(string name)
            {
                int count = 0;
                foreach (string e in _events)
                {
                    if (e == name) count++;
                }
                return count;
            }
        }
    }
}
