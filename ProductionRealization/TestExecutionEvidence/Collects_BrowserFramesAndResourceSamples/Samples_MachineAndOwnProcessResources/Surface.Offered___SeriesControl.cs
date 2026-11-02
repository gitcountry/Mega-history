//◆ Own resource-only cadence, one frozen uncertain sample and its disclosed gap through actual join.
//◆ Best-known arts: explicit activity lifetime; immutable retry values; bounded backpressure.
//◇ Minimal sufficiency: one sample and one merged gap replace batches, another queue and a probe/retry engine.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Samples_MachineAndOwnProcessResources
{
    public interface ISampleAdmission
    {
        //◆ Implemented by Conducts Protocol: short priority decision, release its State lock, then Record append here.
        SampleAdmissionAnswer Admit(ResourceSample sample, MonotonicCut originalCut, CancellationToken cancellation);
    }
    public interface ISeriesControl
    {
        CaptureAnswer Start(ActivationSnapshot activation, ISampleAdmission admission, MonotonicCut executionCut,
            CancellationToken cancellation);
        SeriesStopAnswer Stop(ObservationTime sourceCutoff);
        SeriesStopAnswer Retire(MonotonicCut cut, CancellationToken cancellation);
    }
}
