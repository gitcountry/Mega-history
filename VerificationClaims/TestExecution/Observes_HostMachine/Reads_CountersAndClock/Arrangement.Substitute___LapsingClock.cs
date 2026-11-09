//◆ Scope: Lapses after a chosen monotonic reading count while retaining system UTC.
//◆ Best-known arts: deterministic clock fault injection.
//◇ Minimal sufficiency: one reading threshold; no timer machinery.
using System;
using System.Diagnostics;
using System.Threading;

namespace Mega.Tests.TestExecution.Observes_HostMachine.Reads_CountersAndClock
{
    //◇ JustifyNonobviousChoice:
    //◇   Choice:     Lapse on timestamp read LapseAfter + 1.
    //◇   Because:    That places lapse between two native steps. Entry is already captured.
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
