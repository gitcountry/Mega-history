// ◆ A logical clock for the box cases that counts its readings: the cut lapses right after a chosen reading, and the
//   caller's token can be withdrawn on a chosen reading, so a lapse lands on one exact check.
using System;
using System.Threading;

namespace Mega.Tests.TestExecutionEvidence.Maintains_EvidenceInventory
{
    // [Constraint] readings up to `lapseAfter` answer timestamp 0 and later ones an hour later, so a cut stamped at 0
    //   with any shorter span lapses exactly after that reading; reading `cancelAt` withdraws `withdrawal` first. The
    //   reading count couples a case to the box's private order of checks, as the store's lapse tables do; it changes
    //   with that order.
    internal sealed class ReadingCountClock : TimeProvider
    {
        private readonly long _lapseAfter;
        private readonly long _cancelAt;
        private readonly CancellationTokenSource _withdrawal;
        private long _readings;

        internal ReadingCountClock(long lapseAfter, long cancelAt = long.MaxValue, CancellationTokenSource withdrawal = null)
        {
            _lapseAfter = lapseAfter;
            _cancelAt = cancelAt;
            _withdrawal = withdrawal;
        }

        internal long Readings { get { return Interlocked.Read(ref _readings); } }

        public override long GetTimestamp()
        {
            long n = Interlocked.Increment(ref _readings);
            if (n == _cancelAt && _withdrawal != null) _withdrawal.Cancel();
            return n > _lapseAfter ? TimestampFrequency * 3600 : 0;
        }
    }
}
