//◆ Construct resource sampling independently of optional frame capture.
//◆ Best-known arts: composition root; producer-declared sink; dependency inversion.
//◇ Minimal sufficiency: no Lifecycle or RecordCapture back-reference enters the sampling unit.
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
    public static class UnitFactory
    {
        //◆ One series activity per execution, holding only the two observation surfaces and the one supplied clock.
        //◆  Its sample sink arrives later, at Start, so this construction carries no capture lifecycle, frame or
        //◆  Record back-reference and cannot be wired into one.
        public static ISeriesControl Create(IHostObservation observation, IOwnedProcessRead own, TimeProvider time)
        { return new ResourceSampling(observation, own, time); }
    }
}
