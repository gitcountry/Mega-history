//◆ Construct live kick or background dispatch without starting either during composition.
//◆ Best-known arts: composition root; explicit independent lifetimes; least authority.
//◇ Minimal sufficiency: foreground callers need only launch retirement, not recovery and encoder owners.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.TestExecution.Controls_OwnedProcesses;
namespace Mega.TestExecution.Settles_ExecutionObligations.Dispatches_OwedWork
{
    public static class UnitFactory
    {
        //◆ One owner behind both offers, so the retirement joins the very launch call the kick admitted; the
        //◆  retirement reaches only the process root that composed the box.
        public static void CreateKick(IIndependentLaunch launch, TimeSpan launchBudget, TimeProvider time,
            out IWorkKick kick, out IKickRetirement retirement)
        {
            var worker = new WorkerKick(launch, launchBudget, time);
            kick = worker;
            retirement = worker;
        }
        //◆ One actual DispatchFiles instance serves both the folder-read and the exclusion ports and is the one
        //◆  retirement owner, so the same real Run/Waiter handles and the same real folder observation stay
        //◆  behind one owner, and the retirement closes the very handles the dispatcher's passes acquired and
        //◆  keeps holding between them.
        //◇ idleBound reaches no owner here: the dispatcher never waits, so the idle budget stays the runtime
        //◇ caller's own pacing and exit timing (WorkerOptions.IdleBound), and no owner below claims it.
        public static void CreateDispatch(StorageRoot root, IRecovery recovery, IRecordRead record,
            string exclusionDirectory, int pageItems, TimeSpan idleBound, TimeProvider time,
            out IWorkDispatch dispatch, out IWorkDispatchRetirement retirement)
        {
            var files = new DispatchFiles(exclusionDirectory, time);
            dispatch = new WorkDispatch(root, recovery, record, files, files, pageItems, time);
            retirement = files;
        }
    }
}
