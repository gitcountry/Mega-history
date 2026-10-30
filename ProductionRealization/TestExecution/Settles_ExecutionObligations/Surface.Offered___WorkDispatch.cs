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
        //   retirement has begun. The launched worker starts with the kicked execution whether or not its census
        //   selects it (a killed host leaves no handoff); IWorkDispatch governs its bounded call-owned retry. Work
        //   handed off stays durably owed whatever the attempt observed. An exact recovery request answered Busy or
        //   Closed was not admitted. An admitted attempt's result (KickRetireAnswer.Last: disposition and observed
        //   creation) never says whether the execution was reconciled, and a launch that finds a waiter already present
        //   exits without processing its kicked execution. When no worker was created, the accepted work stays Pending
        //   until a later activation or explicit recovery resumes it (PRODUCT's job-wait condition and OQ-07; no
        //   restart service is approved). The operator reads durable readiness and, while it is not settled, requests
        //   again (reconciliation is exact and idempotent).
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
        // [Constraint] RunDispatch [REQ-028, REQ-017]: Traverse owed work in finite ordinal catalog windows under Run
        //   and Waiter exclusions; service every route retained by the recovery owner. One candidate attempt per
        //   complete monotone sweep; a window never caps membership. Genuine Pending, Busy and transient pressure
        //   keep bounded backoff. Partial, failed or unread discovery retries and never establishes clean idle.
        //   The original kicked target is attempted first while retained, at most once per sweep. Retain it for later
        //   already-required sweeps after a positive retry or Refused/null/throw; retention never itself keeps the
        //   worker alive or establishes held memory. Clear on an actual non-failure non-keep answer, complete actual
        //   owner-snapshot transfer, or call exit. Held and catalog service deduplicate the full binding identity.
        //   After a complete sweep and held-route service, Refused, null or thrown reconciliation with no positive
        //   retry reason answers Unavailable; durable work stays owed for a later trigger. Idle requires the whole
        //   fresh no-product traversal after IdleBound. The Waiter holder owns every coalesced kick: after closing
        //   Waiter it leaves without Run only after a complete fresh census lists no owed product work. No permanent
        //   service or pending-work expiry. Summary counts are observations, never work settlement or native release.
        DispatchSummary RunDispatch(RunDispatchRequest request, CancellationToken cancellation);
    }
}
