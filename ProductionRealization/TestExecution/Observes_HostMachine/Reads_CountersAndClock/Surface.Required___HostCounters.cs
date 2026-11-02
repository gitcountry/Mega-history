//◆ Supplies native process, resource and clock measurements without automation decisions.
//◆ Best-known arts: explicit uncertainty; policy-mechanism separation.
//◇ Minimal sufficiency: raw measured facts only; no inferred process death.
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;

namespace Mega.TestExecution.Observes_HostMachine.Reads_CountersAndClock
{
    internal interface IHostCounters
    {
        CounterSnapshot ReadMachine(string storageRoot, MonotonicCut cut, CancellationToken cancellation);
        //◆ one counter for each requested exact ProcessRef, in request order, within the original
        //◆  cut/token. Standing is Alive only after matching PID and start time and observing the live process; Exited
        //◆  only after observing that exact process exited. NotPresent only when the open was refused because no
        //◆  process has that pid, or a successfully read creation time names another birth: no process holds the
        //◆  requested identity now, which is no exit and no death. Anything denied, unsupported, unreadable or
        //◆  malformed is Unknown, and neither Unknown nor NotPresent is ever Exited. A known exit with unreadable exit
        //◆  code remains Exited with ExitCode Unavailable; readable counters never establish liveness. SourceTime is
        //◆  the independently established exit occurrence at its source precision/uncertainty, otherwise Unavailable;
        //◆  Observed is the actual finding/receipt on the received clock. Never derive an exit tick from a wall-clock
        //◆  offset, a last-alive sample, the read time or a disconnect. If source UTC cannot be related with valid
        //◆  uncertainty (a clock discontinuity included), leave it Unavailable. A failed field read does not erase
        //◆  other established observations.
        ImmutableArray<ProcessCounter> ReadProcesses(ImmutableArray<ProcessRef> processes, MonotonicCut cut, CancellationToken cancellation);
        //◆ one reading of the producing clock, or null only when no raw reading was established. A
        //◆  returned RawClock always carries that read's actual Timestamp, whatever its domain or UTC bracket; an
        //◆  unestablished domain is null or empty, never filled.
        RawClock ReadClock();
    }
}
