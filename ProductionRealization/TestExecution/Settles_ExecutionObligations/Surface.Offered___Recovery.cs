// ◆ Fresh-process reconciliation of one execution's owed work.
using System.Collections.Immutable;
using System.Threading;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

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
        // [Constraint] Admit the binding before acquisition or new effects against the finite union of this owner's
        //   grant/scope, job continuation and frozen finding. Existing holdings remain serviceable at capacity; a new
        //   binding without a slot answers Unavailable without an effect. Only total confirmed clearance frees a slot.
        ReconcileAnswer ReconcileExecution(ReconcileRequest request, CancellationToken cancellation);
        // [Constraint] ReadRetainedBindings: this owner's process-memory bindings with a held grant, adoption scope,
        //   job continuation or frozen process finding, each once and at most ActiveBindingCapacity. One dispatch
        //   caller, never concurrent with reconciliation. Acquires nothing and performs no effect. A present empty
        //   array establishes only that this owner holds no route; default is unknown, never empty durable work.
        ImmutableArray<ExecutionBinding> ReadRetainedBindings();
    }
}
