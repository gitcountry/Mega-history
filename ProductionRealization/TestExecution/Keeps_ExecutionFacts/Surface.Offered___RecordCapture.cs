//◆ Scope: Offers Evidence capture writes and the observation of an unestablished Evidence end.
//◆ Best-known arts: interface segregation; immutable provenance; deterministic end-of-capture union.
//◇ Minimal sufficiency: one inline sample and original uncertain value replace producer and batch platforms.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecution.Keeps_ExecutionFacts
{
    public interface IRecordCapture
    {
        //◆ BoundInference:
        //◆   From:       A true Evidence-end observation.
        //◆   Warrants:   This open course can no longer establish the end of an Evidence append.
        //◆   LeavesOpen: Physical closure, repair and the fate of the submitted row. False withholds the witness.
        bool IsEvidenceEndUnestablished();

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
        //◆ BoundInference:
        //◆   From:       An original recorded gap.
        //◆   Warrants:   It may establish an EvidenceDegradation trigger when its observation qualifies. Origin
        //◆               is independent of Kind. A derived window shortage or unmet required coverage is not
        //◆               one, and Unknown and Withdrawn establish no original degradation.
        FactWriteAnswer RecordGap(GapFact gap, MonotonicCut cut, CancellationToken cancellation);
        //◆ Invariant:    Session diagnostics retains observed execution, session and receipt-time activity on Evidence
        //◆               without inventing command attribution.
        //◆ BoundInference:
        //◆   From:       Received, Dropped, DroppedBytes, CountsExact and CallbacksActing.
        //◆   Warrants:   They come from the execution-wide observer’s exact reading. The count scalars are
        //◆               cumulative, CountsExact qualifies them and CallbacksActing is its current gauge. Even
        //◆               zero events and a null session can carry an observed reading. They are never per-batch
        //◆               totals or sums across Record rows.
        FactWriteAnswer RecordSessionDiagnostics(UnassignedDiagnostics diagnostics, MonotonicCut cut,
            CancellationToken cancellation);
        FactWriteAnswer CloseCapture(CaptureClosure closure, MonotonicCut cut, CancellationToken cancellation);
    }
}
