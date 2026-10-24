// ◆ A clock that reads timestamp 0 for its first LapseAfter readings and a lapsed timestamp from then on, so a case
//   can place a cut's lapse exactly between two native steps of the code under test.
using System;
using System.Threading;

namespace Mega.Tests.TestExecution.Maintains_ExecutionRecord.Commits_ExecutionHistory
{
    // [Constraint] every elapsed check reads the timestamp once; reading n (1-based) is lapsed when n > LapseAfter.
    //   The lapsed timestamp is one hour past 0, beyond any cut a case stamps at 0.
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
