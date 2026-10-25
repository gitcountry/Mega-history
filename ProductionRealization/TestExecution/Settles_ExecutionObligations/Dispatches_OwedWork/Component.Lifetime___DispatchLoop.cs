// ◆ The shared worker's whole run: Waiter and Run exclusions, kicked-first reconciliation, census and idle exit.
using System;
using System.Threading;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;

namespace Mega.TestExecution.Settles_ExecutionObligations.Dispatches_OwedWork
{
    // [Constraint] Owns: the worker-side protocol over the Run and Waiter locks, run on the entry's thread within
    //   RunDispatch. Start: take Waiter or exit (WaiterAlreadyPresent: the present holder owns this kick's discovery;
    //   this run does not process its kicked execution). Holding Waiter, take Run in WaiterBound slices. When a slice
    //   elapses: close Waiter first, then complete a fresh census; if it lists owed product work or is Partial, start
    //   again from taking Waiter, otherwise exit WaiterBoundElapsed. So the Waiter holder never leaves without
    //   discovering every handoff that coalesced on it. Holding Run: close Waiter; reconcile the kicked execution
    //   (RunDispatchRequest.Kicked) once first, whether or not a handoff names it; then census (an execution whose
    //   handoff names owed product work (Publish is no longer owed once ReadPublication reads Found or Failed), or
    //   whose EvidenceSnapshot.OpenCleanup is not empty, also after seal and publication); reconcile each; repeat after
    //   a bounded backoff while product work is pending or CPU-paused; after a complete clean census with none, wait
    //   the idle bound and census again; with still none, close Run and exit Idle. Each ReconcileRequest carries only
    //   the binding and a cut stamped for it; the reconciliation owns its own Holder. Cleanup still owed after its
    //   attempt in this run does not hold the worker: the next trigger's census selects it again. Cancellation closes
    //   whatever lock is held before answering Cancelled. A ReconciliationBudget that is not positive and finite is
    //   refused (Unavailable) before any lock is taken; this loop does not rely on its Entry alone.
    // [Constraint] Excludes: decide what work is owed (Maintains_EvidenceInventory), reconcile itself (IRecovery),
    //   launch anything or kill a process.
    internal sealed class DispatchLoop : IWorkDispatch
    {
        private readonly IRecovery _recovery;
        private readonly IInvocationRead _invocations;
        private readonly IEvidenceRead _evidence;
        private readonly IPublicationRead _publication;
        private readonly IDispatchExclusion _exclusion;
        private readonly TimeProvider _time;

        internal DispatchLoop(IRecovery recovery, IInvocationRead invocations, IEvidenceRead evidence, IPublicationRead publication, IDispatchExclusion exclusion, TimeProvider time)
        {
            _recovery = recovery;
            _invocations = invocations;
            _evidence = evidence;
            _publication = publication;
            _exclusion = exclusion;
            _time = time;
        }

        public DispatchSummary RunDispatch(RunDispatchRequest request, CancellationToken cancellation) { throw new NotImplementedException(); }
    }
}
