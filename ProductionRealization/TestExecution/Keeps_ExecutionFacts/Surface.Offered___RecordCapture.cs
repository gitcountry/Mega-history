//◆ Append capture promises and its closed job set to Evidence only.
//◆ Best-known arts: interface segregation; immutable provenance; deterministic end-of-capture union.
//◇ Minimal sufficiency: one inline sample and original uncertain value replace producer and batch platforms.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;

namespace Mega.TestExecution.Keeps_ExecutionFacts
{
    public interface IRecordCapture
    {
        //◆ Promise only flushed contained frame bytes. An uncertain append retains its original value and frame
        //◆ custody.
        FactWriteAnswer RecordWindow(WindowFact window, MonotonicCut cut, CancellationToken cancellation);
        FactWriteAnswer RecordStill(StillFact still, MonotonicCut cut, CancellationToken cancellation);
        FactWriteAnswer RecordSample(ResourceSample sample, MonotonicCut cut, CancellationToken cancellation);
        //◆ Caller obligation: append a Gap only for an actually observed source or evidence loss, once, with its
        //◆ typed Kind, extent and obligation. Derived shortage is not an observed gap: a window's own frame
        //◆ shortage belongs to WindowFact.Missing, and a Required obligation closing unmet with no observed
        //◆ event is completeness and coverage, derived by its own readiness owner, never a second appended
        //◆ event here. Only a raw observed gap may source an EvidenceDegradation trigger; derived coverage may
        //◆ not, and Unknown or Withdrawn establishes no original degradation. Kind is not an origin tag.
        FactWriteAnswer RecordGap(GapFact gap, MonotonicCut cut, CancellationToken cancellation);
        //◆ Observed execution/session/receipt-time activity carrying no command attribution, kept in its own
        //◆ Evidence slot independent of the mandatory Commands course. Never fabricate a command owner for it.
        //◆ Received/Dropped/DroppedBytes/CountsExact/CallbacksActing are the observer's own cumulative
        //◆ execution-wide totals at this exact reading, never counts this one batch's Session owns and never
        //◆ summed by Record across rows; a reading may carry zero events and a null Session while these five
        //◆ still report real, durable coverage.
        FactWriteAnswer RecordSessionDiagnostics(UnassignedDiagnostics diagnostics, MonotonicCut cut,
            CancellationToken cancellation);
        FactWriteAnswer CloseCapture(CaptureClosure closure, MonotonicCut cut, CancellationToken cancellation);
        //◆ Job definitions follow CaptureClosed and reference canonical WindowIds, never a second frame catalog.
        FactWriteAnswer DefineJob(VideoJob job, MonotonicCut cut, CancellationToken cancellation);
    }
}
