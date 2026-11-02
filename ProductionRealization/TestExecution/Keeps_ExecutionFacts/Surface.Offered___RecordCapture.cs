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
        FactWriteAnswer RecordGap(GapFact gap, MonotonicCut cut, CancellationToken cancellation);
        FactWriteAnswer CloseCapture(CaptureClosure closure, MonotonicCut cut, CancellationToken cancellation);
        //◆ Job definitions follow CaptureClosed and reference canonical WindowIds, never a second frame catalog.
        FactWriteAnswer DefineJob(VideoJob job, MonotonicCut cut, CancellationToken cancellation);
    }
}
