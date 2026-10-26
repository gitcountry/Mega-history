// ◆ A process clock whose timestamp frequency (3 per second) does not divide the persisted unit, so a floor-converted
//   coordinate and the raw timestamp it came from differ.
using System;

namespace Mega.Tests.TestExecution.Observes_HostMachine.Reads_CountersAndClock
{
    // [Constraint] it decides nothing: GetTimestamp answers the timestamp the case set, and UTC is the real system UTC.
    internal sealed class CoarseClock : TimeProvider
    {
        internal long Timestamp { get; set; }

        public override long TimestampFrequency { get { return 3; } }

        public override long GetTimestamp() { return Timestamp; }

        public override DateTimeOffset GetUtcNow() { return TimeProvider.System.GetUtcNow(); }
    }
}
