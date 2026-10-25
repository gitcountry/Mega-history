// ◆ The kick from a released host or an operator's exact recovery request, its retirement, and the transient shared
//   worker's census.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecution.Settles_ExecutionObligations
{
    // [Constraint] The narrow kick view: what a released host and the operator's exact recovery request may call. It
    //   launches the shared worker and never reconciles, encodes or qualifies in the caller's process.
    public interface IWorkKick
    {
        // [Constraint] KickSharedWorker [REQ-017, REQ-034, REQ-010]: Admit at most one bounded worker launch attempt at
        //   a time, without blocking the caller and without writing. Enqueued: this request's attempt was admitted; it
        //   is a requested launch, never that anything settled, and the outcome is read through readiness and final
        //   wait. Busy: this owner's one attempt is still acting, so nothing was admitted for this request. Closed:
        //   retirement has begun. The launched worker reconciles the kicked execution once first, whether or not its
        //   census would select it (a killed host leaves no handoff), then runs its census. Work a released host handed
        //   off stays durably owed whatever the attempt observed. An exact recovery request answered Busy or Closed was
        //   not admitted. An admitted attempt's result (KickRetireAnswer.Last: disposition and observed creation) never
        //   says whether the execution was reconciled, and a launch that finds a waiter already present exits without
        //   processing its kicked execution. When no worker was created, the accepted work stays Pending until a later
        //   activation or explicit recovery resumes it (PRODUCT's job-wait condition and OQ-07; no restart service is
        //   approved). The operator reads durable readiness and, while it is not settled, requests again
        //   (reconciliation is exact and idempotent).
        KickAnswer Kick(KickRequest request);
    }

    // [Constraint] The kick's own native tail, held only by the entry that called the root (never by a participant).
    public interface IKickRetirement
    {
        // [Constraint] RetireKick [REQ-034]: Close kick admission, then answer Retired once this owner's admitted
        //   launch attempt has returned, otherwise Owed within the caller's cut and token. An attempt that returned at
        //   its cut or on withdrawal while creation still acted may leave a tail in the process owner (a late
        //   creation's temporary pin); that tail is the owned-process box's, joined by the root's acquisition
        //   retirement, never here. It never waits for the launched worker, its census or any video. The answer carries
        //   the bounded attempt observations for the entry's log, effect and disposition kept apart; it never infers
        //   dispatch or settlement from them.
        KickRetireAnswer Retire(MonotonicCut cut, CancellationToken cancellation);
    }

    public interface IWorkDispatch
    {
        // [Constraint] RunDispatch [REQ-028, REQ-017]: Census owed handoff work under the Run and Waiter exclusions,
        //   reconcile each execution and exit after the idle bound; the census is a catalog traversal, and only a
        //   complete clean one (TraversalComplete) lets the idle bound start, while a Partial census retries. The
        //   Waiter holder owns the discovery of every kick that coalesced on it: it leaves without Run only after
        //   closing Waiter and then completing a fresh census that lists no owed product work. No permanent service.
        DispatchSummary RunDispatch(RunDispatchRequest request, CancellationToken cancellation);
    }
}
