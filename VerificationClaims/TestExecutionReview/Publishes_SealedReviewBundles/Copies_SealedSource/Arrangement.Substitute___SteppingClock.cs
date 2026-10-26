// ◆ A TimeProvider whose timestamp moves only as a case says: a scripted read can jump it past any cut, and each read
//   can run the case's hook, so a lapse or a competing effect lands at an exact admission check.
using System;

namespace Mega.Tests.TestExecutionReview.Publishes_SealedReviewBundles.Copies_SealedSource
{
    internal sealed class SteppingClock : TimeProvider
    {
        private long _now = 1000;

        // [Constraint] the 1-based timestamp read at which the clock jumps a day ahead; 0 never.
        internal int LapseAtRead;
        // [Constraint] runs on every timestamp read with its 1-based number, before the read answers.
        internal Action<int> OnRead;
        internal int Reads;

        public override long TimestampFrequency { get { return TimeSpan.TicksPerSecond; } }

        public override long GetTimestamp()
        {
            Reads++;
            if (OnRead != null) OnRead(Reads);
            if (LapseAtRead != 0 && Reads == LapseAtRead) _now += TimeSpan.TicksPerDay;
            return _now;
        }

        internal long Now { get { return _now; } }
    }
}
