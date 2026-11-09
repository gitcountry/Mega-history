//◆ Scope: Offset system readings and run one action at the provider’s next timer arming.
//◆ Best-known arts: deterministic rendezvous; real-clock boundary testing.
//◇ Minimal sufficiency: One hook selects a provider wait without arbitrary sleeps.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    //◇ JustifyNonobviousChoice:
    //◇   Choice:     Hold the next timestamp before Open touches storage.
    //◇   Because:    The test can withdraw Open while it is held. This is a controlled clock rendezvous.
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

    //◆ Invariant:    Offset system readings without shifting actual timer due times. The next-timer hook runs once on
    //◆               the arming thread before timer creation.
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
