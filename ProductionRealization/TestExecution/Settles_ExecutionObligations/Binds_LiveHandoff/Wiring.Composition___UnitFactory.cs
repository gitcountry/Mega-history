// ◆ Construction surface of unit Binds_LiveHandoff (box Settles_ExecutionObligations): inert wiring of its own
//   components and Adapters.
using System;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;

namespace Mega.TestExecution.Settles_ExecutionObligations.Binds_LiveHandoff
{
    // [Constraint] used only by Settles_ExecutionObligations's box composition (boundary guard MEGA003); each call
    //   builds new instances and forwards no operation.
    public static class UnitFactory
    {
        // [Constraint] the live release conditions.
        public static ILiveHandoff Create(IExecutionRead history, IAuthorityRead authority, IEvidenceFinalization finalization, IEvidenceRead evidence, IHostObservation observation, TimeProvider time, ExecutionReadPageBudget pageBudget, ExecutionReadWorkBudget workBudget, SourceReadPageBudget inventoryPageBudget, SourceReadWorkBudget inventoryWorkBudget)
        {
            return new LiveHandoff(history, authority, finalization, evidence, observation, time, pageBudget, workBudget, inventoryPageBudget, inventoryWorkBudget);
        }
    }
}
