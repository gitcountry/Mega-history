// ◆ One supported operation's request and its objective facts.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;

namespace Mega.BrowserAutomation.Operates_BrowserSessions
{
    // [Constraint] which admitted command and attempt the browser asks the record to issue, under which live grant. It
    //   is a request for issuance, never an authorization: only the record's FreshIssued answer to the browser itself
    //   permits the effect.
    public sealed class EffectAttempt
    {
        public EffectAttempt(WriterGrant grant, CommandReference command, string attemptId, EffectReason reason, string justification) { Grant = grant; Command = command; AttemptId = attemptId; Reason = reason; Justification = justification; }
        public WriterGrant Grant { get; }
        public CommandReference Command { get; }
        public string AttemptId { get; }
        public EffectReason Reason { get; }
        public string Justification { get; }
    }

    public sealed class PerformRequest
    {
        public PerformRequest(SessionRef session, CommandIntent intent, string authoredTarget, string value, ImmutableArray<string> expectedValues, EffectAttempt attempt, TimeSpan budget, TimeSpan pollInterval, MonotonicCut cut)
        { Session = session; Intent = intent; AuthoredTarget = authoredTarget; Value = value; ExpectedValues = expectedValues; Attempt = attempt; Budget = budget; PollInterval = pollInterval; Cut = cut; }
        public SessionRef Session { get; }
        public CommandIntent Intent { get; }
        public string AuthoredTarget { get; }
        public string Value { get; }
        public ImmutableArray<string> ExpectedValues { get; }
        // [Constraint] Required for a state-changing operation; null for a read-only verification or wait.
        public EffectAttempt Attempt { get; }
        public TimeSpan Budget { get; }
        public TimeSpan PollInterval { get; }
        public MonotonicCut Cut { get; }
    }

    public enum EffectStatus { Completed, Failed, CompletionUnknown, NotStarted, Refused, Expired, Cancelled }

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
        public EffectFacts(EffectStatus status, bool effectIssued, bool completionObserved, string providerCode, ImmutableArray<CommandDetail> details, ImmutableArray<DiagnosticEntry> diagnostics, DiagnosticsCollection diagnosticsCollection, ImmutableArray<PollRecord> polls, ObservationTime started, ObservationTime ended, BrowserRefusal refusal, IssueStatus? issuance, EffectIssuance issued, long endedByLoss)
        { Status = status; EffectIssued = effectIssued; CompletionObserved = completionObserved; ProviderCode = providerCode; Details = details; Diagnostics = diagnostics; DiagnosticsCollection = diagnosticsCollection; Polls = polls; Started = started; Ended = ended; Refusal = refusal; Issuance = issuance; Issued = issued; EndedByLoss = endedByLoss; }
        public EffectStatus Status { get; }
        public bool EffectIssued { get; }
        public bool CompletionObserved { get; }
        public string ProviderCode { get; }
        public ImmutableArray<CommandDetail> Details { get; }
        public ImmutableArray<DiagnosticEntry> Diagnostics { get; }
        // [Constraint] Observed when the provider's collection stayed attached for the whole operation, Interrupted
        //   when it was lost part way (the entries received are kept), NotCollected when it was never attached;
        //   independent of Status.
        public DiagnosticsCollection DiagnosticsCollection { get; }
        public ImmutableArray<PollRecord> Polls { get; }
        // [Constraint] when provider work actually began, before its first call; for a state-changing operation this is
        //   after FreshIssued; null when no provider work started.
        public ObservationTime Started { get; }
        public ObservationTime Ended { get; }
        public BrowserRefusal Refusal { get; }
        // [Constraint] the record's answer to the browser's own issuance request (FreshIssued only when the effect
        //   could proceed); null when no issuance was asked, for a read-only verification or wait.
        public IssueStatus? Issuance { get; }
        public EffectIssuance Issued { get; }
        // [Constraint] the ReadBoundary sequence of the loss that ended one of this operation's own provider calls
        //   before its completion or observation concluded, established only from that call's own provider answer:
        //   its control connection was lost or its page closed. That loss is published before this answer, and a loss
        //   received before the call is named when the call fails on it. Never a loss merely observed while the
        //   operation was outstanding (an auxiliary member exit, another session's loss), and never a MemberExited:
        //   when the browser process dies, the call observes its control connection's loss and that loss is named.
        //   0 when no loss ended its calls; a generic provider unavailability is 0.
        public long EndedByLoss { get; }
    }

    public sealed class BrowserInterveneRequest
    {
        public BrowserInterveneRequest(ExecutionBinding binding, MonotonicCut cut) { Binding = binding; Cut = cut; }
        public ExecutionBinding Binding { get; }
        public MonotonicCut Cut { get; }
    }

    public enum BrowserInterveneStatus { Observed, Failed, Unknown, NothingOutstanding }

    public sealed class BrowserInterveneAnswer
    {
        public BrowserInterveneAnswer(BrowserInterveneStatus status, ObservationTime observed) { Status = status; Observed = observed; }
        public BrowserInterveneStatus Status { get; }
        public ObservationTime Observed { get; }
    }
}
