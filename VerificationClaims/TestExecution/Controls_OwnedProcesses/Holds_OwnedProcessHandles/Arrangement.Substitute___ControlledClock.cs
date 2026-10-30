// ◆ A manual test clock for cases that wait: readings move only by Advance, every timer is recorded and fires only
//   when the test delivers it, timer creation, arming and disposal can each be refused on demand, and one chosen
//   thread's next reading can be held until the test resumes it.
using System;
using System.Collections.Generic;
using System.Threading;

namespace Mega.Tests.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles
{
    // [Constraint] A refused step throws InvalidOperationException with this clock's message for it; a refused
    //   disposal still disarms the timer before it throws. DeliverEarly stands for an early or spurious wake: it
    //   runs every armed timer's callback whether or not its due reading has been reached.
    // [Constraint] Delayed timer delivery: Advance moves readings and delivers nothing; Deliver runs, on the test's
    //   thread, the callback of each armed timer whose due reading has been reached, once. A held reading blocks the
    //   chosen thread inside GetTimestamp, before it returns, until Resume or this clock's watchdog; other threads
    //   keep reading meanwhile.
    internal sealed class ControlledClock : TimeProvider
    {
        private static readonly TimeSpan Watchdog = TimeSpan.FromSeconds(10);
        private readonly object _gate = new object();
        private readonly List<HeldTimer> _timers = new List<HeldTimer>();
        private long _now = 1000000000L;
        private int _holdThread;
        private bool _held;
        private bool _resumed;
        internal const string ArmingRefused = "the test clock refuses to arm a timer";
        internal const string DisposalRefused = "the test clock refuses to dispose a timer";
        private bool _refuseTimers;
        private bool _refuseArming;
        private bool _refuseDisposal;
        private bool _holdCreation;
        private int _created;

        // [Constraint] How many timers callers created on this clock, delivered or not.
        internal int ArmedTimers { get { lock (_gate) return _created; } }

        // [Constraint] How many created timers are armed now: not disposed, not yet delivered, with a finite due time.
        internal int PendingTimers
        {
            get
            {
                lock (_gate)
                {
                    int pending = 0;
                    foreach (HeldTimer timer in _timers)
                    {
                        if (timer.Armed) pending++;
                    }
                    return pending;
                }
            }
        }

        internal void RefuseTimers(bool refuse)
        {
            lock (_gate) _refuseTimers = refuse;
        }

        internal void RefuseArming(bool refuse)
        {
            lock (_gate) _refuseArming = refuse;
        }

        internal void RefuseDisposal(bool refuse)
        {
            lock (_gate) _refuseDisposal = refuse;
        }

        // [Constraint] While held, CreateTimer blocks (up to this clock's watchdog) before it creates or refuses.
        internal void HoldTimerCreation(bool hold)
        {
            lock (_gate)
            {
                _holdCreation = hold;
                Monitor.PulseAll(_gate);
            }
        }

        // [Constraint] Runs every armed timer's callback outside this clock's lock, due or not, and answers how many.
        internal int DeliverEarly()
        {
            var armed = new List<HeldTimer>();
            lock (_gate)
            {
                foreach (HeldTimer timer in _timers)
                {
                    if (timer.Armed)
                    {
                        timer.Armed = false;
                        armed.Add(timer);
                    }
                }
            }
            foreach (HeldTimer timer in armed) timer.Fire();
            return armed.Count;
        }

        internal void Advance(TimeSpan by)
        {
            lock (_gate) _now += by.Ticks;
        }

        internal void HoldNextReadingOf(Thread thread)
        {
            HoldNextReadingOf(thread.ManagedThreadId);
        }

        internal void HoldNextReadingOf(int managedThreadId)
        {
            lock (_gate)
            {
                _holdThread = managedThreadId;
                _held = false;
                _resumed = false;
            }
        }

        // [Constraint] True once the chosen thread is blocked in its held reading, false at the watchdog.
        internal bool AwaitHeld()
        {
            DateTime deadline = DateTime.UtcNow + Watchdog;
            lock (_gate)
            {
                while (!_held)
                {
                    TimeSpan left = deadline - DateTime.UtcNow;
                    if (left <= TimeSpan.Zero) return false;
                    Monitor.Wait(_gate, left);
                }
                return true;
            }
        }

        internal void Resume()
        {
            lock (_gate)
            {
                _resumed = true;
                Monitor.PulseAll(_gate);
            }
        }

        // [Constraint] Runs each due armed timer's callback outside this clock's lock and answers how many ran.
        internal int Deliver()
        {
            var due = new List<HeldTimer>();
            lock (_gate)
            {
                foreach (HeldTimer timer in _timers)
                {
                    if (timer.Armed && timer.DueAt <= _now)
                    {
                        timer.Armed = false;
                        due.Add(timer);
                    }
                }
            }
            foreach (HeldTimer timer in due) timer.Fire();
            return due.Count;
        }

        public override long TimestampFrequency { get { return TimeSpan.TicksPerSecond; } }

        public override long GetTimestamp()
        {
            lock (_gate)
            {
                if (_holdThread != 0 && _holdThread == Environment.CurrentManagedThreadId)
                {
                    _holdThread = 0;
                    _held = true;
                    Monitor.PulseAll(_gate);
                    DateTime deadline = DateTime.UtcNow + Watchdog;
                    while (!_resumed && DateTime.UtcNow < deadline) Monitor.Wait(_gate, deadline - DateTime.UtcNow);
                }
                return _now;
            }
        }

        public override DateTimeOffset GetUtcNow()
        {
            return new DateTimeOffset(2026, 10, 25, 0, 0, 0, TimeSpan.Zero);
        }

        public override ITimer CreateTimer(TimerCallback callback, object state, TimeSpan dueTime, TimeSpan period)
        {
            if (callback == null) throw new ArgumentNullException(nameof(callback));
            lock (_gate)
            {
                DateTime deadline = DateTime.UtcNow + Watchdog;
                while (_holdCreation && DateTime.UtcNow < deadline) Monitor.Wait(_gate, deadline - DateTime.UtcNow);
                if (_refuseTimers) throw new InvalidOperationException("the test clock refuses to create a timer");
                var timer = new HeldTimer(this, callback, state);
                _timers.Add(timer);
                _created++;
                timer.Set(dueTime, _now);
                return timer;
            }
        }

        private sealed class HeldTimer : ITimer
        {
            private readonly ControlledClock _clock;
            private readonly TimerCallback _callback;
            private readonly object _state;

            internal HeldTimer(ControlledClock clock, TimerCallback callback, object state)
            {
                _clock = clock;
                _callback = callback;
                _state = state;
            }

            internal bool Armed { get; set; }
            internal bool Disposed { get; private set; }
            internal long DueAt { get; private set; }

            internal void Set(TimeSpan dueTime, long now)
            {
                Armed = !Disposed && dueTime != Timeout.InfiniteTimeSpan;
                DueAt = Armed ? now + dueTime.Ticks : long.MaxValue;
            }

            internal void Fire()
            {
                _callback(_state);
            }

            public bool Change(TimeSpan dueTime, TimeSpan period)
            {
                lock (_clock._gate)
                {
                    if (_clock._refuseArming) throw new InvalidOperationException(ArmingRefused);
                    Set(dueTime, _clock._now);
                }
                return true;
            }

            public void Dispose()
            {
                lock (_clock._gate)
                {
                    Disposed = true;
                    Armed = false;
                    if (_clock._refuseDisposal) throw new InvalidOperationException(DisposalRefused);
                }
            }

            public System.Threading.Tasks.ValueTask DisposeAsync()
            {
                Dispose();
                return default(System.Threading.Tasks.ValueTask);
            }
        }
    }
}
