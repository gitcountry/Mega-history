//◆ Scope: Rendezvous only at an armed response-delay timer while keeping native clocks and all timers real.
using System;
using System.Threading;

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    internal sealed class ResponseDelayClock : TimeProvider
    {
        private readonly TimeSpan _delay;
        private int _armed;
        internal ResponseDelayClock(int milliseconds) { _delay = TimeSpan.FromMilliseconds(milliseconds); }
        internal Hold Delay { get; } = new Hold();
        internal void Arm() { Interlocked.Exchange(ref _armed, 1); }
        public override long TimestampFrequency { get { return TimeProvider.System.TimestampFrequency; } }
        public override long GetTimestamp() { return TimeProvider.System.GetTimestamp(); }
        public override ITimer CreateTimer(TimerCallback callback, object state, TimeSpan dueTime, TimeSpan period)
        {
            if (dueTime == _delay && Interlocked.CompareExchange(ref _armed, 0, 1) == 1)
                Delay.Enter(CancellationToken.None, false);
            return TimeProvider.System.CreateTimer(callback, state, dueTime, period);
        }
    }
}
