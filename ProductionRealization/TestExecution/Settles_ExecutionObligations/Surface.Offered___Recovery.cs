// ◆ Fresh-process reconciliation of one execution's owed work.
using System.Threading;

namespace Mega.TestExecution.Settles_ExecutionObligations
{
    public interface IRecovery
    {
        // [Constraint] ReconcileExecution [REQ-010, REQ-028, REQ-009, REQ-043]: As the later writer, settle uncertain
        //   commits, elect from established loss, process owed jobs, seal and publish; never replay a browser effect.
        // [Constraint] Precondition: the caller holds no grant; this operation acquires the execution's authority
        //   itself, retires it before answering and never nests an acquisition. Its only caller is the shared worker
        //   (Dispatches_OwedWork): first for the execution its launching kick named (RunDispatchRequest.Kicked), then
        //   for each execution its census selects; it treats Busy as normal, to retry later. The operator never calls
        //   this: an operator's exact recovery request reaches it only through IWorkKick, which launches the worker.
        ReconcileAnswer ReconcileExecution(ReconcileRequest request, CancellationToken cancellation);
    }
}
