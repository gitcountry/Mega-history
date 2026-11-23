//◆ Scope: Carries runner activation, authored line, boundary, ending and release values.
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
            ImmutableArray<bool> expectedPatternFlags = default(ImmutableArray<bool>),
            ExpectedRequest expectedRequest = null,
            ServerRequestMethod serverMethod = ServerRequestMethod.None, WaitUntilOptions waitUntil = null)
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
            ExpectedRequest = expectedRequest;
            ServerMethod = serverMethod;
            WaitUntil = waitUntil;
            }
        public string AuthoredId { get; }
        public int Row { get; }
        public string Command { get; }
        public CommandIntent Intent { get; }
        public WaitIntent WaitIntent { get; }
        //◆ Invariant:    Set changes ambient timeout. Verifications and selector-count waits can carry a line-local
        //◆               timeout. Other operations and neutral non-count waits keep the ambient budget.
        public TimeSpan? OperationTimeout { get; }
        public string Target { get; }
        public string ProtectedValue { get; }
        public ImmutableArray<string> ExpectedValues { get; }
        public string Group { get; }
        public string Page { get; }
        public ImmutableArray<string> OriginalFields { get; }
        public string CollectionRowKey { get; }
        public BrowserReadSelection ReadSelection { get; }
        //◆ Invariant:    VerifyProperty admits an explicit single observation, comparison or polarity. A selector-count
        //◆               wait may negate count comparison. Other nondefault inputs refuse before dispatch. The ambient
        //◆               point independently makes property and collection verification single.
        public bool SingleObservationRequested { get; }
        public MatchRule Match { get; }
        public bool Negated { get; }
        //◆ Invariant:    Pattern flags align with ExpectedValues and leave OriginalFields unchanged. Default means all
        //◆               values are literal. A supplied vector must align exactly and contain at least one true, or it
        //◆               refuses.
        public ImmutableArray<bool> ExpectedPatternFlags { get; }
        //◆ Invariant:    Null unless the row declares one browser request. Only an ActivateTarget line may carry one;
        //◆               any other line that does refuses before dispatch.
        public ExpectedRequest ExpectedRequest { get; }
        //◆ Invariant: Only SendRequest carries a server method and a protected request body.
        public ServerRequestMethod ServerMethod { get; }
        public WaitUntilOptions WaitUntil { get; }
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
        //◆ BoundInference:
        //◆   From:       ObservedValue on a passed pure read.
        //◆   Warrants:   The accepted cell supplies its text, including empty, or null for an absent attribute. Other
        //◆               intents or statuses carry null. Null alone establishes neither value nor pass.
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
        //◆ Duty:
        //◆   Actor:      Ending caller.
        //◆   Do:         Supply this field for the caller’s own activated execution and latch true once witnessed. The
        //◆               receiver requires it. Exclude vocabulary refusals, attempts without activation, rows stopped
        //◆               by earlier work, and the runtime’s own deadline or withdrawal.
        //◆ BoundInference:
        //◆   From:       True.
        //◆   Warrants:   A supported operation of this already activated execution completed-failed or had no
        //◆               established completion. This includes overbound or refused transport, undelivered or missing
        //◆               reply, undecodable reply and an explicit unestablished completion before or after admission.
        //◆ BoundInference:
        //◆   From:       False.
        //◆   Warrants:   The caller has no such witness.
        //◆   LeavesOpen: Whether every operation passed.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Carry the caller's observed failure into End.
        //◇   Because:    The accepted runtime summary cannot report a supported operation that never reached the
        //◇               runtime.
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
            LifecycleFaultObservation lastFault,
            TerminalSnapshot terminal = null) { Status = status;
            Blockers = blockers;
            LastFault = lastFault;
            Terminal = terminal;
            }
        public ReleaseStatus Status { get; }
        public ImmutableArray<ReleaseBlocker> Blockers { get; }
        public LifecycleFaultObservation LastFault { get; }
        //◆ BoundInference:
        //◆   From:       A terminal carried by Released.
        //◆   Warrants:   The responder names the execution's accepted terminal; null establishes no outcome.
        public TerminalSnapshot Terminal { get; }
    }

    //◆ Invariant:    The invocation and binding name the owning operation, never a channel frame ID. The channel
    //◆               resolves the exact dispatched frame from that identity.
    public sealed class ScriptStopRequest
    {
        public ScriptStopRequest(ExecutionBinding binding,
            string invocationId,
            TimeoutNotice notice) { Binding = binding;
            InvocationId = invocationId;
            Notice = notice;
            }
        public ExecutionBinding Binding { get; }
        public string InvocationId { get; }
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

    //◆ BoundInference:
    //◆   From:       Enqueued.
    //◆   Warrants:   The notice won first-answer admission on the named operation’s own dispatched frame.
    //◆   LeavesOpen: Whether the channel wrote it, the runner received it, or terminal delivery was established.
    //◆ BoundInference:
    //◆   From:       NoOutstanding.
    //◆   Warrants:   No open frame could accept this as the operation’s first answer. The runner may be idle, in
    //◆               cleanup or already answered.
    //◆   LeavesOpen: Whether delivery or non-delivery was established.
    //◆ BoundInference:
    //◆   From:       ChannelGone.
    //◆   Warrants:   Admission closed after peer-channel loss, so this answer is undeliverable.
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
