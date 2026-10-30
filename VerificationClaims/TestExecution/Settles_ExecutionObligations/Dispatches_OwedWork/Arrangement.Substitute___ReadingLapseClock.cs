// ◆ Controlled clock for the dispatch exclusion: its timestamp stays at the cut's entry for a chosen number of
//   readings and then jumps an hour on, placing a lapse exactly between two of the owner's cut checks.
using System;
using System.Diagnostics;
using System.Threading;

namespace Mega.Tests.TestExecution.Settles_ExecutionObligations.Dispatches_OwedWork
{
    internal sealed class ReadingLapseClock : TimeProvider
    {
        private readonly long _lapseAfter;
        private long _readings;

        internal ReadingLapseClock(long lapseAfter)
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
    }
}
