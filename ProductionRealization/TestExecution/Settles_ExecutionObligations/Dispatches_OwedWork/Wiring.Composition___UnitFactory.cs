//◆ Inert wiring of this unit's own components.
using System;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;

namespace Mega.TestExecution.Settles_ExecutionObligations.Dispatches_OwedWork
{
    //◆ used only by Settles_ExecutionObligations's box composition or this unit's own unit test
    //◆  (boundary guard MEGA003); each call builds new instances and forwards no operation.
    public static class UnitFactory
    {
        public static void Create(IRecovery recovery, IInvocationRead invocations, IEvidenceRead evidence, IPublicationRead publication, IIndependentLaunch independentLaunch, string dispatchExclusionDirectory, WorkerLaunchTerms worker, TimeProvider time, SourceReadPageBudget inventoryPageBudget, SourceReadWorkBudget inventoryWorkBudget, PublicationReadWorkBudget publicationWorkBudget, int dispatchWindowItems, out IWorkKick kick, out IKickRetirement kickRetirement, out IWorkDispatch dispatch)
        {
            WorkerKick workerKick = new WorkerKick(independentLaunch, worker, time);
            kick = workerKick;
            kickRetirement = workerKick;
            dispatch = new DispatchLoop(recovery, invocations, evidence, publication, new DispatchExclusion(dispatchExclusionDirectory, time), new DispatchRun(), new CensusTally(), time, inventoryPageBudget, inventoryWorkBudget, publicationWorkBudget, dispatchWindowItems);
        }
    }
}
