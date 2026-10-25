// ◆ The acquisition of a producing clock context's namespace, for a process entry.
using System;

namespace Mega.TestExecution.Observes_HostMachine
{
    public interface IClockContextSource
    {
        // [Constraint] AcquireClockContext: a fresh, opaque, noncredential namespace (a random GUID, never empty) on
        //   every call; derived from nothing about the host, process, time or caller. Freshness holds for fresh process
        //   starts; a cloned live process or VM duplicates it with all other state.
        Guid Acquire();
    }
}
