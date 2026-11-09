//◆ Scope:        Supplies manually controlled time with armed timers whose callbacks stay silent.
//◆ Best-known arts: test double; controlled logical time.
//◇ Minimal sufficiency: One silent timer model exposes missed wakes without a callback scheduler.

namespace Mega.Tests.TestFacilities.Controls_TestTime
{
    //◆ Scope:        Uses FakeTimeProvider for reads and supplies timers that never deliver callbacks.
    //◇ Reason:
    //◇   Choice:     Advance time with callbacks suppressed.
    //◇   Because:    This isolates explicit lapse checks from timer delivery races.
    public sealed class UndeliveredTimerClock : global::Microsoft.Extensions.Time.Testing.FakeTimeProvider
    {
        public int ArmedTimers { get; private set; }

        public override global::System.Threading.ITimer CreateTimer(global::System.Threading.TimerCallback callback, object state, global::System.TimeSpan dueTime, global::System.TimeSpan period)
        {
            if (callback == null) throw new global::System.ArgumentNullException(nameof(callback));
            ArmedTimers++;
            return new UndeliveredTimer();
        }

        private sealed class UndeliveredTimer : global::System.Threading.ITimer
        {
            public bool Change(global::System.TimeSpan dueTime, global::System.TimeSpan period) { return true; }
            public void Dispose() { }
            public global::System.Threading.Tasks.ValueTask DisposeAsync() { return default(global::System.Threading.Tasks.ValueTask); }
        }
    }
}
