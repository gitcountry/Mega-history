//◆ One supported operation's request and its objective facts.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;

namespace Mega.BrowserAutomation.Operates_BrowserSessions
{
    //◆ which admitted command and attempt the browser asks the record to issue, on its exact record course. It
    //◆  is a request for issuance, never an authorization: only the record's FreshIssued answer to the browser itself
    //◆  permits the effect.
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
        public PerformRequest(SessionRef session, CommandIntent intent, string authoredTarget, string value, ImmutableArray<string> expectedValues, EffectAttempt attempt, TimeSpan pollInterval, MonotonicCut cut, BrowserReadSelection readSelection, bool singleObservation = false, MatchRule match = MatchRule.OrdinalEquals, bool negated = false, ImmutableArray<bool> expectedPatternFlags = default(ImmutableArray<bool>))
        { Session = session; Intent = intent; AuthoredTarget = authoredTarget; Value = value; ExpectedValues = expectedValues; Attempt = attempt; PollInterval = pollInterval; Cut = cut; ReadSelection = readSelection; SingleObservation = singleObservation; Match = match; Negated = negated; ExpectedPatternFlags = expectedPatternFlags; }
        public SessionRef Session { get; }
        public CommandIntent Intent { get; }
        public string AuthoredTarget { get; }
        public string Value { get; }
        public ImmutableArray<string> ExpectedValues { get; }
        public BrowserReadSelection ReadSelection { get; }
        //◆ Required for a state-changing operation; null for a read-only verification or wait.
        public EffectAttempt Attempt { get; }
        //◆ This read decides on its first observation and never polls again, so it carries no interval; a
        //◆  polling read carries a positive one. The cut is unaffected either way: a single observation still
        //◆  runs under the whole supplied budget and never gains a shorter or separate one.
        public bool SingleObservation { get; }
        //◆ The comparison and polarity this operation's own frozen meaning decided, carried once on this request
        //◆  and applied to each observed value. They reach only a property verification; every other operation
        //◆  supplies their defaults and is refused if it does not.
        public MatchRule Match { get; }
        public bool Negated { get; }
        //◆ Which expected values this operation carries as patterns rather than literals, aligned by position.
        //◆  The pattern text is in the expected value itself; nothing of it reaches the page provider, which
        //◆  receives no expected value at all. Default means every value is a literal.
        public ImmutableArray<bool> ExpectedPatternFlags { get; }
        public TimeSpan PollInterval { get; }
        //◆ the line's one original cut, stamped from its arrival: Bound is the operation's whole budget,
        //◆  never restarted, extended or recomputed by this box.
        public MonotonicCut Cut { get; }
    }

    //◆ how this invocation ended, elapsed first. Concluded: Conclusion holds its objective conclusion; the
    //◆  operation's own lapse, once read, always concludes, so it is never a separate status. Cancelled: the caller
    //◆  withdrew before the cut lapsed and before any provider work was admitted. CompletionUnknown: the objective
    //◆  conclusion is unestablished, whether or not a start was observed: a withdrawal or loss (EndedByLoss) after
    //◆  provider work may have begun, a generic unknown, or a failed start or closing reading; no success, loss or
    //◆  expiry is invented from an unreadable time. NotStarted: the record's issuance answer was not FreshIssued for
    //◆  another reason (IssueAnswer names it) and nothing was performed. Refused: Refusal says why; nothing was
    //◆  performed.
    public enum EffectStatus { Concluded, CompletionUnknown, NotStarted, Refused, Cancelled }

    //◆ open provider facts stay opaque to durable consumers. Chrome's version 1 HTTP kinds are
    //◆  mega.http.response.v1 (actual HTTP/S 500..599 metadata) and mega.http.collection.v1 (begin/end window).
    //◆  Their complete ASCII JSON is at most 2048 bytes with OmittedBytes 0; body/headers are never read. Reserved
    //◆  markers identify exact session occurrence/window/response ordinals and retain their own ObservationTime;
    //◆  statuses excluded by admission, drops, malformed/unresolved notifications and limits are disclosed at end.
    //◆  Endpoint selects scheme/authority/path without user-info/query/fragment; omissions prevent exact matching.
    //◆  A preceding idle window is carried by a later answer, not caused by its command; the final unpersisted tail
    //◆  remains unknown. Console overflow uses one mega.diagnostics.omitted.v1 final snapshot (or explicitly unknown
    //◆  totals with pending callbacks), separate from per-entry UTF8 OmittedBytes. It grants no outcome authority.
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
        //◆ True when the supplied operation cut decided expiry at the closing reading.
        public bool BudgetExpired { get; }
        //◆ the operation's objective conclusion, decided once from its closing reading, elapsed first;
        //◆  null unless Concluded. Satisfied or matched within the cut: Succeeded. A provider failure (except on a
        //◆  selector count, stated below), or the cut
        //◆  lapsing for an action or a verification (before or after its provider work, before issuance included, with
        //◆  zero samples allowed): Failed; a late provider Done is still Failed. The cut lapsing for a standalone wait:
        //◆  WaitExpired, distinct from an observed failed wait.
        //◆ One lapse concludes nothing at all, on ANY of these reading intents, a wait included: the operation whose
        //◆  last read asked a pattern engine about a position and had nothing established there. The page was read and
        //◆  the value observed, but what the row asked of it was never decided under either polarity, so the lapse is
        //◆  no evidence of a mismatch and the answer is CompletionUnknown with BudgetExpired still true. A wait is not
        //◆  exempt because WaitExpired is not neutral by itself -- what an expiry means is the authored line's policy,
        //◆  and under every WaitIntent but Neutral that policy reduces it to a definite failure.
        //◆ A literal read cannot reach this: it asks no engine, so its own lapse is Failed, or WaitExpired for a wait,
        //◆  exactly as stated above.
        //◆ A SELECTOR COUNT read is the one intent that concludes Unobservable, and only on a definite provider
        //◆  failure of its own evaluation: the provider has settled that it could not carry the count out, which is an
        //◆  inability to observe and not an answer about how many targets there are. It is that conclusion whether the
        //◆  cut had lapsed or not, with BudgetExpired stating the budget's own fact as it actually stands, so the same
        //◆  provider answer cannot mean one thing inside the budget and another at its edge. Every other intent keeps
        //◆  the Failed a provider failure has always given it, and no other route concludes Unobservable.
        //◆ A count also concludes nothing when the number it would answer from was never usable: none read at all, or
        //◆  one that first arrived at expiry, which is retained in Details as evidence but establishes neither
        //◆  polarity. A count read within the cut and then merely outlived by its budget keeps WaitExpired.
        //◆ A conclusion reached before the cut stays as reached whatever the caller's later continuation, and a loss
        //◆  also observed never removes it; no consumer redecides it from a later reading.
        public ObjectiveResultKind? Conclusion { get; }
        //◆ this invocation's provider mutation was actually observed delivered (the provider's own answer);
        //◆  distinct from FreshIssued, which is permission, and from Started; false when not observed and for a
        //◆  read-only verification or wait.
        public bool DeliveryObserved { get; }
        //◆ the operation's final provider call returned its own settled answer (Completed or Failed from
        //◆  the provider), independent of Status and Conclusion: a late Done is Failed with true, a lapse with that
        //◆  call unsettled is Failed with false, a settled answer whose closing time is unreadable stays true beside
        //◆  CompletionUnknown; false when no provider call was made.
        public bool CompletionObserved { get; }
        public string ProviderCode { get; }
        public ImmutableArray<CommandDetail> Details { get; }
        public ImmutableArray<DiagnosticEntry> Diagnostics { get; }
        //◆ Observed when the provider's collection stayed attached for the whole operation, Interrupted
        //◆  when it was lost part way (the entries received are kept), NotCollected when it was never attached;
        //◆  independent of Status.
        public DiagnosticsCollection DiagnosticsCollection { get; }
        public ImmutableArray<PollRecord> Polls { get; }
        //◆ the reading taken when this invocation's provider work was admitted, before its first provider
        //◆  call (for a state-changing operation, after FreshIssued); null when this invocation observed no such
        //◆  admission. No provider call is dispatched until that reading succeeds, so null also means this invocation
        //◆  made no call; it is never a certificate that no earlier attempt delivered, and non-null never proves a
        //◆  physical call or mutation.
        public ObservationTime Started { get; }
        //◆ the ClockReading.Observed of the one closing reading whose raw Timestamp decided this answer,
        //◆  TimeProvider.GetElapsedTime(Cut.EntryTimestamp, Timestamp) checked elapsed first with MonotonicCut.End;
        //◆  never a later read. Null when no closing reading was obtained, which is distinct from no returned response.
        public ObservationTime Ended { get; }
        public BrowserRefusal Refusal { get; }
        //◆ the record's answer to the browser's own issuance request (FreshIssued only when the effect
        //◆  could proceed); null when no issuance was asked, for a read-only verification or wait.
        public IssueStatus? IssueAnswer { get; }
        public EffectIssuance Issued { get; }
        //◆ the ReadBoundary sequence of the loss that ended one of this operation's own provider calls
        //◆  before its completion or observation concluded, established only from that call's own provider answer:
        //◆  its control connection was lost or its page closed. That loss is published before this answer, and a loss
        //◆  received before the call is named when the call fails on it. Never a loss merely observed while the
        //◆  operation was outstanding (an auxiliary member exit, another session's loss), and never a MemberExited:
        //◆  when the browser process dies, the call observes its control connection's loss and that loss is named.
        //◆  0 when no loss ended its calls; a generic provider unavailability is 0.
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
        public BrowserInterveneAnswer(BrowserInterveneStatus status, ObservationTime observed) { Status = status; Observed = observed; }
        public BrowserInterveneStatus Status { get; }
        public ObservationTime Observed { get; }
    }
}
