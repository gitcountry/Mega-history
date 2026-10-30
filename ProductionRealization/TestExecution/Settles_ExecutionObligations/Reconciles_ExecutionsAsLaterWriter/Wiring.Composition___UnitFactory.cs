//◆ Inert wiring of this unit's own components.
using System;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;

namespace Mega.TestExecution.Settles_ExecutionObligations.Reconciles_ExecutionsAsLaterWriter
{
    //◆ used only by Settles_ExecutionObligations's box composition or this unit's own unit test
    //◆  (boundary guard MEGA003); each call builds new instances and forwards no operation.
    public static class UnitFactory
    {
        public static IRecovery Create(IExecutionAuthority authority, IExecutionRecoveryRecord recovery, IExecutionRead history, IEvidenceIntake intake, IVideoJobs jobs, IEvidenceFinalization finalization, IEvidenceRead evidence, IVideoProcessing video, IReviewPublication publication, ITemporaryFrameCleanup temporaryFrames, IOwnedProcessControl processes, IHostObservation observation, TimeProvider time, ExecutionReadPageBudget readPageBudget, ExecutionReadWorkBudget readWorkBudget, SourceReadPageBudget inventoryPageBudget, SourceReadWorkBudget inventoryWorkBudget, int activeBindingCapacity)
        {
            return new LaterWriterReconciliation(authority, recovery, history, intake, jobs, finalization, evidence, video, publication, temporaryFrames, processes, observation, time, readPageBudget, readWorkBudget, inventoryPageBudget, inventoryWorkBudget, activeBindingCapacity);
        }
    }
}
