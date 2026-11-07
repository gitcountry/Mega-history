//◆ Fixture/server requests and original configured operation durations, never translated remaining cuts.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Keeps_ExecutionFacts;

namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime
{
    //◆ immutable per-launch input acquired once by the FitSharp Entry. Private bootstrap data, never
    //◆  evidence, a command result, log or public StartRuntimeAnswer. The host receives only the matching digest, not
    //◆  the credential.
    //◆ the private live host's one logical launch-argument vector, owned here for producer
    //◆  (PrivateHostLaunch) and consumer (LiveRuntimeEntry): exactly ArgumentCount positional values:
    //◆  [ArgumentEndpoint] this Endpoint; [ArgumentRunnerPid] the launching runner's actual PID and
    //◆  [ArgumentRunnerStartUtcTicks] its actual start time as UTC ticks, both invariant decimal integers
    //◆  (ToString/Parse with CultureInfo.InvariantCulture, no sign or grouping for these non-negative values);
    //◆  [ArgumentAuthenticationDigest] this AuthenticationDigest. The Credential is never an argument. A missing, extra
    //◆  or malformed value is a visible startup refusal, never a guessed identity.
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
        //◆ matching digest computed once at the Entry along with this launch's credential, not an ambient
        //◆  lookup: exactly ValueDigest.Of over the one-element list [Credential], case-sensitive. The Credential is
        //◆  fresh per launch from a cryptographic random source with at least 128 bits of entropy (its text form is
        //◆  representation only). The host recomputes that primitive over the credential its exact peer presents.
        public string AuthenticationDigest { get; }
    }

    public sealed class ChannelBinding
    {
        public ChannelBinding(LaunchBootstrap bootstrap, ProcessRef host) { Bootstrap = bootstrap; Host = host; }
        public LaunchBootstrap Bootstrap { get; }
        public ProcessRef Host { get; }
    }

    //◆ the one supported whole-frame wire bound, owned here because both sides of this channel must agree on
    //◆  it and both entries construct from this box: the FitSharp Entry's runner-side client and the runtime
    //◆  Entry's host-side server. It is no longer an operator value, so no environment can set the two sides
    //◆  differently; the codec's own ceiling and the connection's read bound are this same number.
    //◇ Published as a box-level value rather than from the private codec unit, so neither entry references
    //◇  that unit and MEGA003 stays as it is.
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
        { InvocationId = invocationId; ExternalReferences = externalReferences; DurationOverride = durationOverride; SoftMaximumOverride = softMaximumOverride; Budget = budget; ReleaseBudget = releaseBudget; }
        public string InvocationId { get; }
        public ExternalReferences ExternalReferences { get; }
        public string DurationOverride { get; }
        public string SoftMaximumOverride { get; }
        public TimeSpan Budget { get; }
        //◆ the configured duration of the startup-failure delivery exit (End, then AwaitRelease), a
        //◆  separate operation stamped when that exit begins; it is the same release bound EndExecution uses.
        public TimeSpan ReleaseBudget { get; }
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
        public ScriptRowRequest(int row, ImmutableArray<string> cells, string group, string page, TimeSpan budget) { Row = row; Cells = cells; Group = group; Page = page; Budget = budget; }
        public int Row { get; }
        public ImmutableArray<string> Cells { get; }
        public string Group { get; }
        public string Page { get; }
        public TimeSpan Budget { get; }
    }

    public enum ScriptRowStatus { Unestablished, Passed, FailedContinue, FailedStop, Neutral, Terminal, Refused, Expired, Cancelled }

    //◆ Status is the boundary's closed row result, independent of diagnostic text. Default, unknown and
    //◆  explicit Unestablished stop; Passed is derived only from Passed, never from Neutral or continuation.
    //◆ ObservedValue is the value a pure read row returned, and it is kept only with a Passed status: the
    //◆  runtime's own observed text, the empty string when that is what was there, or null for an attribute the
    //◆  element does not set. It is null for every other row and under every other status, so a caller reads the
    //◆  outcome from Status and never from a null value.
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

    public enum ScriptRetireAnswer { Retired, Owed }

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
