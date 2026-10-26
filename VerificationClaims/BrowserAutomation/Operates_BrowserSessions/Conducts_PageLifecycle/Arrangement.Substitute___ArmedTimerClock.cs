// ◆ Controlled time for this unit's Lifetime and Protocol cases: a FakeTimeProvider that reports each timer armed on
//   it, so a case moves time only after the subject is actually waiting.
using System;
using System.Collections.Generic;
using System.Threading;
using Microsoft.Extensions.Time.Testing;

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    // [Constraint] readings move only when a case calls Advance; an armed timer fires on that Advance's thread.
    internal sealed class ArmedTimerClock : FakeTimeProvider
    {
        internal static readonly TimeSpan Watchdog = TimeSpan.FromSeconds(20);
        private readonly object _gate = new object();
        private readonly List<TimeSpan> _armed = new List<TimeSpan>();

        internal ArmedTimerClock() : base(new DateTimeOffset(2026, 10, 26, 0, 0, 0, TimeSpan.Zero))
        {
        }

        public override ITimer CreateTimer(TimerCallback callback, object state, TimeSpan dueTime, TimeSpan period)
        {
            ITimer timer = base.CreateTimer(callback, state, dueTime, period);
            lock (_gate)
            {
                _armed.Add(dueTime);
                Monitor.PulseAll(_gate);
            }
            return timer;
        }

        // [Constraint] blocks (bounded by a real-time watchdog) until `count` timers with exactly this due time have
        //   been armed in total.
        internal void AwaitArmed(TimeSpan due, int count)
        {
            DateTime deadline = DateTime.UtcNow + Watchdog;
            lock (_gate)
            {
                while (Armed(due) < count)
                {
                    TimeSpan left = deadline - DateTime.UtcNow;
                    if (left <= TimeSpan.Zero || !Monitor.Wait(_gate, left)) throw new TimeoutException("no timer of " + due + " was armed " + count + " time(s)");
                }
            }
        }

        private int Armed(TimeSpan due)
        {
            int armed = 0;
            foreach (TimeSpan each in _armed)
            {
                if (each == due) armed++;
            }
            return armed;
        }
    }
}
