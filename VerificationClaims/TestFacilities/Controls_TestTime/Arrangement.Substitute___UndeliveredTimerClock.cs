//◆ Supplies manually controlled time with armed timers whose callbacks stay silent.
//◆ Best-known arts: test double; controlled logical time.
//◇ Minimal sufficiency: One silent timer model exposes missed wakes without a callback scheduler.

namespace Mega.Tests.TestFacilities.Controls_TestTime
{
    //◆ Uses FakeTimeProvider readings while every armed timer stays silent; no Mega type.
    //◇ Advancing time without delivery exposes lapse checks independently of callback races.
    public sealed class UndeliveredTimerClock : global::Microsoft.Extensions.Time.Testing.FakeTimeProvider
    {
        //◆ How many timers callers armed on this clock; none of them ever fires.
        public int ArmedTimers { get; private set; }

        public override global::System.Threading.ITimer CreateTimer(global::System.Threading.TimerCallback callback, object state, global::System.TimeSpan dueTime, global::System.TimeSpan period)
        {
            if (callback == null) throw new global::System.ArgumentNullException(nameof(callback));
            ArmedTimers++;
            return new UndeliveredTimer();
        }

        //◆ Armed and then silent: it accepts every change and fires nothing.
        private sealed class UndeliveredTimer : global::System.Threading.ITimer
        {
            public bool Change(global::System.TimeSpan dueTime, global::System.TimeSpan period) { return true; }
            public void Dispose() { }
            public global::System.Threading.Tasks.ValueTask DisposeAsync() { return default(global::System.Threading.Tasks.ValueTask); }
        }
    }
}
