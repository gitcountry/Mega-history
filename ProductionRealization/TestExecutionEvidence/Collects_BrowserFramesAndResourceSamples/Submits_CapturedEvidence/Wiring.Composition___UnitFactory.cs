//◆ Builds capture's one submission path to Maintains_EvidenceInventory; construction is inert.
using System;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;

namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Submits_CapturedEvidence
{
    //◆ used only by Collects_BrowserFramesAndResourceSamples's box composition or this unit's own unit test
    //◆  (boundary guard MEGA003); each call builds new instances and forwards no operation.
    public static class UnitFactory
    {
        public static IEvidenceSubmission Create(IEvidenceIntake intake, IVideoJobs jobs, IWindowFrames windows, TimeProvider time)
        {
            return new EvidenceSubmissionFromRegistrationToRetirement(intake, jobs, windows, time);
        }
    }
}
