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
            Interlocked.Increment(ref _pending);
            ITimer inner = base.CreateTimer(s => { slot.End(); callback(s); }, state, dueTime, period);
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

        private sealed class Slot
        {
            private readonly PendingTimerClock _clock;
            private int _ended;
            internal Slot(PendingTimerClock clock) { _clock = clock; }
            internal void End() { if (Interlocked.Exchange(ref _ended, 1) == 0) Interlocked.Decrement(ref _clock._pending); }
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
