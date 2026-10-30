// ◆ Logical time for a reading-indexed lapse: the first LapseAfter monotonic readings return the entry timestamp, every
//   later reading is one hour after it; UTC is the real system UTC.
using System;
using System.Diagnostics;
using System.Threading;

namespace Mega.Tests.TestExecution.Observes_HostMachine.Reads_CountersAndClock
{
    // [Constraint] it decides no outcome: each elapsed check of the subject reads the monotonic timestamp once, so a
    //   lapse at reading LapseAfter + 1 falls exactly between the native step before that check and the step after
    //   it. Entry is the cut's entry timestamp and is not itself a reading.
    internal sealed class LapsingClock : TimeProvider
    {
        private readonly long _lapseAfter;
        private long _readings;

        internal LapsingClock(long lapseAfter)
        {
            _lapseAfter = lapseAfter;
            Entry = Stopwatch.GetTimestamp();
        }

        internal long Entry { get; }
        internal long Readings { get { return Interlocked.Read(ref _readings); } }

        public override long TimestampFrequency { get { return Stopwatch.Frequency; } }

        public override long GetTimestamp()
        {
            long reading = Interlocked.Increment(ref _readings);
            return reading <= _lapseAfter ? Entry : Entry + TimestampFrequency * 3600;
        }

        public override DateTimeOffset GetUtcNow() { return TimeProvider.System.GetUtcNow(); }
    }
}
