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

    // [Constraint] one bounded diagnostic returned by the browser (console, script or provider message), including
    //   explicitly marked provider windows carried from preceding idle time; carrying never establishes command
    //   causality. Kept as a neutral record fact: its kind, its message as the browser bounded it, the bytes it omitted,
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
    //   refused, or an attach failure); an empty list proves nothing.
    //   NotApplicable: no browser operation ran (a local setting).
    public enum DiagnosticsCollection { NotApplicable, Observed, Interrupted, NotCollected }

    public sealed class ResultPoll
    {
        public ResultPoll(int index, bool satisfied, ObservationTime observed) { Index = index; Satisfied = satisfied; Observed = observed; }
        public int Index { get; }
        public bool Satisfied { get; }
        public ObservationTime Observed { get; }
    }

    // [Constraint] what one operation's returned response carried, mapped once at the line boundary: facts about the
    //   operation, never an input to outcome election, classification or continuation. A Completed command keeps them
    //   only in its Result; an Uncertain one in CommandFact.Observations. Null text and empty text, a missing (default)
    //   array and an empty one, and every observation's domain, coordinates and precision stay distinct.
    public sealed class CommandObservations
    {
        public CommandObservations(string providerCode, ImmutableArray<CommandDetail> details, ImmutableArray<ResultDiagnostic> diagnostics, DiagnosticsCollection diagnosticsCollection, ImmutableArray<ResultPoll> polls, ObservedSession session, ObservationTime effectStarted, bool effectObserved, bool completionObserved, TimeSpan? elapsed, ObservationTime observed)
        { ProviderCode = providerCode; Details = details; Diagnostics = diagnostics; DiagnosticsCollection = diagnosticsCollection; Polls = polls; Session = session; EffectStarted = effectStarted; EffectObserved = effectObserved; CompletionObserved = completionObserved; Elapsed = elapsed; Observed = observed; }
        public string ProviderCode { get; }
        // [Constraint] the operation's detail tree as the browser reported it.
        public ImmutableArray<CommandDetail> Details { get; }
        // [Constraint] the bounded diagnostics and omissions in producer admission order; explicit provider-window
        //   markers delimit idle carry separately from this line's operation. Empty when the response carried none;
        //   only the actual collection fact can establish observed empty for the operation.
        public ImmutableArray<ResultDiagnostic> Diagnostics { get; }
        public DiagnosticsCollection DiagnosticsCollection { get; }
        // [Constraint] the wait's polls in order, as actually taken (none when its cut lapsed before the first);
        //   empty for an operation without polling.
        public ImmutableArray<ResultPoll> Polls { get; }
        // [Constraint] the session the browser's answer identified for an establish- or end-session line (its id and
        //   occurrence), whatever the answer's status: a known association, durable even if no later line runs, never a
        //   claim of success (that is the result's Kind, and only an Established answer makes it the current session).
        //   Null when the answer named no session or for any other line; no identity is invented.
        public ObservedSession Session { get; }
        // [Constraint] the observed admission of the line's provider work (SessionAnswer.Started for an establish line:
        //   the REQ-022 login-start fact, failed or slow attempts included; EffectFacts.Started or
        //   SessionEndAnswer.Started otherwise): not proof that a physical call or mutation happened. Independent of
        //   the admission's Started and of Observed; null when no start was observed, which is no certificate that no
        //   effect occurred. Company login mapping stays unavailable until commissioned.
        public ObservationTime EffectStarted { get; }
        // [Constraint] the operation's delivery was actually observed (EffectFacts.DeliveryObserved), distinct from the
        //   record's Issuance, which is fresh permission and never delivery.
        public bool EffectObserved { get; }
        // [Constraint] the operation's final provider call returned its own settled answer; independent of the result's
        //   Kind: a late Done is Failed with true, a lapse with that call unsettled is Failed with false.
        public bool CompletionObserved { get; }
        // [Constraint] reporting only: the line's duration from its arrival observation (the admission's Started) to
        //   Observed, present only when both retained coordinates exist and ObservedDuration.Between of them is
        //   Observed (its uncertainty is their Precision), null otherwise: a missing closing observation or an
        //   unestablished domain is no duration, never a zero. A known zero and any known signed value stay as
        //   measured. It never decided expiry.
        public TimeSpan? Elapsed { get; }
        // [Constraint] the operation's closing observation: the persisted coordinates of the one reading whose raw
        //   timestamp decided its conclusion elapsed-first (EffectFacts.Ended, SessionAnswer.Observed,
        //   SessionEndAnswer.Observed), never a later read; null when no closing reading was obtained, which is not
        //   an absent response.
        public ObservationTime Observed { get; }
    }

    public sealed class ObjectiveResult
    {
        public ObjectiveResult(ObjectiveResultKind kind, CommandObservations observations) { Kind = kind; Observations = observations; }
        public ObjectiveResultKind Kind { get; }
        // [Constraint] the observations the concluded operation returned; a recorded result always carries them.
        public CommandObservations Observations { get; }
    }

    public sealed class CommandFact
    {
        public CommandFact(CommandAdmission admission, CommandStage stage, EffectIssuance issuance, ObjectiveResult result, UncertaintyKind uncertainty, CommandObservations observations, ContinuationKind continuation, int softFailureCount, long revision)
        { Admission = admission; Stage = stage; Issuance = issuance; Result = result; Uncertainty = uncertainty; Observations = observations; Continuation = continuation; SoftFailureCount = softFailureCount; Revision = revision; }
        public CommandAdmission Admission { get; }
        public CommandStage Stage { get; }
        // [Constraint] null when no effect was issued (a local setting, a read-only verification or wait, a command
        //   not yet issued, or an Admitted state-changing command completed Failed before issuance).
        public EffectIssuance Issuance { get; }
        // [Constraint] the objective result with its observations: present only when Stage is Completed; null at
        //   Admitted, Issued and Uncertain (an Uncertain command keeps its own Observations instead).
        public ObjectiveResult Result { get; }
        public UncertaintyKind Uncertainty { get; }
        // [Constraint] an Uncertain command's retained observations (UncertaintyRequest.Observations): null when its
        //   operation returned none, an absence read from an older format included, never an empty-filled value. Null
        //   in every other stage: a Completed command's observations are its Result's only.
        public CommandObservations Observations { get; }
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
        public UncertaintyRequest(WriterGrant grant, CommandReference command, string attemptId, UncertaintyKind kind, CommandObservations observations, MonotonicCut cut) { Grant = grant; Command = command; AttemptId = attemptId; Kind = kind; Observations = observations; Cut = cut; }
        public WriterGrant Grant { get; }
        public CommandReference Command { get; }
        public string AttemptId { get; }
        public UncertaintyKind Kind { get; }
        // [Constraint] what the operation's unknown or withdrawn response returned, unchanged; null when it returned
        //   none.
        public CommandObservations Observations { get; }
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
