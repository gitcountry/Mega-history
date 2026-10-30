// ◆ Activation, line, observation, end and release requests and answers.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;

namespace Mega.TestExecution.Controls_LiveExecution
{
    // [Constraint] Overrides: with DurationOverridden false the runtime applies REQ-021's 20-minute default and
    //   ignores Duration; true takes Duration only from 20 seconds through 20 minutes inclusive. With
    //   SoftMaximumOverridden false it applies REQ-020's default 4 and ignores SoftMaximum; true takes 0 through 4. An
    //   override outside its range is answered Refused(Invalid) before anything is acquired, never clamped.
    public sealed class RunActivationRequest
    {
        public RunActivationRequest(string invocationId, ExternalReferences externalReferences, bool durationOverridden, TimeSpan duration, bool softMaximumOverridden, int softMaximum, ProcessRef runner, RunnerPredecessor predecessor, MonotonicCut cut)
        { InvocationId = invocationId; ExternalReferences = externalReferences; DurationOverridden = durationOverridden; Duration = duration; SoftMaximumOverridden = softMaximumOverridden; SoftMaximum = softMaximum; Runner = runner; Predecessor = predecessor; Cut = cut; }
        public string InvocationId { get; }
        public ExternalReferences ExternalReferences { get; }
        public bool DurationOverridden { get; }
        public TimeSpan Duration { get; }
        public bool SoftMaximumOverridden { get; }
        public int SoftMaximum { get; }
        public ProcessRef Runner { get; }
        public RunnerPredecessor Predecessor { get; }
        public MonotonicCut Cut { get; }
    }

    public enum PredecessorStanding { None, Unreleased }

    // [Constraint] The runner's next-test gate as the fixture side holds it: Unreleased names the earlier execution of
    //   this runner whose release was never confirmed to the runner.
    public sealed class RunnerPredecessor
    {
        public RunnerPredecessor(PredecessorStanding standing, string invocationId, ExecutionBinding execution, string reportedTerminalIdentity, bool activationAcknowledged, ProcessRef host) { Host = host; Standing = standing; InvocationId = invocationId; Execution = execution; ReportedTerminalIdentity = reportedTerminalIdentity; ActivationAcknowledged = activationAcknowledged; }
        public PredecessorStanding Standing { get; }
        // [Constraint] the exact runtime host the fixture launched for the predecessor; the NeverActivated settlement
        //   observes it.
        public ProcessRef Host { get; }
        // [Constraint] the earlier invocation, always known to the fixture; Execution is null when no runtime answer
        //   ever named its binding (the channel failed first). The runtime then derives it with BindInvocation, so an
        //   unknown activation is still checked, never assumed absent.
        public string InvocationId { get; }
        public ExecutionBinding Execution { get; }
        // [Constraint] The terminal End reported to the runner, if it did; empty when the runtime vanished first.
        public string ReportedTerminalIdentity { get; }
        // [Constraint] a past acknowledgement of this exact predecessor's activation, latched by the fixture's gate:
        //   true only when the fixture received this predecessor's own successful Activated answer (including a
        //   successful retry). False means unknown, never that it did not activate. Passed unchanged into the
        //   predecessor's settlement read.
        public bool ActivationAcknowledged { get; }
    }

    // [Constraint] Activated and Existing both mean startup is complete (activation durable, deadline armed, capture
    //   started): Existing answers a retry of a startup this host already completed or has just completed. Uncertain,
    //   Unavailable and Expired leave startup incomplete and say nothing about durability; the same request retried
    //   resumes it. Evidence faults never cause any of these: capture degradation still completes startup. Refused and
    //   Failed end the asking request's use of this private host: its fixture asks it no further Activate. Only a
    //   Refused or Failed that ends the host's own startup (an abandonment, a fenced grant, the deadline) closes the
    //   host: it then serves no further invocation. A request-level refusal (Refused(Conflict) to another invocation
    //   or to a retry whose inputs differ, Refused(Invalid) of a malformed request) refuses that request alone and
    //   leaves the legitimate owner's startup running as it was. Failed with a binding means the execution may be
    //   durable: the fixture follows its bounded startup-failure delivery exit (End, then AwaitRelease) and
    //   otherwise keeps it as the unreleased predecessor. A step that returned after the deadline course began answers
    //   Failed, never Activated. The same status can come before or after acquisition; only Binding tells them apart.
    public enum RunActivationStatus { Activated, Existing, PredecessorUnsettled, Refused, Failed, Uncertain, Unavailable, Expired, Cancelled }

    public sealed class RunActivationAnswer
    {
        public RunActivationAnswer(RunActivationStatus status, ExecutionBinding binding, FrozenPolicyKind? policy, RefusalExplanation refusal) { Status = status; Binding = binding; Policy = policy; Refusal = refusal; }
        public RunActivationStatus Status { get; }
        // [Constraint] non-null only as this invocation's execution whose acquisition may already have begun on this
        //   host, by this attempt or a concurrent attempt of the same startup, whatever the status. Null is no such
        //   fact and never proves the invocation did not activate. Answers before any acquisition of this invocation
        //   began carry null: PredecessorUnsettled, the predecessor read's Expired or Cancelled, an invalid or refused
        //   precondition. Once it began, a same-invocation retry names it on every answer, the predecessor read's
        //   included. A conflicting invocation never receives another invocation's binding. Activated and
        //   Existing always carry the completed startup's exact binding.
        public ExecutionBinding Binding { get; }
        // [Constraint] null before an actual frozen resolution is held by this invocation's own startup (an answer
        //   given before ResolvePolicy's own answer was frozen into the held inputs, refusals and expiries included,
        //   and every answer to a conflicting invocation); otherwise that held resolution's exact Kind, a genuinely
        //   returned Unavailable included. Activated and Existing always carry it.
        public FrozenPolicyKind? Policy { get; }
        public RefusalExplanation Refusal { get; }
    }

    // [Constraint] The typed line Connects_FitSharpToRuntime's FitSharpVocabulary produced from one outward row; this
    //   box reads no outward spelling. Command and OriginalFields are the authored command and fields exactly as
    //   written, kept verbatim for the record (REQ-022) and never interpreted here. Intent and WaitIntent are
    //   Connects_FitSharpToRuntime's typed translation: WaitCondition carries Neutral or Verification, every other
    //   intent NotAWait. OperationTimeout is a SetOperationTimeout line's requested setting, normalized by
    //   Connects_FitSharpToRuntime from its milliseconds field (whole milliseconds, not negative), and null for every
    //   other intent; it is that line's one consumed value, so that line carries an empty ProtectedValue and no
    //   ExpectedValues, and its protected meaning digests the setting itself. For every other line ProtectedValue and
    //   ExpectedValues are the values the operation consumes, in that order. A line that breaks any of these is
    //   refused before admission and never resolved from Command; a well-formed setting outside the product range is
    //   not malformed (Executes_AuthoredLines admits and fails it).
    public sealed class AuthoredLine
    {
        public AuthoredLine(string authoredId, int row, string command, CommandIntent intent, WaitIntent waitIntent, TimeSpan? operationTimeout, string target, string protectedValue, ImmutableArray<string> expectedValues, string group, string page, ImmutableArray<string> originalFields, string collectionRowKey, BrowserReadSelection readSelection)
        { AuthoredId = authoredId; Row = row; Command = command; Intent = intent; WaitIntent = waitIntent; OperationTimeout = operationTimeout; Target = target; ProtectedValue = protectedValue; ExpectedValues = expectedValues; Group = group; Page = page; OriginalFields = originalFields; CollectionRowKey = collectionRowKey; ReadSelection = readSelection; }
        public string AuthoredId { get; }
        public int Row { get; }
        public string Command { get; }
        public CommandIntent Intent { get; }
        public WaitIntent WaitIntent { get; }
        public TimeSpan? OperationTimeout { get; }
        public string Target { get; }
        public string ProtectedValue { get; }
        public ImmutableArray<string> ExpectedValues { get; }
        public string Group { get; }
        public string Page { get; }
        public ImmutableArray<string> OriginalFields { get; }
        public string CollectionRowKey { get; }
        // [Constraint] Connects_FitSharpToRuntime's typed observation selection; missing is malformed, not a request to
        //   infer a selector.
        public BrowserReadSelection ReadSelection { get; }
    }

    public sealed class ExecuteRequest
    {
        // [Constraint] No bound here: ExecutionLifecycle takes the arrival timestamp when the line arrives, and
        //   Executes_AuthoredLines stamps the line's one cut from it and its own budget snapshot (REQ-021); the
        //   execution deadline bounds it independently.
        public ExecuteRequest(ExecutionBinding binding, string requestId, AuthoredLine line) { Binding = binding; RequestId = requestId; Line = line; }
        public ExecutionBinding Binding { get; }
        public string RequestId { get; }
        public AuthoredLine Line { get; }
    }

    // [Constraint] Unestablished: no truthful final answer was established for the line or its settlement (its
    //   operation ended with no answer to freeze, or its result, uncertainty, admission or retry read-back could not
    //   be settled into one); it asserts neither success nor an observed failure, and it elects nothing. With
    //   Continuation Stop the runner follows its End and AwaitRelease exit and starts no further line or next test on
    //   it alone.
    public enum LineStatus { Passed, FailedContinue, FailedStop, Neutral, Terminal, Refused, Expired, Cancelled, Unestablished }

    public sealed class LineAnswer
    {
        public LineAnswer(LineStatus status, string message, ContinuationKind continuation, TerminalSnapshot terminal, TerminalPersistence persistence) { Status = status; Message = message; Continuation = continuation; Terminal = terminal; Persistence = persistence; }
        public LineStatus Status { get; }
        public string Message { get; }
        public ContinuationKind Continuation { get; }
        // [Constraint] present only when Persistence is Durable; a deadline answer may come before the terminal is
        //   saved.
        public TerminalSnapshot Terminal { get; }
        public TerminalPersistence Persistence { get; }
    }

    public sealed class BoundaryObservationRequest
    {
        public BoundaryObservationRequest(string invocationId, ExecutionBinding binding, BoundaryKind boundary, BoundaryObservationKind observation, ProcessRef participant, ObservationTime observed)
        { InvocationId = invocationId; Binding = binding; Boundary = boundary; Observation = observation; Participant = participant; Observed = observed; }
        // [Constraint] the invocation the server relayed an Activate frame for, known before any reply named a binding;
        //   Binding is null until a reply named it. The controller matches either against its one held startup and
        //   ignores an observation for anything else; with no startup held, a runner loss only means nothing more will
        //   arrive.
        public string InvocationId { get; }
        public ExecutionBinding Binding { get; }
        public BoundaryKind Boundary { get; }
        public BoundaryObservationKind Observation { get; }
        public ProcessRef Participant { get; }
        public ObservationTime Observed { get; }
    }

    public enum ObservationAnswer { Recorded, Owed, Ignored }

    public sealed class EndRequest
    {
        public EndRequest(ExecutionBinding binding, string requestId, MonotonicCut cut) { Binding = binding; RequestId = requestId; Cut = cut; }
        public ExecutionBinding Binding { get; }
        public string RequestId { get; }
        public MonotonicCut Cut { get; }
    }

    public enum EndStatus { TerminalReported, Owed, Refused, Expired, Cancelled }

    public sealed class EndAnswer
    {
        // [Constraint] ReleaseOwed is always true here: the next test waits for AwaitRelease. Blockers names what keeps
        //   an Owed End from its terminal, in the existing release vocabulary; empty otherwise.
        public EndAnswer(EndStatus status, TerminalSnapshot terminal, bool releaseOwed, ImmutableArray<ReleaseBlocker> blockers, LifecycleFaultObservation lastFault) { Status = status; Terminal = terminal; ReleaseOwed = releaseOwed; Blockers = blockers; LastFault = lastFault; }
        public EndStatus Status { get; }
        public TerminalSnapshot Terminal { get; }
        public bool ReleaseOwed { get; }
        public ImmutableArray<ReleaseBlocker> Blockers { get; }
        public LifecycleFaultObservation LastFault { get; }
    }

    public sealed class AwaitReleaseRequest
    {
        public AwaitReleaseRequest(ExecutionBinding binding, string terminalIdentity, MonotonicCut cut) { Binding = binding; TerminalIdentity = terminalIdentity; Cut = cut; }
        public ExecutionBinding Binding { get; }
        public string TerminalIdentity { get; }
        public MonotonicCut Cut { get; }
    }

    public enum ReleaseStatus { Released, Owed, Refused, Expired, Cancelled }
    // [Constraint] TerminalOwed: the terminal is not yet durable (a classification input or its commit is owed).
    //   LineFactsOwed: a line's known facts are frozen but not yet durable. LineFactRefused: the record refused a
    //   frozen line fact for good (a defect): it is kept, never dropped and never turned into a terminal; authority
    //   and release stay held until the operator acts.
    public enum ReleaseBlocker { CaptureOwed, BrowserOwed, CleanupNotObserved, WritersOwed, HandoffOwed, AuthorityOwed, TerminalOwed, LineFactsOwed, LineFactRefused, LifecycleFault }

    public sealed class ReleaseAnswer
    {
        public ReleaseAnswer(ReleaseStatus status, ImmutableArray<ReleaseBlocker> blockers, LifecycleFaultObservation lastFault) { Status = status; Blockers = blockers; LastFault = lastFault; }
        public ReleaseStatus Status { get; }
        public ImmutableArray<ReleaseBlocker> Blockers { get; }
        public LifecycleFaultObservation LastFault { get; }
    }

    public sealed class ScriptStopRequest
    {
        public ScriptStopRequest(ExecutionBinding binding, string requestId, TimeoutNotice notice) { Binding = binding; RequestId = requestId; Notice = notice; }
        public ExecutionBinding Binding { get; }
        public string RequestId { get; }
        public TimeoutNotice Notice { get; }
    }

    public enum TerminalPersistence { NotApplicable, Unconfirmed, Durable }
    // [Constraint] Requested: a bounded intervention was requested and no successful stop was established, also when
    //   no operation was outstanding to stop; it is a coarse summary, so a consumer needing the intervention's own
    //   answer reads that answer's contract, never reconstructs it from Requested. Observed, Failed and Unknown state
    //   the intervention's observed outcome.
    public enum StopStanding { Requested, Observed, Failed, Unknown }

    // [Constraint] what the deadline path can say without storage: the lapse, the intervention so far, and whether the
    //   Failed terminal is already durable. Missing durability is stated, never read as success.
    public sealed class TimeoutNotice
    {
        public TimeoutNotice(ObservationTime lapsed, StopStanding stop, TerminalPersistence persistence, TerminalSnapshot terminal) { Lapsed = lapsed; Stop = stop; Persistence = persistence; Terminal = terminal; }
        public ObservationTime Lapsed { get; }
        public StopStanding Stop { get; }
        public TerminalPersistence Persistence { get; }
        public TerminalSnapshot Terminal { get; }
    }

    public enum ScriptStopAnswer { Enqueued, NoOutstanding, ChannelGone }
    public sealed class RunRetireRequest
    {
        public RunRetireRequest(MonotonicCut cut) { Cut = cut; }
        public MonotonicCut Cut { get; }
    }

    // [Constraint] Retired: this host's live control owns nothing more (Released, or nothing was ever acquired) and its
    //   Workers are retired and joined, so the entry may let the process exit. It is not a release of the runner gate
    //   and asserts nothing about the execution's settlement. Owed: something is still owned (a held startup, an ending
    //   or abandonment, a Release owed, a Worker still unwinding); the entry asks again.
    public enum RunRetireStatus { Retired, Owed, Cancelled }

    public sealed class RunRetireAnswer
    {
        public RunRetireAnswer(RunRetireStatus status) { Status = status; }
        public RunRetireStatus Status { get; }
    }
}
