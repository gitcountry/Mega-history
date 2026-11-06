//◆ Carry runner activation, authored line, boundary, ending and release facts.
using System;
using System.Collections.Generic;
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
            Cancelled }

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
            BrowserReadSelection readSelection)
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
            }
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
        public BrowserReadSelection ReadSelection { get; }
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
            TerminalPersistence persistence) { Status = status;
            Message = message;
            Continuation = continuation;
            Terminal = terminal;
            Persistence = persistence;
            }
        public LineStatus Status { get; }
        public string Message { get; }
        public ContinuationKind Continuation { get; }
        public TerminalSnapshot Terminal { get; }
        public TerminalPersistence Persistence { get; }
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
        //◆ The caller's own witness that at least one ALREADY ACTIVATED operation of valid supported vocabulary was
        //◆  dispatched and answered as completed-failed. Required, so no end omits what its caller observed.
        //◆ It says nothing else: a locally refused or malformed authored row, an unestablished outcome, a lapse and
        //◆  a withdrawal are not completion failures and leave it false. False is therefore the absence of such a
        //◆  witness, never a claim that every operation succeeded.
        //◇ Needed because the caller observes each operation's own answer, while the runtime's accepted command
        //◇ summary is what the ending reads: without this one bit, a real supported failure the caller already saw
        //◇ could be absent from the aggregate the terminal is elected from.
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
