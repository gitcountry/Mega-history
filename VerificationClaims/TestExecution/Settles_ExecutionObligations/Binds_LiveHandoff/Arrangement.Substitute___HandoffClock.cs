// ◆ The handoff fixture's monotonic clock, advanced only by the owning case.
using System;

namespace Mega.Tests.TestExecution.Settles_ExecutionObligations.Binds_LiveHandoff
{
    internal sealed class HandoffClock : TimeProvider
    {
        private long _timestamp;
        public override long TimestampFrequency { get { return TimeSpan.TicksPerSecond; } }
        public override long GetTimestamp() { return _timestamp; }
        internal void Advance(TimeSpan elapsed) { _timestamp += elapsed.Ticks; }
    }
}
