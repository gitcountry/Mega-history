//◆ Scope: Supplies native process, resource and clock measurements without automation decisions.
//◆ Best-known arts: explicit uncertainty; policy-mechanism separation.
//◇ Minimal sufficiency: raw measured facts only; no inferred process death.
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;

namespace Mega.TestExecution.Observes_HostMachine.Reads_CountersAndClock
{
    internal interface IHostCounters
    {
        CounterSnapshot ReadMachine(string storageRoot, MonotonicCut cut, CancellationToken cancellation);
        //◆ Duty:
        //◆   Actor:      Host counter provider.
        //◆   Do:         Return one row per exact requested identity in request order within the original cut and
        //◆               cancellation token.
        //◆ BoundInference:
        //◆   From:       Alive or Exited.
        //◆   Warrants:   Windows observed that standing for the matched PID and creation time.
        //◆ BoundInference:
        //◆   From:       Unknown.
        //◆   Warrants:   Exact standing was denied, unsupported, unreadable, or malformed.
        //◆ BoundInference:
        //◆   From:       NotPresent.
        //◆   Warrants:   Windows reports an absent PID or the read creation time identifies a different birth.
        //◆   LeavesOpen: An established exit, an exit occurrence time or causation.
        //◆ Invariant:    Counters never establish standing. An unreadable exit code or time leaves an established exit
        //◆               intact.
        //◆ BoundInference:
        //◆   From:       SourceTime and Observed.
        //◆   Warrants:   Independent exit occurrence when established, and the separate clock finding. Neither
        //◆               supplies a source tick derived from wall time, a disconnect or a last-alive sample.
        ImmutableArray<ProcessCounter> ReadProcesses(ImmutableArray<ProcessRef> processes, MonotonicCut cut, CancellationToken cancellation);
        //◆ BoundInference:
        //◆   From:       A raw clock result.
        //◆   Warrants:   The original timestamp, including when the domain or UTC bracket is unestablished.
        //◆ BoundInference:
        //◆   From:       Null.
        //◆   Warrants:   No raw reading was established.
        RawClock ReadClock();
    }
}
