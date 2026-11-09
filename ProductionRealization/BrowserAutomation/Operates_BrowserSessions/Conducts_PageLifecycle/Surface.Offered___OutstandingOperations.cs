//◆ Scope: Track exact operation admission, cancellation and retirement.
//◆ Best-known arts: state encapsulation; identity-bound cancellation.
//◇ Minimal sufficiency: a stop request and an actual joined operation remain separate observations.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;

namespace Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    //◆ Invariant:    The owner latches one private-host binding from PageLifecycle’s establishment. A read-only
    //◆               operation takes the stored exact session binding without issuance or a fabricated activation.
    internal interface IOutstandingOperations
    {
        //◆ Duty:
        //◆   Actor:      Owner
        //◆   Do:         Check invalid binding, original elapsed cut, withdrawal, foreign, closed and busy in that
        //◆               order. Latch the first well-formed owned binding. Reserve pending setup before creating the
        //◆               source and caller registration. Unavailable identifies setup failure. Late resources stay
        //◆               owned until actual cleanup.
        //◆ BoundInference:
        //◆   From:       Registered
        //◆   Warrants:   The one new exact operation capability, holding the unchanged operation cut on the received
        //◆               clock. Refusals return no capability.
        //◆ BoundInference:
        //◆   From:       Busy
        //◆   Warrants:   The previous tail still acts. Caller maps to BrowserRefusal.OperationOwed.
        OperationRegistrationStatus Register(ExecutionBinding binding, MonotonicCut operationCut, CancellationToken caller, out IOutstandingOperation operation);

        //◆ Precondition: Use PageLifecycle’s validated current-host binding; a foreign known binding changes nothing.
        //◆ Duty:
        //◆   Actor:      Owner
        //◆   Do:         Latch closure even before registration or with none current. Refuse all future registration
        //◆               and provider starts. Request at most one owned delivery per registration and return without
        //◆               running provider cancellation callbacks. Queued or failed delivery remains owned.
        //◆ BoundInference:
        //◆   From:       ClosedBeforeAdmission
        //◆   Warrants:   Closure preceded any admitted use. There was no admitted provider use to stop.
        //◆ BoundInference:
        //◆   From:       MayHaveStarted
        //◆   Warrants:   A use was admitted and may still act.
        OperationStopStatus RequestStop(ExecutionBinding binding);

        //◆ Precondition:
        //◆   Requires:   Supply a well-formed, non-foreign binding. Foreign or malformed throws without change; unbound
        //◆               latches it.
        //◆   By:         Caller
        //◆ Duty:
        //◆   Actor:      Owner
        //◆   Do:         Close admission and request delivery before joining pending setup, use, registrations,
        //◆               callbacks and disposal. Preserve ownership on retry. Drive provider/process cleanup
        //◆               concurrently when needed, without holding memory gates across calls.
        //◆ BoundInference:
        //◆   From:       Retired
        //◆   Warrants:   All resources actually joined. Otherwise return Owed or elapsed-first Expired/Cancelled with
        //◆               outstanding registration count.
        BrowserRetireStatus Retire(ExecutionBinding binding, MonotonicCut cut, CancellationToken caller, out int outstandingOperations);

        //◆ BoundInference:
        //◆   From:       Read
        //◆   Warrants:   Nonblocking standing. The read requests no closure.
        BindingStanding ReadBinding(ExecutionBinding binding);
    }

    internal interface IOutstandingOperation
    {
        //◆ Invariant:    The exact token stays owned through Finish and any explicit provider tail. Cancelling or
        //◆               disposing its source does not establish a join.
        CancellationToken Token { get; }

        //◆ Duty:
        //◆   Actor:      Caller
        //◆   Do:         Before every dispatch or poll, recheck the held cut elapsed first, then original withdrawal
        //◆               and stop/retirement flags. Mutation also needs earlier FreshIssued. Delayed delivery never
        //◆               admits a start.
        //◆ BoundInference:
        //◆   From:       Admitted
        //◆   Warrants:   The start-admission linearization point. Earlier stop prevents admission. A later stop cannot
        //◆               retract it; a preempted caller may still physically start.
        //◆   LeavesOpen: Whether the provider call actually starts.
        ProviderUseAdmission TryAdmitProviderUse();

        //◆ BoundInference:
        //◆   From:       Poll wait ended
        //◆   Warrants:   Interval elapsed, the original cut lapsed, the caller withdrew or admission closed.
        //◆               TryAdmitProviderUse decides dispatch separately.
        void AwaitNextPoll(TimeSpan interval);

        //◆ Duty:
        //◆   Actor:      Owner
        //◆   Do:         Close the exact registration and mark its use finished only when established. Join and destroy
        //◆               its own resources within this wait. Owed, Expired or Cancelled retains the tail.
        //◆ Invariant:    An old Finish or callback cannot remove or cancel a replacement. Slot and source stay
        //◆               unavailable while the old tail can act.
        OperationFinishStatus Finish(MonotonicCut cut, CancellationToken caller);
    }
}
