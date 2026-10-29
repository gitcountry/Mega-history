// ◆ Construction surface of unit Dispatches_OwedWork (box Settles_ExecutionObligations): inert wiring of its own
//   components and Adapters.
using System;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;

namespace Mega.TestExecution.Settles_ExecutionObligations.Dispatches_OwedWork
{
    // [Constraint] used only by Settles_ExecutionObligations's box composition (boundary guard MEGA003); each call
    //   builds new instances and forwards no operation.
    public static class UnitFactory
    {
        // [Constraint] the caller-side kick with its retirement (one KickTenure), and the worker-side dispatch loop
        //   with its dispatch exclusion Adapter and its own run and census State. The independent launch reaches only
        //   the kick.
        public static void Create(IRecovery recovery, IInvocationRead invocations, IEvidenceRead evidence, IPublicationRead publication, IIndependentLaunch independentLaunch, string dispatchExclusionDirectory, WorkerLaunchTerms worker, TimeProvider time, SourceReadPageBudget inventoryPageBudget, SourceReadWorkBudget inventoryWorkBudget, PublicationReadWorkBudget publicationWorkBudget, int dispatchWindowItems, out IWorkKick kick, out IKickRetirement kickRetirement, out IWorkDispatch dispatch)
        {
            KickTenure tenure = new KickTenure(independentLaunch, worker, time);
            kick = tenure;
            kickRetirement = tenure;
            dispatch = new DispatchLoop(recovery, invocations, evidence, publication, new DispatchExclusion(dispatchExclusionDirectory, time), new DispatchRun(), new CensusTally(), time, inventoryPageBudget, inventoryWorkBudget, publicationWorkBudget, dispatchWindowItems);
        }
    }
}
