//◆ Scope:        Uses a 3 Hz clock whose raw ticks differ from floor-converted persisted coordinates.
//◆ Best-known arts: boundary-value clock injection.
//◇ Minimal sufficiency: one deliberately coarse frequency; no alternate clock framework.
using System;

namespace Mega.Tests.TestExecution.Observes_HostMachine.Reads_CountersAndClock
{
    internal sealed class CoarseClock : TimeProvider
    {
        internal long Timestamp { get; set; }

        public override long TimestampFrequency { get { return 3; } }

        public override long GetTimestamp() { return Timestamp; }

        public override DateTimeOffset GetUtcNow() { return TimeProvider.System.GetUtcNow(); }
    }
}
