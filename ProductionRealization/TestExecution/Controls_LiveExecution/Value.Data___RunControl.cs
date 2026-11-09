//◆ Carry runner activation, authored line, boundary, ending and release facts.
using System;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;

namespace Mega.TestExecution.Controls_LiveExecution
{
    public sealed class RunActivationRequest
    {
        public RunActivationRequest(string invocationId,
            ExternalReferences externalReferences,
            bool durationOverridden,
            TimeSpan duration,
            bool softMaximumOverridden,
            int softMaximum,
            ProcessRef runner,
            RunnerPredecessor predecessor,
            MonotonicCut cut)
        { InvocationId = invocationId;
            ExternalReferences = externalReferences;
            DurationOverridden = durationOverridden;
            Duration = duration;
            SoftMaximumOverridden = softMaximumOverridden;
            SoftMaximum = softMaximum;
            Runner = runner;
            Predecessor = predecessor;
            Cut = cut;
            }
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

    public enum RefusalExplanation { None,
            Invalid,
            Foreign,
            Conflict,
            Closed,
            IncompatibleFormat,
            Corrupt,
            DigestMismatch,
            UnsupportedLoss,
            RecordingClosed,
            OperationMismatch,
            OriginalOwnerEnded,
            CommandLimitReached }

    public enum PredecessorStanding { None, Unreleased }
    public sealed class RunnerPredecessor
    {
        public RunnerPredecessor(PredecessorStanding standing,
            string invocationId,
            ExecutionBinding execution,
            string reportedTerminalIdentity,
            bool activationAcknowledged,
            ProcessRef host) { Host = host;
            Standing = standing;
            InvocationId = invocationId;
            Execution = execution;
            ReportedTerminalIdentity = reportedTerminalIdentity;
            ActivationAcknowledged = activationAcknowledged;
            }
        public PredecessorStanding Standing { get; }
        public ProcessRef Host { get; }
        public string InvocationId { get; }
        public ExecutionBinding Execution { get; }
        public string ReportedTerminalIdentity { get; }
        public bool ActivationAcknowledged { get; }
    }
    //◆ PredecessorWriterBusy is PredecessorUnsettled's one retryable shape: the predecessor's exact origin
    //◆  Commands file is held by some writer NOW, after that host was positively observed gone. It carries no
    //◆  binding, no policy and no refusal, it is answered before any acquisition or effect of this activation,
    //◆  and it is no release and no promise of one — only an actually settled predecessor ever admits one.
    public enum RunActivationStatus { Activated,
            Existing,
            PredecessorUnsettled,
            Refused,
            Failed,
            Uncertain,
            Unavailable,
            Expired,
            Cancelled,
            PredecessorWriterBusy }

    public sealed class RunActivationAnswer
    {
        public RunActivationAnswer(RunActivationStatus status,
            ExecutionBinding binding,
            FrozenPolicyKind? policy,
            RefusalExplanation refusal) { Status = status;
            Binding = binding;
            Policy = policy;
            Refusal = refusal;
            }
        public RunActivationStatus Status { get; }
        public ExecutionBinding Binding { get; }
        public FrozenPolicyKind? Policy { get; }
        public RefusalExplanation Refusal { get; }
    }
    public sealed class AuthoredLine
    {
        public AuthoredLine(string authoredId,
            int row,
            string command,
            CommandIntent intent,
            WaitIntent waitIntent,
            TimeSpan? operationTimeout,
            string target,
            string protectedValue,
            ImmutableArray<string> expectedValues,
            string group,
            string page,
            ImmutableArray<string> originalFields,
            string collectionRowKey,
            BrowserReadSelection readSelection,
            bool singleObservationRequested = false,
            MatchRule match = MatchRule.OrdinalEquals,
            bool negated = false,
            ImmutableArray<bool> expectedPatternFlags = default(ImmutableArray<bool>))
        { AuthoredId = authoredId;
            Row = row;
            Command = command;
            Intent = intent;
            WaitIntent = waitIntent;
            OperationTimeout = operationTimeout;
            Target = target;
            ProtectedValue = protectedValue;
            ExpectedValues = expectedValues;
            Group = group;
            Page = page;
            OriginalFields = originalFields;
            CollectionRowKey = collectionRowKey;
            ReadSelection = readSelection;
            SingleObservationRequested = singleObservationRequested;
            Match = match;
            Negated = negated;
            ExpectedPatternFlags = expectedPatternFlags;
            }
        public string AuthoredId { get; }
        public int Row { get; }
        public string Command { get; }
        public CommandIntent Intent { get; }
        public WaitIntent WaitIntent { get; }
        //◆ Set changes the ambient timeout. Verification and selector-count waits may state a line-local timeout.
        //◆ Other operations and neutral non-count waits keep the ambient budget.
        public TimeSpan? OperationTimeout { get; }
        public string Target { get; }
        public string ProtectedValue { get; }
        public ImmutableArray<string> ExpectedValues { get; }
        public string Group { get; }
        public string Page { get; }
        public ImmutableArray<string> OriginalFields { get; }
        public string CollectionRowKey { get; }
        public BrowserReadSelection ReadSelection { get; }
        //◆ VerifyProperty may request a single observation, comparison or polarity. A selector-count wait may
        //◆  also negate its ordinal count comparison. Other nondefault requests are refused before dispatch.
        //◆ Asking is not the frozen rule: the execution's own ambient verification point also makes a property or
        //◆  collection verification single, so the request is one of two inputs to the one frozen decision.
        public bool SingleObservationRequested { get; }
        public MatchRule Match { get; }
        public bool Negated { get; }
        //◆ Which expected values are patterns rather than literals, aligned to ExpectedValues by position. The
        //◆  pattern text itself stays in the expected value it belongs to; this says only how to read it, and
        //◆  the untouched authored cells are still in OriginalFields.
        //◆ Default means every value is a literal, which is every existing line. A nondefault vector must have
        //◆  exactly as many entries as there are expected values and at least one true, so it always changes a
        //◆  meaning; a wrong shape is refused rather than read as all-literal.
        public ImmutableArray<bool> ExpectedPatternFlags { get; }
    }

    public sealed class ExecuteRequest
    {
        public ExecuteRequest(ExecutionBinding binding,
            string requestId,
            AuthoredLine line) { Binding = binding;
            RequestId = requestId;
            Line = line;
            }
        public ExecutionBinding Binding { get; }
        public string RequestId { get; }
        public AuthoredLine Line { get; }
    }
    public enum LineStatus { Passed,
            FailedContinue,
            FailedStop,
            Neutral,
            Terminal,
            Refused,
            Expired,
            Cancelled,
            Unestablished }

    public sealed class LineAnswer
    {
        public LineAnswer(LineStatus status,
            string message,
            ContinuationKind continuation,
            TerminalSnapshot terminal,
            TerminalPersistence persistence,
            string observedValue = null) { Status = status;
            Message = message;
            Continuation = continuation;
            Terminal = terminal;
            Persistence = persistence;
            ObservedValue = observedValue;
            }
        public LineStatus Status { get; }
        public string Message { get; }
        public ContinuationKind Continuation { get; }
        public TerminalSnapshot Terminal { get; }
        public TerminalPersistence Persistence { get; }
        //◆ The value a pure read line observed, taken from its own accepted fact: the attribute's or property's
        //◆  exact text, the empty string when that is what was there, or null for an attribute the element does
        //◆  not set. Null for every other line and for any status but Passed, where Status alone carries the
        //◆  outcome: a null here is never a read result on its own.
        public string ObservedValue { get; }
    }

    public sealed class BoundaryObservationRequest
    {
        public BoundaryObservationRequest(string invocationId,
            ExecutionBinding binding,
            BoundaryKind boundary,
            BoundaryObservationKind observation,
            ProcessRef participant,
            ObservationTime observed,
            bool runnerExitObserved = false,
            DateTimeOffset? runnerExitUtc = null)
        { InvocationId = invocationId;
            Binding = binding;
            Boundary = boundary;
            Observation = observation;
            Participant = participant;
            Observed = observed;
            RunnerExitObserved = runnerExitObserved;
            RunnerExitUtc = runnerExitObserved ? runnerExitUtc : null;
        }
        public bool RunnerExitObserved { get; }
        public DateTimeOffset? RunnerExitUtc { get; }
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
        public EndRequest(ExecutionBinding binding,
            string requestId,
            MonotonicCut cut,
            bool supportedCompletionFailed) { Binding = binding;
            RequestId = requestId;
            Cut = cut;
            SupportedCompletionFailed = supportedCompletionFailed;
            }
        public ExecutionBinding Binding { get; }
        public string RequestId { get; }
        public MonotonicCut Cut { get; }
        //◆ This field's whole meaning, and the caller duty on both sides of it.
        //◆ True states that at least one operation of this execution, authored for an ALREADY ACTIVATED execution
        //◆  and accepted by the caller's supported vocabulary, either was answered as completed-failed or reached
        //◆  no established completion. Both ways that happens are included: the answer did not arrive or did not
        //◆  decode -- the line exceeded the transport frame, the send was undelivered, the transport refused it,
        //◆  the exchange ended without an answer, or the reply was undecodable -- OR the answer arrived and stated
        //◆  that the completion itself was not established, which the runtime answers for its own reasons,
        //◆  including before the operation was ever admitted.
        //◆ A caller states it for its own execution only, once, and never withdraws it.
        //◆ False states the absence of that witness, never that every operation succeeded. These leave it false
        //◆  and a caller may not report any of them here: an authored row the caller's own vocabulary refused, a
        //◆  row attempted with no activation, a row refused because an earlier row already stopped the script, and
        //◆  an answer stating the runtime's OWN deadline or withdrawal, whether it arrives as the typed deadline
        //◆  notice or as a decoded line answer, because each of those carries its own cause and terminal.
        //◆ Required, so an end never omits what its caller observed; a receiver may not default it.
        //◇ Needed because the caller observes answers the runtime never receives, while the runtime's accepted
        //◇ command summary is what the ending reads. Without this one bit an execution whose only supported
        //◇ operation never reached the runtime at all elects a clean normal end.
        public bool SupportedCompletionFailed { get; }
    }

    public enum EndStatus { TerminalReported, Owed, Refused, Expired, Cancelled }

    public sealed class EndAnswer
    {
        public EndAnswer(EndStatus status,
            TerminalSnapshot terminal,
            bool releaseOwed,
            ImmutableArray<ReleaseBlocker> blockers,
            LifecycleFaultObservation lastFault) { Status = status;
            Terminal = terminal;
            ReleaseOwed = releaseOwed;
            Blockers = blockers;
            LastFault = lastFault;
            }
        public EndStatus Status { get; }
        public TerminalSnapshot Terminal { get; }
        public bool ReleaseOwed { get; }
        public ImmutableArray<ReleaseBlocker> Blockers { get; }
        public LifecycleFaultObservation LastFault { get; }
    }

    public sealed class AwaitReleaseRequest
    {
        public AwaitReleaseRequest(ExecutionBinding binding,
            string terminalIdentity,
            MonotonicCut cut) { Binding = binding;
            TerminalIdentity = terminalIdentity;
            Cut = cut;
            }
        public ExecutionBinding Binding { get; }
        public string TerminalIdentity { get; }
        public MonotonicCut Cut { get; }
    }

    public enum ReleaseStatus { Released, Owed, Refused, Expired, Cancelled }
    public enum ReleaseBlocker { CaptureOwed,
            BrowserOwed,
            CleanupNotObserved,
            WritersOwed,
            HandoffOwed,
            RecordCloseOwed,
            TerminalOwed,
            LineFactsOwed,
            LineFactRefused,
            LifecycleFault }

    public sealed class ReleaseAnswer
    {
        public ReleaseAnswer(ReleaseStatus status,
            ImmutableArray<ReleaseBlocker> blockers,
            LifecycleFaultObservation lastFault) { Status = status;
            Blockers = blockers;
            LastFault = lastFault;
            }
        public ReleaseStatus Status { get; }
        public ImmutableArray<ReleaseBlocker> Blockers { get; }
        public LifecycleFaultObservation LastFault { get; }
    }

    public sealed class ScriptStopRequest
    {
        public ScriptStopRequest(ExecutionBinding binding,
            string requestId,
            TimeoutNotice notice) { Binding = binding;
            RequestId = requestId;
            Notice = notice;
            }
        public ExecutionBinding Binding { get; }
        public string RequestId { get; }
        public TimeoutNotice Notice { get; }
    }

    public enum TerminalPersistence { NotApplicable, Unconfirmed, Durable }
    public enum StopStanding { Requested, Observed, Failed, Unknown }
    public sealed class TimeoutNotice
    {
        public TimeoutNotice(ObservationTime lapsed,
            StopStanding stop,
            TerminalPersistence persistence,
            TerminalSnapshot terminal) { Lapsed = lapsed;
            Stop = stop;
            Persistence = persistence;
            Terminal = terminal;
            }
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
    public enum RunRetireStatus { Retired, Owed, Cancelled }

    public sealed class RunRetireAnswer
    {
        public RunRetireAnswer(RunRetireStatus status) { Status = status; }
        public RunRetireStatus Status { get; }
    }
}
