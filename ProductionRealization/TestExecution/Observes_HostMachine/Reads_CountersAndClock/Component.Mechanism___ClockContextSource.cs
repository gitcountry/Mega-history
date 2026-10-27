// ◆ Draws a fresh producing-clock namespace from the system's random GUID source; decides nothing.
using System;

namespace Mega.TestExecution.Observes_HostMachine.Reads_CountersAndClock
{
    internal sealed class ClockContextSource : IClockContextSource
    {
        public Guid Acquire() { return Guid.NewGuid(); }
    }
}
