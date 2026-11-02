//◆ Offsets system readings and runs one action at the provider's next timer arming.
//◆ Best-known arts: deterministic rendezvous; real-clock boundary testing.
//◇ Minimal sufficiency: One hook selects a provider wait without arbitrary sleeps.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    //◆ Holds exactly the next timestamp read, before provider setup can touch storage. The case cancels
    //◆  that Open while held, then releases it; this is neutral logical arrangement, never a filesystem stimulus.
    internal sealed class HeldSetupClock : TimeProvider
    {
        private int _hold;
        internal Hold Reading { get; } = new Hold();
        internal void HoldNext() { Interlocked.Exchange(ref _hold, 1); }
        public override long TimestampFrequency { get { return TimeProvider.System.TimestampFrequency; } }
        public override long GetTimestamp()
        {
            if (Interlocked.Exchange(ref _hold, 0) != 0) Reading.Enter(CancellationToken.None, false);
            return TimeProvider.System.GetTimestamp();
        }
        public override ITimer CreateTimer(TimerCallback callback, object state, TimeSpan dueTime, TimeSpan period)
        { return TimeProvider.System.CreateTimer(callback, state, dueTime, period); }
    }

    //◆ readings are the system clock's plus the offset; timers are the system's own with the requested
    //◆  due time, so an offset jump lapses a cut without firing any timer early. The next-timer action runs once, on
    //◆  the arming thread, before that timer is created.
    internal sealed class HookedSystemClock : TimeProvider
    {
        private long _offset;
        private Action _next;

        public override long TimestampFrequency
        {
            get { return TimeProvider.System.TimestampFrequency; }
        }

        public override long GetTimestamp()
        {
            return TimeProvider.System.GetTimestamp() + Interlocked.Read(ref _offset);
        }

        public override ITimer CreateTimer(TimerCallback callback, object state, TimeSpan dueTime, TimeSpan period)
        {
            Action next = Interlocked.Exchange(ref _next, null);
            if (next != null) next();
            return TimeProvider.System.CreateTimer(callback, state, dueTime, period);
        }

        internal void AtNextTimer(Action action)
        {
            Interlocked.Exchange(ref _next, action);
        }

        internal void Jump(TimeSpan by)
        {
            Interlocked.Add(ref _offset, (long)(by.TotalSeconds * TimestampFrequency));
        }

        internal MonotonicCut Cut(TimeSpan bound)
        {
            return new MonotonicCut(GetTimestamp(), bound);
        }
    }
}
