//◆ Scope: Fixture/server requests and original configured operation durations, never translated remaining cuts.
using System;
using System.Collections.Immutable;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Keeps_ExecutionFacts;

namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime
{
    //◆ Scope:
    //◆   Covers:     One immutable per-launch bootstrap acquired by FitSharp Entry.
    //◆   Excludes:   Publishing credential material as evidence, logs, command results or StartRuntimeAnswer.
    //◆ Invariant:    The launch vector is exactly endpoint, actual runner PID, actual start UTC ticks and
    //◆               authentication digest at their named positions. Encode PID and ticks as invariant nonnegative
    //◆               decimal integers. The credential is never a launch argument. Missing, extra or malformed values
    //◆               refuse startup.
    public sealed class LaunchBootstrap
    {
        public const int ArgumentEndpoint = 0;
        public const int ArgumentRunnerPid = 1;
        public const int ArgumentRunnerStartUtcTicks = 2;
        public const int ArgumentAuthenticationDigest = 3;
        public const int ArgumentCount = 4;
        public LaunchBootstrap(string endpoint, string credential, string authenticationDigest) { Endpoint = endpoint; Credential = credential; AuthenticationDigest = authenticationDigest; }
        public string Endpoint { get; }
        public string Credential { get; }
        //◆ Invariant:    Entry draws a fresh cryptographic credential with at least 128 bits of entropy and computes
        //◆               the case-sensitive ValueDigest.Of([Credential]) once. The host recomputes it over the
        //◆               credential presented by the exact peer.
        public string AuthenticationDigest { get; }
    }

    public sealed class ChannelBinding
    {
        public ChannelBinding(LaunchBootstrap bootstrap, ProcessRef host) { Bootstrap = bootstrap; Host = host; }
        public LaunchBootstrap Bootstrap { get; }
        public ProcessRef Host { get; }
    }

    //◆ Invariant:    Both entries use the same published whole-frame limit for codec and connection, without an
    //◆               environment override.
    //◇ JustifyNonobviousChoice:
    //◇   Choice:     Publish the limit through the box.
    //◇   Because:    Both entries must agree while avoiding a dependency on the private codec unit (MEGA003).
    public sealed class ChannelFraming
    {
        public const int MaximumFrameBytes = 65536;
    }

    public enum ChannelConnectAnswer { Connected, Refused, Unavailable, Expired, Cancelled }

    public sealed class StartRuntimeRequest
    {
        public StartRuntimeRequest(string scriptIdentity, TimeSpan budget, LaunchBootstrap bootstrap) { Bootstrap = bootstrap; ScriptIdentity = scriptIdentity; Budget = budget; }
        public LaunchBootstrap Bootstrap { get; }
        public string ScriptIdentity { get; }
        public TimeSpan Budget { get; }
    }

    public enum StartRuntimeStatus { Started, Failed, Expired, Cancelled }

    public sealed class StartRuntimeAnswer
    {
        public StartRuntimeAnswer(StartRuntimeStatus status, ProcessRef host) { Status = status; Host = host; }
        public StartRuntimeStatus Status { get; }
        public ProcessRef Host { get; }
    }

    public sealed class ScriptActivateRequest
    {
        public ScriptActivateRequest(string invocationId, ExternalReferences externalReferences, string durationOverride, string softMaximumOverride, TimeSpan budget, TimeSpan releaseBudget)
            : this(invocationId, externalReferences, durationOverride, softMaximumOverride, budget, releaseBudget, null) { }

        public ScriptActivateRequest(string invocationId, ExternalReferences externalReferences, string durationOverride,
            string softMaximumOverride, TimeSpan budget, TimeSpan releaseBudget, TimeSpan? loginStepTimeout)
        {
            InvocationId = invocationId;
            ExternalReferences = externalReferences;
            DurationOverride = durationOverride;
            SoftMaximumOverride = softMaximumOverride;
            Budget = budget;
            ReleaseBudget = releaseBudget;
            LoginStepTimeout = loginStepTimeout;
        }
        public string InvocationId { get; }
        public ExternalReferences ExternalReferences { get; }
        public string DurationOverride { get; }
        public string SoftMaximumOverride { get; }
        public TimeSpan Budget { get; }
        //◆ Invariant:    Startup-failure delivery stamps a separate End and AwaitRelease cut using the same configured
        //◆               release duration as EndExecution.
        public TimeSpan ReleaseBudget { get; }
        public TimeSpan? LoginStepTimeout { get; }
    }

    public enum ScriptActivateStatus { Activated, PredecessorUnsettled, Refused, Failed, Disconnected, Expired, Cancelled }

    public sealed class ScriptActivateAnswer
    {
        public ScriptActivateAnswer(ScriptActivateStatus status, string executionId, string message) { Status = status; ExecutionId = executionId; Message = message; }
        public ScriptActivateStatus Status { get; }
        public string ExecutionId { get; }
        public string Message { get; }
    }

    public sealed class ScriptRowRequest
    {
        public ScriptRowRequest(int row, ImmutableArray<string> cells, string group, string page, TimeSpan budget)
            : this(row, cells, group, page, budget, true) { }

        public ScriptRowRequest(int row, ImmutableArray<string> cells, string group, string page, TimeSpan budget,
            bool hasSourceRow)
        { Row = row; Cells = cells; Group = group; Page = page; Budget = budget; HasSourceRow = hasSourceRow; }
        public int Row { get; }
        public ImmutableArray<string> Cells { get; }
        public string Group { get; }
        public string Page { get; }
        public TimeSpan Budget { get; }
        public bool HasSourceRow { get; }
    }

    public enum ScriptRowStatus { Unestablished, Passed, FailedContinue, FailedStop, Neutral, Terminal, Refused, Expired, Cancelled }

    //◆ BoundInference:
    //◆   From:       ScriptRowAnswer.Status.
    //◆   Warrants:   Typed status governs independently of the message. Default, unknown and Unestablished stop.
    //◆               Neutral and continuation alone do not establish Passed.
    //◆ BoundInference:
    //◆   From:       ObservedValue on a Passed pure read.
    //◆   Warrants:   The exact observed text, including empty, or null for an unset attribute.
    //◆   LeavesOpen: The outcome of a null-valued row. Non-passing and non-read rows can also carry null.
    public sealed class ScriptRowAnswer
    {
        public ScriptRowAnswer(ScriptRowStatus status, bool continueScript, string message,
            string observedValue = null)
        {
            switch (status)
            {
                case ScriptRowStatus.Unestablished:
                case ScriptRowStatus.Passed:
                case ScriptRowStatus.FailedContinue:
                case ScriptRowStatus.FailedStop:
                case ScriptRowStatus.Neutral:
                case ScriptRowStatus.Terminal:
                case ScriptRowStatus.Refused:
                case ScriptRowStatus.Expired:
                case ScriptRowStatus.Cancelled: Status = status; break;
                default: Status = ScriptRowStatus.Unestablished; break;
            }
            ContinueScript = Status != ScriptRowStatus.Unestablished && continueScript;
            Message = message;
            ObservedValue = Status == ScriptRowStatus.Passed ? observedValue : null;
        }
        public ScriptRowStatus Status { get; }
        public bool Passed { get { return Status == ScriptRowStatus.Passed; } }
        public bool ContinueScript { get; }
        public string Message { get; }
        public string ObservedValue { get; }
    }

    public sealed class ScriptEndRequest
    {
        public ScriptEndRequest(TimeSpan budget) { Budget = budget; }
        public TimeSpan Budget { get; }
    }

    public enum ScriptEndStatus { Released, ReleaseOwed, RuntimeGone, Expired, Cancelled }

    public sealed class ScriptEndAnswer
    {
        public ScriptEndAnswer(ScriptEndStatus status, TerminalOutcome outcome, bool outcomeKnown, string message) { Status = status; Outcome = outcome; OutcomeKnown = outcomeKnown; Message = message; }
        public ScriptEndStatus Status { get; }
        public TerminalOutcome Outcome { get; }
        public bool OutcomeKnown { get; }
        public string Message { get; }
    }

    public sealed class ScriptRetireRequest
    {
        public ScriptRetireRequest(TimeSpan budget) { Budget = budget; }
        public TimeSpan Budget { get; }
    }

    public enum ScriptRetireAnswer { Retired, Owed, Released }

    public sealed class ServeRequest
    {
        public ServeRequest(ProcessRef expectedPeer, string authenticationDigest) { ExpectedPeer = expectedPeer; AuthenticationDigest = authenticationDigest; }
        public ProcessRef ExpectedPeer { get; }
        public string AuthenticationDigest { get; }
    }

    public enum ServeAnswer { Serving, Refused, Unavailable }

    public sealed class ServeRetireRequest
    {
        public ServeRetireRequest(TimeSpan budget) { Budget = budget; }
        public TimeSpan Budget { get; }
    }

    public enum ServeRetireAnswer { Retired, Owed }
}
