//◆ Scope: Acquires a namespace for this process's producing clock.
using System;

namespace Mega.TestExecution.Observes_HostMachine.Reads_CountersAndClock
{
    internal sealed class ClockContextSource : IClockContextSource
    {
        public Guid Acquire() { return Guid.NewGuid(); }
    }
}
