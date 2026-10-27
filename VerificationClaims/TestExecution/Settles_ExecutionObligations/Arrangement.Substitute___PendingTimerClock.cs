// ◆ Controlled time for this box's cases: a FakeTimeProvider that counts the timers armed on it and not yet fired or
//   disposed, so a case can wait until every running worker is parked in a wait before it moves time.
using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Time.Testing;

namespace Mega.Tests.TestExecution.Settles_ExecutionObligations
{
    internal sealed class PendingTimerClock : FakeTimeProvider
    {
        private static readonly TimeSpan Watchdog = TimeSpan.FromSeconds(30);
        private int _pending;

        internal PendingTimerClock() : base(ObligationsWorld.Start) { }

        internal int Pending { get { return Volatile.Read(ref _pending); } }

        public override ITimer CreateTimer(TimerCallback callback, object state, TimeSpan dueTime, TimeSpan period)
        {
            var slot = new Slot(this);
            ITimer inner = base.CreateTimer(s => { slot.End(); callback(s); }, state, dueTime, period);
            slot.Begin();
            return new TrackedTimer(inner, slot);
        }

        // [Constraint] true once exactly `count` timers are pending (every live worker parked); false at once when
        //   count is negative (a worker that should wait has answered instead), otherwise false at the watchdog.
        internal bool AwaitPending(Func<int> count)
        {
            var watch = Stopwatch.StartNew();
            while (watch.Elapsed < Watchdog)
            {
                int expected = count();
                if (expected < 0) return false;
                if (Pending == expected) return true;
                Thread.Sleep(2);
            }
            return false;
        }

        // [Constraint] a timer is counted only once the fake clock has registered it (Begin after the base creation),
        //   so the case never moves time while a worker is between arming and registration; it stops counting at its
        //   first fire or disposal, and one that ended before Begin is never counted.
        private sealed class Slot
        {
            private readonly PendingTimerClock _clock;
            private readonly object _gate = new object();
            private bool _counted;
            private bool _ended;
            internal Slot(PendingTimerClock clock) { _clock = clock; }

            internal void Begin()
            {
                lock (_gate)
                {
                    if (_ended || _counted) return;
                    _counted = true;
                    Interlocked.Increment(ref _clock._pending);
                }
            }

            internal void End()
            {
                lock (_gate)
                {
                    if (_ended) return;
                    _ended = true;
                    if (_counted) Interlocked.Decrement(ref _clock._pending);
                }
            }
        }

        private sealed class TrackedTimer : ITimer
        {
            private readonly ITimer _inner;
            private readonly Slot _slot;
            internal TrackedTimer(ITimer inner, Slot slot) { _inner = inner; _slot = slot; }
            public bool Change(TimeSpan dueTime, TimeSpan period) { return _inner.Change(dueTime, period); }
            public void Dispose() { _slot.End(); _inner.Dispose(); }
            public ValueTask DisposeAsync() { Dispose(); return default(ValueTask); }
        }
    }
}
