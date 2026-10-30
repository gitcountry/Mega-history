// ◆ Construction surface of unit Samples_MachineAndOwnProcessResources (box Collects_BrowserFramesAndResourceSamples):
//   inert wiring of its own components and Adapters.
using System;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Submits_CapturedEvidence;

namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Samples_MachineAndOwnProcessResources
{
    // [Constraint] used only by Collects_BrowserFramesAndResourceSamples's box composition, its own unit test and the
    //   unit test of Conducts_CaptureLifecycle through Create, whose every offer that unit's factory receives (boundary
    //   guard MEGA003); each call builds new instances and forwards no operation.
    public static class UnitFactory
    {
        // [Constraint] the cadence sampling loop.
        public static ISeriesControl Create(IHostObservation observation, IEvidenceSubmission submission, IOwnedProcessRead owned, TimeProvider time)
        {
            return new CadenceSamplingLoop(observation, submission, owned, time);
        }
    }
}
