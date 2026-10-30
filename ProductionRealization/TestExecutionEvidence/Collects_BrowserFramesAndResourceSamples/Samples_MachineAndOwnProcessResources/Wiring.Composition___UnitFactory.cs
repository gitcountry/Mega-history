//◆ Builds one execution's steady resource sampling loop; construction is inert.
using System;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Submits_CapturedEvidence;

namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Samples_MachineAndOwnProcessResources
{
    //◆ used only by Collects_BrowserFramesAndResourceSamples's box composition or this unit's own unit test
    //◆  (boundary guard MEGA003); each call builds new instances and forwards no operation.
    public static class UnitFactory
    {
        public static ISeriesControl Create(IHostObservation observation, IEvidenceSubmission submission, IOwnedProcessRead owned, TimeProvider time)
        {
            return new CadenceSamplingLoop(observation, submission, owned, time);
        }
    }
}
