// ◆ A clock whose first readings stay at zero and whose later readings are an hour on, so a case can place a cut's
//   lapse at one exact elapsed check of the code under test.
using System;
using System.Threading;

namespace Mega.Tests.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    // [Constraint] reading n (1-based) is lapsed when n > LapseAfter; each elapsed check of the store reads once.
    internal sealed class LapsingClock : TimeProvider
    {
        private readonly long _lapseAfter;
        private long _readings;

        internal LapsingClock(long lapseAfter) { _lapseAfter = lapseAfter; }

        internal long Readings { get { return Interlocked.Read(ref _readings); } }

        public override long GetTimestamp()
        {
            return Interlocked.Increment(ref _readings) > _lapseAfter ? TimestampFrequency * 3600 : 0;
        }
    }
}
