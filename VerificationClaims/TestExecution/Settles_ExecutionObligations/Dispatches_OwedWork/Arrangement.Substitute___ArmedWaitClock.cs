// ◆ Controlled clock for the kick's retirement: a FakeTimeProvider that signals once a timer it created is registered
//   with a finite due time, the last step before the owner waits, so a case releases the wait only after it began.
using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Time.Testing;

namespace Mega.Tests.TestExecution.Settles_ExecutionObligations.Dispatches_OwedWork
{
    internal sealed class ArmedWaitClock : FakeTimeProvider
    {
        private static readonly TimeSpan Watchdog = TimeSpan.FromSeconds(30);
        private readonly ManualResetEventSlim _armed = new ManualResetEventSlim(false);

        internal ArmedWaitClock(DateTimeOffset start) : base(start) { }

        // [Constraint] true once some timer was armed with a finite due time; false at the watchdog.
        internal bool AwaitArmed() { return _armed.Wait(Watchdog); }

        public override ITimer CreateTimer(TimerCallback callback, object state, TimeSpan dueTime, TimeSpan period)
        {
            var timer = new SignallingTimer(base.CreateTimer(callback, state, dueTime, period), _armed);
            if (dueTime != Timeout.InfiniteTimeSpan) _armed.Set();
            return timer;
        }

        private sealed class SignallingTimer : ITimer
        {
            private readonly ITimer _inner;
            private readonly ManualResetEventSlim _armed;
            internal SignallingTimer(ITimer inner, ManualResetEventSlim armed) { _inner = inner; _armed = armed; }

            public bool Change(TimeSpan dueTime, TimeSpan period)
            {
                bool changed = _inner.Change(dueTime, period);
                if (dueTime != Timeout.InfiniteTimeSpan) _armed.Set();
                return changed;
            }

            public void Dispose() { _inner.Dispose(); }
            public ValueTask DisposeAsync() { return _inner.DisposeAsync(); }
        }
    }
}
