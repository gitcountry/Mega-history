//◆ Scope:        Acquires a namespace for this process's producing clock.
//◆ Best-known arts: explicit identity; system entropy source.
//◇ Minimal sufficiency: one GUID separates domains; no central allocator.
using System;

namespace Mega.TestExecution.Observes_HostMachine.Reads_CountersAndClock
{
    internal sealed class ClockContextSource : IClockContextSource
    {
        public Guid Acquire() { return Guid.NewGuid(); }
    }
}
