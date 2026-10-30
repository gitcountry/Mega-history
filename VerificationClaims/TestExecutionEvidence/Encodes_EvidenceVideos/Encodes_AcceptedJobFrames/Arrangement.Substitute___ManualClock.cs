// ◆ Manually advanced time for the encoder's cut checks: readings move only when a case advances them, from any
//   thread.
using System;
using System.Threading;

namespace Mega.Tests.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    // [Constraint] Timestamps are 100 ns units from zero; no timer is created here and the encoder creates none.
    internal sealed class ManualClock : TimeProvider
    {
        private long _ticks;

        public override long TimestampFrequency { get { return TimeSpan.TicksPerSecond; } }

        public override long GetTimestamp() { return Interlocked.Read(ref _ticks); }

        internal void Advance(TimeSpan by) { Interlocked.Add(ref _ticks, by.Ticks); }
    }
}
