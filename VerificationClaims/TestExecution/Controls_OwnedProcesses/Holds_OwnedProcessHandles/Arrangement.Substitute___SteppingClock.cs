//◆ Scope:        Counts readings and advances one day at a chosen reading, without a timer.
//◆ Best-known arts: deterministic clock injection.
//◇ Minimal sufficiency: one scripted timestamp transition; no scheduler.
using System;
using System.Threading;

namespace Mega.Tests.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles
{
    //◆ Invariant:    Places a lapse between two named native checks of the actual host: a cut stamped before the chosen
    //◆               reading is lapsed at it and after it, while a cut stamped at or after it starts fresh, so the same
    //◆               clock can place a later lapse for another call.
    internal sealed class SteppingClock : TimeProvider
    {
        private static readonly long Step = TimeSpan.FromDays(1).Ticks;
        private readonly object _gate = new object();
        private long _reads;
        private long _now = 1000000000L;
        private long _lapseAt = long.MaxValue;
        private long _withdrawAt = long.MaxValue;
        private CancellationTokenSource _withdrawal;

        internal long Reads { get { lock (_gate) return _reads; } }

        internal void LapseAt(long reading)
        {
            lock (_gate) _lapseAt = reading;
        }

        //◆ Invariant:    The caller's withdrawal placed the same way: at the chosen reading the test's token source is
        //◆               cancelled, after the reading and before the caller looks at its token, so the check that made
        //◆               that reading sees the withdrawal and no lapse.
        internal void WithdrawAt(long reading, CancellationTokenSource withdrawal)
        {
            lock (_gate)
            {
                _withdrawAt = reading;
                _withdrawal = withdrawal;
            }
        }

        public override long TimestampFrequency { get { return TimeSpan.TicksPerSecond; } }

        public override long GetTimestamp()
        {
            CancellationTokenSource withdrawal = null;
            long now;
            lock (_gate)
            {
                _reads++;
                if (_reads == _lapseAt) _now += Step;
                if (_reads == _withdrawAt) withdrawal = _withdrawal;
                now = _now;
            }
            if (withdrawal != null) withdrawal.Cancel();
            return now;
        }

        public override DateTimeOffset GetUtcNow()
        {
            return new DateTimeOffset(2026, 10, 25, 0, 0, 0, TimeSpan.Zero);
        }

        public override ITimer CreateTimer(TimerCallback callback, object state, TimeSpan dueTime, TimeSpan period)
        {
            throw new NotSupportedException("the stepping clock creates no timer");
        }
    }
}
