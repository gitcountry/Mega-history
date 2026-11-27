//◆ Scope: Carry a browser operation’s exact request and objective facts.
using System;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;

namespace Mega.BrowserAutomation.Operates_BrowserSessions
{
    //◆ BoundInference:
    //◆   From:       EffectAttempt
    //◆   Warrants:   A request for issuance on the admitted command’s exact record course. Only Record’s FreshIssued
    //◆               answer gives Browser effect authority.
    public sealed class EffectAttempt
    {
        public EffectAttempt(CommandReference command, string attemptId, EffectReason reason, string justification) { Command = command; AttemptId = attemptId; Reason = reason; Justification = justification; }
        public CommandReference Command { get; }
        public string AttemptId { get; }
        public EffectReason Reason { get; }
        public string Justification { get; }
    }

    public sealed class PerformRequest
    {
        public PerformRequest(SessionRef session, CommandIntent intent, string authoredTarget, string value,
            ImmutableArray<string> expectedValues, EffectAttempt attempt, TimeSpan pollInterval, MonotonicCut cut,
            BrowserReadSelection readSelection, bool singleObservation = false, MatchRule match = MatchRule.OrdinalEquals,
            bool negated = false, ImmutableArray<bool> expectedPatternFlags = default(ImmutableArray<bool>),
            ExpectedRequest expectedRequest = null, ServerRequestMethod serverMethod = ServerRequestMethod.None,
            WaitUntilOptions waitUntil = null, AccessibleRole role = AccessibleRole.None)
        { Session = session; Intent = intent; AuthoredTarget = authoredTarget; Value = value; ExpectedValues = expectedValues; Attempt = attempt; PollInterval = pollInterval; Cut = cut; ReadSelection = readSelection; SingleObservation = singleObservation; Match = match; Negated = negated; ExpectedPatternFlags = expectedPatternFlags; ExpectedRequest = expectedRequest; ServerMethod = serverMethod; WaitUntil = waitUntil; Role = role; }
        public SessionRef Session { get; }
        public CommandIntent Intent { get; }
        public string AuthoredTarget { get; }
        public AccessibleRole Role { get; }
        public string Value { get; }
        public ImmutableArray<string> ExpectedValues { get; }
        public BrowserReadSelection ReadSelection { get; }
        public EffectAttempt Attempt { get; }
        //◆ Invariant:    SingleObservation carries no interval and uses the whole original budget; polling needs a
        //◆               positive interval.
        public bool SingleObservation { get; }
        //◆ Invariant:    The frozen rule and polarity are applied per observed cell. PageLifecycle owns the
        //◆               intent-specific admissible shapes.
        public MatchRule Match { get; }
        public bool Negated { get; }
        //◆ Invariant:    Default pattern flags are all literal. Otherwise flags align with the expected values whose
        //◆               text supplies the pattern. The provider receives no expected value.
        public ImmutableArray<bool> ExpectedPatternFlags { get; }
        //◆ Invariant:    A declared request rides only an ActivateTarget. Browser keeps its expected status; the
        //◆               provider receives only method, origin, path and close point.
        public ExpectedRequest ExpectedRequest { get; }
        //◆ Invariant: A method other than None belongs only to a SendRequest with an effect attempt.
        public ServerRequestMethod ServerMethod { get; }
        public WaitUntilOptions WaitUntil { get; }
        public TimeSpan PollInterval { get; }
        //◆ Invariant:    Keep the one cut stamped at line arrival unchanged.
        public MonotonicCut Cut { get; }
    }

    //◆ BoundInference:
    //◆   From:       CompletionUnknown
    //◆   Warrants:   Withdrawal or loss after possible provider work, an unestablished reading or another unknown
    //◆               leaves the conclusion unestablished. Unreadable time cannot supply expiry, loss or success.
    //◆ Invariant:    Decide elapsed first. Cancelled requires withdrawal before both lapse and provider admission.
    //◆               Nonfresh issuance carries NotStarted and no dispatch; Refused preserves refusal.
    public enum EffectStatus { Concluded, CompletionUnknown, NotStarted, Refused, Cancelled }

    //◆ Invariant:    Keep opaque provider diagnostics. Reserved HTTP kinds carry ASCII JSON up to 2048 bytes with
    //◆               OmittedBytes zero, fixed exact session/window/response identities and receipt time. The endpoint
    //◆               strips user-info, query and fragment. Only HTTP/S 500–599 metadata is retained; body and headers
    //◆               are never read.
    //◆ BoundInference:
    //◆   From:       HTTP collection markers
    //◆   Warrants:   Window coverage, limits, omissions and unresolved reports. Idle windows retain context and console
    //◆               has an independent session stream. These markers supply no cause or outcome authority.
    //◆   LeavesOpen: The unpersisted tail and exact endpoint membership of omitted events.
    public sealed class DiagnosticEntry
    {
        public DiagnosticEntry(string kind, string message, int omittedBytes, ObservationTime observed) { Kind = kind; Message = message; OmittedBytes = omittedBytes; Observed = observed; }
        public string Kind { get; }
        public string Message { get; }
        public int OmittedBytes { get; }
        public ObservationTime Observed { get; }
    }

    public sealed class PollRecord
    {
        public PollRecord(int index, bool satisfied, ObservationTime observed) { Index = index; Satisfied = satisfied; Observed = observed; }
        public int Index { get; }
        public bool Satisfied { get; }
        public ObservationTime Observed { get; }
    }

    public sealed class EffectFacts
    {
        public EffectFacts(EffectStatus status, ObjectiveResultKind? conclusion, bool deliveryObserved, bool completionObserved, string providerCode, ImmutableArray<CommandDetail> details, ImmutableArray<DiagnosticEntry> diagnostics, DiagnosticsCollection diagnosticsCollection, ImmutableArray<PollRecord> polls, ObservationTime started, ObservationTime ended, BrowserRefusal refusal, IssueStatus? issueAnswer, EffectIssuance issued, long endedByLoss, bool budgetExpired = false)
        { Status = status; Conclusion = conclusion; DeliveryObserved = deliveryObserved; CompletionObserved = completionObserved; ProviderCode = providerCode; Details = details; Diagnostics = diagnostics; DiagnosticsCollection = diagnosticsCollection; Polls = polls; Started = started; Ended = ended; Refusal = refusal; IssueAnswer = issueAnswer; Issued = issued; EndedByLoss = endedByLoss; BudgetExpired = budgetExpired; }
        public EffectStatus Status { get; }
        public bool BudgetExpired { get; }
        //◆ Invariant:    A conclusion is fixed by the closing reading, elapsed first. An action or verification lapsed
        //◆               at its own cut is Failed even on late provider Done; standalone waits use WaitExpired. A
        //◆               satisfied result reached in time stays reached.
        //◆ BoundInference:
        //◆   From:       Undecided final pattern or unusable last selector count
        //◆   Warrants:   The conclusion remains unestablished under either polarity, including at expiry. Carry
        //◆               BudgetExpired and observed details. Retain an earlier usable count only on expiry between
        //◆               polls. Only authored-line policy interprets WaitExpired.
        //◆ BoundInference:
        //◆   From:       Unobservable
        //◆   Warrants:   A selector count whose provider definitely failed evaluation, regardless of the separate
        //◆               expiry fact. This establishes neither zero nor settled mismatch; other provider failures stay
        //◆               Failed.
        public ObjectiveResultKind? Conclusion { get; }
        //◆ BoundInference:
        //◆   From:       DeliveryObserved
        //◆   Warrants:   Provider positively reported mutation delivery in this invocation. Reads are false. Permission
        //◆               and start admission alone establish no delivery.
        public bool DeliveryObserved { get; }
        //◆ BoundInference:
        //◆   From:       CompletionObserved
        //◆   Warrants:   Final provider call returned Completed or Failed. A late settled call or one with unreadable
        //◆               closing time still establishes this independent fact.
        public bool CompletionObserved { get; }
        public string ProviderCode { get; }
        public ImmutableArray<CommandDetail> Details { get; }
        public ImmutableArray<DiagnosticEntry> Diagnostics { get; }
        //◆ Invariant:    HTTP collection standing is independent of operation status.
        public DiagnosticsCollection DiagnosticsCollection { get; }
        public ImmutableArray<PollRecord> Polls { get; }
        //◆ BoundInference:
        //◆   From:       Started
        //◆   Warrants:   Actual admission reading before the first provider call, after FreshIssued for mutation. Null
        //◆               means this invocation dispatched no call.
        //◆   LeavesOpen: Physical dispatch, delivered effect or the existence of an earlier attempt.
        public ObservationTime Started { get; }
        //◆ BoundInference:
        //◆   From:       Ended
        //◆   Warrants:   The deciding closing observation on the original cut, or null if unreadable. A later reading
        //◆               cannot substitute.
        //◆   LeavesOpen: Whether an unreadable closing time accompanied a returned response.
        public ObservationTime Ended { get; }
        public BrowserRefusal Refusal { get; }
        //◆ Invariant:    IssueAnswer is null when the operation did not ask for issuance.
        public IssueStatus? IssueAnswer { get; }
        public EffectIssuance Issued { get; }
        //◆ BoundInference:
        //◆   From:       EndedByLoss
        //◆   Warrants:   ReadBoundary sequence of this provider call’s own control loss or page closure, published
        //◆               before the answer, including a prior loss that ends the call. Ambient member exit, unrelated
        //◆               session loss and generic unavailability do not qualify. Zero means no own-call loss.
        public long EndedByLoss { get; }
    }

    public sealed class BrowserInterveneRequest
    {
        public BrowserInterveneRequest(ExecutionBinding binding, MonotonicCut cut) { Binding = binding; Cut = cut; }
        public ExecutionBinding Binding { get; }
        public MonotonicCut Cut { get; }
    }

    public enum BrowserInterveneStatus { ClosedBeforeAdmission, Failed, Unknown, NothingOutstanding }

    public sealed class BrowserInterveneAnswer
    {
        public BrowserInterveneAnswer(BrowserInterveneStatus status, ObservationTime observed)
            : this(status, observed, new ResponsePolicyClosure(ResponsePolicyClosureKind.Unestablished, null)) { }
        public BrowserInterveneAnswer(BrowserInterveneStatus status, ObservationTime observed, ResponsePolicyClosure responsePolicy)
        { Status = status; Observed = observed; ResponsePolicy = responsePolicy
                ?? new ResponsePolicyClosure(ResponsePolicyClosureKind.Unestablished, null); }
        public BrowserInterveneStatus Status { get; }
        public ObservationTime Observed { get; }
        public ResponsePolicyClosure ResponsePolicy { get; }
    }
}
