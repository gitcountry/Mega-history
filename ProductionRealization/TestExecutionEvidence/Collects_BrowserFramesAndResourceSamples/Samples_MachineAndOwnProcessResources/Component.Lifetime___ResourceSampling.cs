//◆ Run the independent cadence activity and retain its one original sample until accepted or disclosed.
//◆ Best-known arts: owner-driven stop and join; original-cut admission; honest missingness.
//◇ Minimal sufficiency: sampler receives only sample admission, never RecordCapture closure or job authority.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecution.Controls_OwnedProcesses;
namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Samples_MachineAndOwnProcessResources
{
    internal sealed class ResourceSampling : ISeriesControl
    {
        internal ResourceSampling(IHostObservation observation, IOwnedProcessRead own, TimeProvider time)
        { throw new System.NotImplementedException(); }
        public CaptureAnswer Start(ActivationSnapshot activation, ISampleAdmission admission, MonotonicCut executionCut,
            CancellationToken cancellation)
        { throw new System.NotImplementedException(); }
        public SeriesStopAnswer Stop(ObservationTime sourceCutoff)
        { throw new System.NotImplementedException(); }
        public SeriesStopAnswer Retire(MonotonicCut cut, CancellationToken cancellation)
        { throw new System.NotImplementedException(); }
    }
}
