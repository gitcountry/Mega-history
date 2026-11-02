//◆ Advances encoder-check time only when a case moves it, from any thread.
//◆ Best-known arts: manual clock injection; deterministic timing.
//◇ Minimal sufficiency: no timer or background scheduler.
using System;
using System.Threading;

namespace Mega.Tests.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    //◆ Timestamps are 100 ns units from zero; no timer is created here and the encoder creates none.
    internal sealed class ManualClock : TimeProvider
    {
        private long _ticks;

        public override long TimestampFrequency { get { return TimeSpan.TicksPerSecond; } }

        public override long GetTimestamp() { return Interlocked.Read(ref _ticks); }

        internal void Advance(TimeSpan by) { Interlocked.Add(ref _ticks, by.Ticks); }
    }
}
