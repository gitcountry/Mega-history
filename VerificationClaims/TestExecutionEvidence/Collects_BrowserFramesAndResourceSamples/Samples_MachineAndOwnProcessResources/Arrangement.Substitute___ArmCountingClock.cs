// ◆ Controlled clock for the sampling loop: FakeTimeProvider readings the case moves, and timers whose callbacks run
//   only when the case delivers them, after it has set the time; each finite arming (the loop's last step before it
//   waits) is counted, so a case moves time only once the loop waits.
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Time.Testing;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Samples_MachineAndOwnProcessResources
{
    internal sealed class ArmCountingClock : FakeTimeProvider
    {
        private static readonly TimeSpan Watchdog = TimeSpan.FromSeconds(30);
        private readonly object _gate = new object();
        private readonly List<ManualTimer> _timers = new List<ManualTimer>();
        private int _arms;
        private bool _throwOnNextTimestamp;

        internal ArmCountingClock(DateTimeOffset start) : base(start) { }

        internal int Arms { get { lock (_gate) return _arms; } }

        // [Constraint] when set, disposing a timer (after it is removed) throws, as a faulting timer disposal would.
        internal bool ThrowOnTimerDispose { get; set; }

        // [Constraint] when set, arming a timer with a finite due time throws, as a faulting timer would.
        internal bool ThrowOnArm { get; set; }

        // [Constraint] true once every timer created on this clock is disposed (the loop disposes its one timer as its
        //   activity ends); a reading only, it closes nothing. False at the watchdog.
        internal bool AwaitNoTimers()
        {
            DateTime limit = DateTime.UtcNow + Watchdog;
            lock (_gate)
            {
                while (_timers.Count > 0)
                {
                    TimeSpan left = limit - DateTime.UtcNow;
                    if (left <= TimeSpan.Zero) return false;
                    Monitor.Wait(_gate, left);
                }
                return true;
            }
        }

        // [Constraint] true once at least `count` finite armings happened; false at the watchdog.
        internal bool AwaitArms(int count)
        {
            DateTime limit = DateTime.UtcNow + Watchdog;
            lock (_gate)
            {
                while (_arms < count)
                {
                    TimeSpan left = limit - DateTime.UtcNow;
                    if (left <= TimeSpan.Zero) return false;
                    Monitor.Wait(_gate, left);
                }
                return true;
            }
        }

        // [Constraint] moves the readings by `by`, then delivers every armed timer's callback once (a late timer when
        //   `by` passes more than one due time).
        internal void AdvanceAndDeliver(TimeSpan by)
        {
            Advance(by);
            ManualTimer[] armed;
            lock (_gate) armed = _timers.ToArray();
            foreach (ManualTimer timer in armed) timer.Deliver();
        }

        // [Constraint] when set, the next timestamp reading throws once (then the flag clears), as a faulting clock
        //   read would.
        internal bool ThrowOnNextTimestamp
        {
            get { lock (_gate) return _throwOnNextTimestamp; }
            set { lock (_gate) _throwOnNextTimestamp = value; }
        }

        public override long GetTimestamp()
        {
            lock (_gate)
            {
                if (_throwOnNextTimestamp)
                {
                    _throwOnNextTimestamp = false;
                    throw new InvalidOperationException("the controlled clock's timestamp read failed");
                }
            }
            return base.GetTimestamp();
        }

        public override ITimer CreateTimer(TimerCallback callback, object state, TimeSpan dueTime, TimeSpan period)
        {
            var timer = new ManualTimer(callback, state, this);
            lock (_gate) _timers.Add(timer);
            timer.Change(dueTime, period);
            return timer;
        }

        private void Armed()
        {
            lock (_gate)
            {
                _arms++;
                Monitor.PulseAll(_gate);
            }
        }

        private void Disposed(ManualTimer timer)
        {
            lock (_gate)
            {
                _timers.Remove(timer);
                Monitor.PulseAll(_gate);
            }
        }

        private sealed class ManualTimer : ITimer
        {
            private readonly TimerCallback _callback;
            private readonly object _state;
            private readonly ArmCountingClock _clock;
            private bool _armed;

            internal ManualTimer(TimerCallback callback, object state, ArmCountingClock clock) { _callback = callback; _state = state; _clock = clock; }

            internal void Deliver()
            {
                bool armed;
                lock (this)
                {
                    armed = _armed;
                    _armed = false;
                }
                if (armed) _callback(_state);
            }

            public bool Change(TimeSpan dueTime, TimeSpan period)
            {
                bool finite = dueTime != Timeout.InfiniteTimeSpan;
                if (finite && _clock.ThrowOnArm) throw new InvalidOperationException("scripted timer arming fault");
                lock (this) _armed = finite;
                if (finite) _clock.Armed();
                return true;
            }

            public void Dispose()
            {
                lock (this) _armed = false;
                _clock.Disposed(this);
                if (_clock.ThrowOnTimerDispose) throw new InvalidOperationException("scripted timer disposal fault");
            }

            public ValueTask DisposeAsync()
            {
                Dispose();
                return default(ValueTask);
            }
        }
    }
}
