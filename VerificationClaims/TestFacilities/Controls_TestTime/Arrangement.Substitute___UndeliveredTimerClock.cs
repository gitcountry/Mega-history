// ◆ Supplies neutral, manually controlled time for deterministic tests.

namespace Mega.Tests.TestFacilities.Controls_TestTime
{
    // [Constraint] Neutral time facility: Microsoft's FakeTimeProvider, whose readings the test sets with Advance or
    //   SetUtcNow, with every timer it creates armed and then silent. One timing protocol for "the cut lapsed while its
    //   timer callback is still held": readings move only when the test moves them, and no callback ever runs, so no
    //   test depends on a timer race. Neutral: no Mega type.
    public sealed class UndeliveredTimerClock : global::Microsoft.Extensions.Time.Testing.FakeTimeProvider
    {
        // [Constraint] How many timers callers armed on this clock; none of them ever fires.
        public int ArmedTimers { get; private set; }

        public override global::System.Threading.ITimer CreateTimer(global::System.Threading.TimerCallback callback, object state, global::System.TimeSpan dueTime, global::System.TimeSpan period)
        {
            if (callback == null) throw new global::System.ArgumentNullException(nameof(callback));
            ArmedTimers++;
            return new UndeliveredTimer();
        }

        // [Constraint] Armed and then silent: it accepts every change and fires nothing.
        private sealed class UndeliveredTimer : global::System.Threading.ITimer
        {
            public bool Change(global::System.TimeSpan dueTime, global::System.TimeSpan period) { return true; }
            public void Dispose() { }
            public global::System.Threading.Tasks.ValueTask DisposeAsync() { return default(global::System.Threading.Tasks.ValueTask); }
        }
    }
}
