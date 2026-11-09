//◆ Scope:        Append capture promises and its closed job set to Evidence only.
//◆ Best-known arts: interface segregation; immutable provenance; deterministic end-of-capture union.
//◇ Minimal sufficiency: one inline sample and original uncertain value replace producer and batch platforms.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecution.Keeps_ExecutionFacts
{
    public interface IRecordCapture
    {
        //◆ Precondition: Promise only contained frame bytes whose flush was established.
        //◆ Duty:
        //◆   When:       A promise append is uncertain.
        //◆   Actor:      The capture producer.
        //◆   Do:         Keep the original value and frame custody.
        FactWriteAnswer RecordWindow(WindowFact window, MonotonicCut cut, CancellationToken cancellation);
        FactWriteAnswer RecordStill(StillFact still, MonotonicCut cut, CancellationToken cancellation);
        FactWriteAnswer RecordSample(ResourceSample sample, MonotonicCut cut, CancellationToken cancellation);
        //◆ Duty:
        //◆   Actor:      The gap producer.
        //◆   Do:         Append one Gap for an actual observed source or evidence loss, preserving its typed kind,
        //◆               extent and obligation.
        //◆ Meaning:
        //◆   From:       An original recorded gap.
        //◆   Warrants:   It may establish an EvidenceDegradation trigger when its observation qualifies. Origin is
        //◆               independent of Kind.
        //◆   Excludes:   Derived window shortage or unmet required coverage. Unknown and Withdrawn establish no
        //◆               original degradation.
        FactWriteAnswer RecordGap(GapFact gap, MonotonicCut cut, CancellationToken cancellation);
        //◆ Invariant:    Session diagnostics retains observed execution, session and receipt-time activity on Evidence
        //◆               without inventing command attribution.
        //◆ Meaning:
        //◆   From:       Received, Dropped, DroppedBytes, CountsExact and CallbacksActing.
        //◆   Warrants:   They come from the execution-wide observer's exact reading. The count scalars are cumulative,
        //◆               CountsExact qualifies them and CallbacksActing is its current gauge. Even zero events and a
        //◆               null session can carry an observed reading.
        //◆   Excludes:   Per-batch totals or sums across Record rows.
        FactWriteAnswer RecordSessionDiagnostics(UnassignedDiagnostics diagnostics, MonotonicCut cut,
            CancellationToken cancellation);
        FactWriteAnswer CloseCapture(CaptureClosure closure, MonotonicCut cut, CancellationToken cancellation);
    }
}
