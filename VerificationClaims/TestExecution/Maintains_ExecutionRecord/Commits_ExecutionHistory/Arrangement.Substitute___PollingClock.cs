// ◆ A clock for the committer's gate cases: a timestamp the case moves and a count of the elapsed checks made on it, so
//   a case can see that a waiter is polling before it moves the clock.
using System;
using System.Threading;

namespace Mega.Tests.TestExecution.Maintains_ExecutionRecord.Commits_ExecutionHistory
{
    // [Constraint] every timestamp read counts once, from any thread; the timestamp stays at 0 until the case advances
    //   it, so a wait on a cut cannot lapse on its own. No timer is created.
    internal sealed class PollingClock : TimeProvider
    {
        private long _timestamp;
        private long _readings;

        internal long Readings { get { return Interlocked.Read(ref _readings); } }

        internal void Advance(TimeSpan by) { Interlocked.Add(ref _timestamp, by.Ticks * TimestampFrequency / TimeSpan.TicksPerSecond); }

        public override long GetTimestamp()
        {
            Interlocked.Increment(ref _readings);
            return Interlocked.Read(ref _timestamp);
        }
    }
}
