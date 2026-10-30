// ◆ Construction surface of unit Submits_CapturedEvidence (box Collects_BrowserFramesAndResourceSamples): inert wiring
//   of its own components and Adapters.
using System;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;

namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Submits_CapturedEvidence
{
    // [Constraint] used only by Collects_BrowserFramesAndResourceSamples's box composition, its own unit test and the
    //   unit test of Conducts_CaptureLifecycle and Samples_MachineAndOwnProcessResources through Create, whose every
    //   offer that unit's factory receives (boundary guard MEGA003); each call builds new instances and forwards no
    //   operation.
    public static class UnitFactory
    {
        // [Constraint] the evidence submission from registration to retirement.
        public static IEvidenceSubmission Create(IEvidenceIntake intake, IVideoJobs jobs, IWindowFrames windows, TimeProvider time)
        {
            return new EvidenceSubmissionFromRegistrationToRetirement(intake, jobs, windows, time);
        }
    }
}
