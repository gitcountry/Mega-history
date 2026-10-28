// ◆ Own-unit start admission, exact operation cancellation and its owned retirement.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    // [Constraint] one private host's execution binding, supplied by PageLifecycle from its establishment request and
    //   retained with the exact session. A read-only call gets that stored binding, never issuance or a fabricated
    //   activation id.
    internal interface IOutstandingOperations
    {
        // [Constraint] reserve pending setup before creating a source/caller registration. Registered alone returns a
        //   new exact operation capability; refusal returns null. Hold operationCut unchanged on the received clock.
        //   Busy retains the old tail and maps to BrowserRefusal.OperationOwed. Closed/foreign/cancelled/expired
        //   publishes no capability; resources arriving after closure remain owned until actually cleaned, never
        //   orphaned by a refused answer. Decided in order: Invalid binding, the cut elapsed first (Expired), caller
        //   withdrawal (Cancelled), Foreign, Closed, Busy; Unavailable when the source or caller registration could
        //   not be created. The first well-formed binding latches the owned one.
        OperationRegistrationStatus Register(ExecutionBinding binding, MonotonicCut operationCut, CancellationToken caller, out IOutstandingOperation operation);

        // [Constraint] close future registration/provider admission for this exact host binding, even before/pending
        //   Register. A foreign known binding changes nothing. Before any use admission: ClosedBeforeAdmission;
        //   otherwise MayHaveStarted. Both request at most one owned delivery per registration and return without
        //   running provider Cancel callbacks. No current registration still latches closure. DeliveryQueued/Failed is
        //   not an observed provider stop; a queued or failed delivery stays governed. Only PageLifecycle's validated
        //   current-host binding may establish this scope.
        OperationStopRequest RequestStop(ExecutionBinding binding);

        // [Constraint] close admission at once, request necessary delivery, then join pending setup, protocol/token
        //   use, caller registrations, delivery callbacks and disposal. Retired only when all finished; otherwise
        //   Owed/Expired/Cancelled, elapsed first, with the actual outstanding registration count. Retry keeps
        //   ownership. Drive provider/process cleanup alongside this join if that cleanup is needed for progress; never
        //   hold memory locks across calls. Precondition: a well-formed binding that is not foreign
        //   (ArgumentException, changing nothing); an unbound host latches it.
        BrowserRetireStatus Retire(ExecutionBinding binding, MonotonicCut cut, CancellationToken caller, out int outstandingOperations);

        // [Constraint] non-blocking, latches nothing.
        BindingStanding ReadBinding(ExecutionBinding binding);
    }

    internal interface IOutstandingOperation
    {
        // [Constraint] this exact registration's token, not a CancellationTokenSource. Provider use of it stays
        //   governed until Finish and any explicit provider tail have ended; cancellation/source disposal is not
        //   evidence of that join.
        CancellationToken Token { get; }

        // [Constraint] immediately before EVERY provider dispatch (including each Observe poll), read elapsed first
        //   from the held original cut, then original caller cancellation and synchronous stop/retire admission flags.
        //   Admitted is the start-admission linearization point, not an observed physical provider start. Stop before
        //   it prevents admission; a stop after it may race a preempted caller before the actual call: preserve
        //   Unknown, never claim prevention/stop. A state-changing dispatch also needs its own earlier FreshIssued; a
        //   delayed delivery token grants no admission.
        ProviderUseAdmission TryAdmitProviderUse();

        // [Constraint] blocks until `interval` has elapsed on the received clock, the held original cut lapses, the
        //   caller withdraws or stop/retire/finish closes this registration, whichever is first. It decides nothing:
        //   the next TryAdmitProviderUse does.
        void AwaitNextPoll(TimeSpan interval);

        // [Constraint] close this exact registration's admission, mark its protocol/token use finished when
        //   established, and join/destroy only its own resources within this call's cut/token. Owed/Expired/Cancelled
        //   retains every tail. An old Finish/caller callback cannot remove or cancel a replacement; no slot/source
        //   reuse while its old tail can act.
        OperationFinishStatus Finish(MonotonicCut cut, CancellationToken caller);
    }
}
