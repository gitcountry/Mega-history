//◆ Scope:        Construct live kick or background dispatch without starting either during composition.
//◆ Best-known arts: composition root; explicit independent lifetimes; least authority.
//◇ Minimal sufficiency: foreground callers need only launch retirement, not recovery and encoder owners.
using System;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecution.Controls_OwnedProcesses;
namespace Mega.TestExecution.Settles_ExecutionObligations.Dispatches_OwedWork
{
    public static class UnitFactory
    {
        //◆ Invariant:    Kick and kick retirement share one instance and one process-root lifetime.
        public static void CreateKick(IIndependentLaunch launch, TimeSpan launchBudget, TimeProvider time,
            out IWorkKick kick, out IKickRetirement retirement)
        {
            var worker = new WorkerKick(launch, launchBudget, time);
            kick = worker;
            retirement = worker;
        }
        //◆ Invariant:    One DispatchFiles instance owns enumeration, Run and Waiter handles, and their retirement.
        public static void CreateDispatch(StorageRoot root, IRecovery recovery, IRecordRead record,
            string exclusionDirectory, int pageItems, TimeProvider time,
            out IWorkDispatch dispatch, out IWorkDispatchRetirement retirement)
        {
            var files = new DispatchFiles(exclusionDirectory, time);
            dispatch = new WorkDispatch(root, recovery, record, files, files, pageItems, time);
            retirement = files;
        }
    }
}
