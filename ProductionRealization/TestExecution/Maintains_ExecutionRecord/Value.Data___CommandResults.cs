// ◆ Objective results, comparison cells, command facts and receipts.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecution.Maintains_ExecutionRecord
{
    // [Constraint] Unobservable: an outcome-determining verification's required observation was lost with its boundary
    //   (established loss); neither an observed mismatch nor unconfirmed delivery of an issued state-changing effect.
    //   With no established supported failure it makes a normal completion Interrupted; established failures keep
    //   Failed precedence; a Neutral standalone wait, a runner disappearance or an unaffected auxiliary exit gains no
    //   outcome authority. Not every Unavailable answer is boundary loss.
    public enum ObjectiveResultKind { Succeeded, Failed, WaitExpired, Unobservable }
    public enum CommandStage { Admitted, Issued, Completed, Uncertain }
    public enum ContinuationKind { Continue, Stop }
    public enum UncertaintyKind { None, DeliveryUnconfirmed, CompletionUnobserved, ProviderLost }

    public sealed class ComparisonCell
    {
        public ComparisonCell(int row, string column, string protectedExpected, Disposition observation, string protectedObserved, string matcher, bool matched)
        { Row = row; Column = column; ProtectedExpected = protectedExpected; Observation = observation; ProtectedObserved = protectedObserved; Matcher = matcher; Matched = matched; }
        public int Row { get; }
        public string Column { get; }
        public string ProtectedExpected { get; }
        public Disposition Observation { get; }
        public string ProtectedObserved { get; }
        public string Matcher { get; }
        public bool Matched { get; }
    }

    public sealed class CommandDetail
    {
        public CommandDetail(string identity, string parentIdentity, string stage, Disposition observation, ObservationTime observed, ImmutableArray<ComparisonCell> cells)
        { Identity = identity; ParentIdentity = parentIdentity; Stage = stage; Observation = observation; Observed = observed; Cells = cells; }
        public string Identity { get; }
        public string ParentIdentity { get; }
        public string Stage { get; }
        public Disposition Observation { get; }
        public ObservationTime Observed { get; }
        public ImmutableArray<ComparisonCell> Cells { get; }
    }

    // [Constraint] one bounded diagnostic the browser already produced for this operation (console, script or provider
    //   message), kept as a neutral record fact: its kind, its message as the browser bounded it, the bytes it omitted,
    //   and its own source and receipt time. The record keeps it once, in this command's result; no evidence item
    //   duplicates it.
    public sealed class ResultDiagnostic
    {
        public ResultDiagnostic(string kind, string message, int omittedBytes, ObservationTime observed) { Kind = kind; Message = message; OmittedBytes = omittedBytes; Observed = observed; }
        public string Kind { get; }
        public string Message { get; }
        public int OmittedBytes { get; }
        public ObservationTime Observed { get; }
    }

    // [Constraint] one poll of a wait as observed: its index, whether the awaited condition held (false is an observed
    //   unsatisfied condition, never a missing observation) and its own observation time.
    // [Constraint] whether the browser's diagnostic collection covered this line's operation, independent of the
    //   action's outcome (an Unknown action can still have fully collected diagnostics). Observed: collection was
    //   attached for the whole operation, so an empty list is an observed empty. Interrupted: collection covered only
    //   part of the operation (attached late, or lost before it ended); the entries and omissions received are kept,
    //   and nothing outside the covered part is claimed. NotCollected: collection was never attached (NotStarted,
    //   refused, an attach failure, or a session line, whose protocol collects none); an empty list proves nothing.
    //   NotApplicable: no browser operation ran (a local setting).
    public enum DiagnosticsCollection { NotApplicable, Observed, Interrupted, NotCollected }

    public sealed class ResultPoll
    {
        public ResultPoll(int index, bool satisfied, ObservationTime observed) { Index = index; Satisfied = satisfied; Observed = observed; }
        public int Index { get; }
        public bool Satisfied { get; }
        public ObservationTime Observed { get; }
    }

    public sealed class ObjectiveResult
    {
        public ObjectiveResult(ObjectiveResultKind kind, bool effectObserved, bool completionObserved, string providerCode, ImmutableArray<CommandDetail> details, ImmutableArray<ResultDiagnostic> diagnostics, DiagnosticsCollection diagnosticsCollection, ImmutableArray<ResultPoll> polls, ObservedSession session, ObservationTime effectStarted, TimeSpan elapsed, ObservationTime observed)
        { Kind = kind; EffectObserved = effectObserved; CompletionObserved = completionObserved; ProviderCode = providerCode; Details = details; Diagnostics = diagnostics; DiagnosticsCollection = diagnosticsCollection; Polls = polls; Session = session; EffectStarted = effectStarted; Elapsed = elapsed; Observed = observed; }
        // [Constraint] the session the browser's answer identified for an establish- or end-session line (its id and
        //   occurrence), whatever the answer's status: a known association, durable even if no later line runs, never a
        //   claim of success (that is Kind, and only an Established answer makes it the current session). Null when the
        //   answer named no session or for any other line; no identity is invented.
        public ObservedSession Session { get; }
        // [Constraint] when the line's effect actually began (SessionAnswer.Started for an establish line: the REQ-022
        //   login-start fact, failed or slow attempts included; EffectFacts.Started for other effects); independent of
        //   the admission's Started and of Observed; null when no effect started. Company login mapping stays
        //   unavailable until commissioned.
        public ObservationTime EffectStarted { get; }
        public ObjectiveResultKind Kind { get; }
        public bool EffectObserved { get; }
        public bool CompletionObserved { get; }
        public string ProviderCode { get; }
        // [Constraint] the operation's detail tree as the browser reported it.
        public ImmutableArray<CommandDetail> Details { get; }
        // [Constraint] the wait's polls in order; empty for an operation without polling. They are facts, never outcome
        //   inputs.
        public ImmutableArray<ResultPoll> Polls { get; }
        // [Constraint] the bounded diagnostics and their omissions, in observation order; empty when the browser
        //   produced none. They are facts about the operation, never an input to outcome election.
        public ImmutableArray<ResultDiagnostic> Diagnostics { get; }
        public DiagnosticsCollection DiagnosticsCollection { get; }
        public TimeSpan Elapsed { get; }
        public ObservationTime Observed { get; }
    }

    public sealed class CommandFact
    {
        public CommandFact(CommandAdmission admission, CommandStage stage, EffectIssuance issuance, ObjectiveResult result, UncertaintyKind uncertainty, ContinuationKind continuation, int softFailureCount, long revision)
        { Admission = admission; Stage = stage; Issuance = issuance; Result = result; Uncertainty = uncertainty; Continuation = continuation; SoftFailureCount = softFailureCount; Revision = revision; }
        public CommandAdmission Admission { get; }
        public CommandStage Stage { get; }
        // [Constraint] null when no effect was issued (a local setting, a read-only verification or wait, or a command
        //   not yet issued).
        public EffectIssuance Issuance { get; }
        public ObjectiveResult Result { get; }
        public UncertaintyKind Uncertainty { get; }
        public ContinuationKind Continuation { get; }
        public int SoftFailureCount { get; }
        public long Revision { get; }
    }

    public sealed class ResultRequest
    {
        // [Constraint] AttemptId names the issued attempt the result belongs to; null for a command completed without
        //   issuance.
        public ResultRequest(WriterGrant grant, CommandReference command, string attemptId, ObjectiveResult result, MonotonicCut cut) { Grant = grant; Command = command; AttemptId = attemptId; Result = result; Cut = cut; }
        public WriterGrant Grant { get; }
        public CommandReference Command { get; }
        public string AttemptId { get; }
        public ObjectiveResult Result { get; }
        public MonotonicCut Cut { get; }
    }

    public sealed class CommandReceipt
    {
        public CommandReceipt(CommandFact fact, ContinuationKind continuation, bool terminalElected, TerminalSnapshot terminal, long revision) { Fact = fact; Continuation = continuation; TerminalElected = terminalElected; Terminal = terminal; Revision = revision; }
        public CommandFact Fact { get; }
        public ContinuationKind Continuation { get; }
        public bool TerminalElected { get; }
        public TerminalSnapshot Terminal { get; }
        public long Revision { get; }
    }

    public enum ResultStatus { Accepted, Existing, Refused, Uncertain, StaleAuthority, Unavailable, Expired, Cancelled }

    public sealed class ResultAnswer
    {
        public ResultAnswer(ResultStatus status, CommandReceipt receipt, RefusalExplanation refusal) { Status = status; Receipt = receipt; Refusal = refusal; }
        public ResultStatus Status { get; }
        public CommandReceipt Receipt { get; }
        public RefusalExplanation Refusal { get; }
    }

    public sealed class UncertaintyRequest
    {
        public UncertaintyRequest(WriterGrant grant, CommandReference command, string attemptId, UncertaintyKind kind, MonotonicCut cut) { Grant = grant; Command = command; AttemptId = attemptId; Kind = kind; Cut = cut; }
        public WriterGrant Grant { get; }
        public CommandReference Command { get; }
        public string AttemptId { get; }
        public UncertaintyKind Kind { get; }
        public MonotonicCut Cut { get; }
    }

    public sealed class UncertaintyAnswer
    {
        public UncertaintyAnswer(ResultStatus status, CommandFact fact, RefusalExplanation refusal) { Status = status; Fact = fact; Refusal = refusal; }
        public ResultStatus Status { get; }
        public CommandFact Fact { get; }
        public RefusalExplanation Refusal { get; }
    }
}
