//◆ Scope: Acquires a producing-clock namespace for a process entry.
using System;

namespace Mega.TestExecution.Observes_HostMachine
{
    public interface IClockContextSource
    {
        //◆ Invariant:    Each acquisition supplies a fresh nonempty random GUID with no host, caller, process or time
        //◆               input.
        //◇ CiteReliedOnFact:
        //◇   Source:     Process and VM cloning.
        //◇   Fact:       A live clone preserves the already-acquired namespace with its other state.
        Guid Acquire();
    }
}
