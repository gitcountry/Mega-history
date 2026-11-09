//◆ Scope: Observe timer creation and arming while controlling early wakes and readings.
//◆ Best-known arts: deterministic rendezvous; controlled logical time.
//◇ Minimal sufficiency: Cases advance after the subject waits, without a scheduling simulator.
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Time.Testing;

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    //◆ Invariant:    Time moves only on Advance and its thread fires armed timers. Early offset advances the wake,
    //◆               never below 1 ms. AwaitArmed counts the requested due time.
    internal sealed class ArmedTimerClock : FakeTimeProvider
    {
        internal static readonly TimeSpan Watchdog = TimeSpan.FromSeconds(20);
        private readonly object _gate = new object();
        private readonly List<TimeSpan> _armed = new List<TimeSpan>();
        private readonly TimeSpan _early;

        internal ArmedTimerClock() : this(TimeSpan.Zero)
        {
        }

        internal ArmedTimerClock(TimeSpan early) : base(new DateTimeOffset(2026, 10, 26, 0, 0, 0, TimeSpan.Zero))
        {
            _early = early;
        }

        public override ITimer CreateTimer(TimerCallback callback, object state, TimeSpan dueTime, TimeSpan period)
        {
            ITimer timer = base.CreateTimer(callback, state, Early(dueTime), period);
            Armed(dueTime);
            return new RecordingTimer(this, timer);
        }

        //◆ BoundInference:
        //◆   From:       Successful AwaitArmed return
        //◆   Warrants:   The cumulative count of exact due-time armings reached the requested count before the
        //◆               watchdog.
        internal void AwaitArmed(TimeSpan due, int count)
        {
            DateTime deadline = DateTime.UtcNow + Watchdog;
            lock (_gate)
            {
                while (Count(due) < count)
                {
                    TimeSpan left = deadline - DateTime.UtcNow;
                    if (left <= TimeSpan.Zero || !Monitor.Wait(_gate, left)) throw new TimeoutException("no timer of " + due + " was armed " + count + " time(s)");
                }
            }
        }

        private TimeSpan Early(TimeSpan due)
        {
            if (due == Timeout.InfiniteTimeSpan || _early <= TimeSpan.Zero) return due;
            TimeSpan early = due - _early;
            return early >= TimeSpan.FromMilliseconds(1) ? early : due;
        }

        private void Armed(TimeSpan due)
        {
            if (due == Timeout.InfiniteTimeSpan) return;
            lock (_gate)
            {
                _armed.Add(due);
                Monitor.PulseAll(_gate);
            }
        }

        private int Count(TimeSpan due)
        {
            int armed = 0;
            foreach (TimeSpan each in _armed)
            {
                if (each == due) armed++;
            }
            return armed;
        }

        private sealed class RecordingTimer : ITimer
        {
            private readonly ArmedTimerClock _clock;
            private readonly ITimer _inner;

            internal RecordingTimer(ArmedTimerClock clock, ITimer inner)
            {
                _clock = clock;
                _inner = inner;
            }

            public bool Change(TimeSpan dueTime, TimeSpan period)
            {
                bool changed = _inner.Change(_clock.Early(dueTime), period);
                _clock.Armed(dueTime);
                return changed;
            }

            public void Dispose()
            {
                _inner.Dispose();
            }

            public ValueTask DisposeAsync()
            {
                return _inner.DisposeAsync();
            }
        }
    }
}
