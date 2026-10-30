// ◆ Construction surface of unit ActivatesAndIndexes_Executions (box Maintains_ExecutionRecord): inert wiring of its
//   own components and Adapters.
using System;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord.Commits_ExecutionHistory;

namespace Mega.TestExecution.Maintains_ExecutionRecord.ActivatesAndIndexes_Executions
{
    // [Constraint] used only by Maintains_ExecutionRecord's box composition (boundary guard MEGA003); each call builds
    //   new instances and forwards no operation.
    public static class UnitFactory
    {
        // [Constraint] the activation catalog with its store Adapter and its Changing pause, offered as activation and
        //   invocation read.
        public static void Create(StorageRoot root, IActivationCommit commit, IExecutionRead history, IExecutionWriteTail writeTail, TimeProvider time, ExecutionReadPageBudget pageBudget, ExecutionReadWorkBudget workBudget, int catalogWindowItems, ExecutionReadAdmissionLimits catalogReadLimits, out IExecutionActivation activation, out IInvocationRead invocations)
        {
            ActivationCatalog catalog = new ActivationCatalog(root, commit, history, new CatalogStore(root, writeTail, time, catalogWindowItems), new ChangingPause(time), time, pageBudget, workBudget, catalogReadLimits);
            activation = catalog;
            invocations = catalog;
        }
    }
}
