//◆ Scope:        Acquires a producing-clock namespace for a process entry.
//◆ Best-known arts: explicit identity; clock-domain separation.
//◇ Minimal sufficiency: one acquired namespace; no central time service.
using System;

namespace Mega.TestExecution.Observes_HostMachine
{
    public interface IClockContextSource
    {
        //◆ Invariant:    Each acquisition supplies a fresh nonempty random GUID with no host, caller, process or time
        //◆               input.
        //◇ Assumption:
        //◇   Source:     Process and VM cloning.
        //◇   Fact:       A live clone preserves the already-acquired namespace with its other state.
        Guid Acquire();
    }
}
