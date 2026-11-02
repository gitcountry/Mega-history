//◆ Acquires a producing-clock namespace for a process entry.
//◆ Best-known arts: explicit identity; clock-domain separation.
//◇ Minimal sufficiency: one acquired namespace; no central time service.
using System;

namespace Mega.TestExecution.Observes_HostMachine
{
    public interface IClockContextSource
    {
        //◆ Acquire: a fresh, opaque, noncredential namespace (a random GUID, never empty) on
        //◆  every call; derived from nothing about the host, process, time or caller. Freshness holds for fresh process
        //◆  starts; a cloned live process or VM duplicates it with all other state.
        Guid Acquire();
    }
}
