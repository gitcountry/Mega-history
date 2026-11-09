//◆ Translates fixture calls and confirms release before next-test admission.
//◆ Best-known arts: protocol state machine; separation of policy and transport.
//◇ Minimal sufficiency: one endpoint and originating-runner gate; no workflow engine.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests;
using Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Launches_PrivateRuntimeHost;

namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Serves_FitSharpFixture
{
    internal sealed class FixtureEndpoint : IScriptExecution
    {
        private readonly IChannelClient _channel;
        private readonly IRuntimeLaunch _launch;
        private readonly IPayloadCodec _codec;
        private readonly NextTestGate _gate;
        private readonly TimeProvider _time;
        private readonly IRetryPause _pause;
        private bool _startAttempted;
        private bool _connected;
        private ProcessRef _host;
        private ProcessRef _runner;
        private bool _activateAttempted;
        private ExecutionBinding _activated;
        private bool _rowsStopped;
        //◆ What EndRequest.SupportedCompletionFailed states, as this endpoint observed it across the whole script.
        //◆ Set only, so a later passing row does not undo a failure already observed, and read once at End.
        private bool _supportedCompletionFailed;
        private bool _released;
        private bool _retireFrameReached;
        private long _frames;

        //◆ The gate is the runner scope's, shared by every fixture object of this runner process (IRunnerGate); the
        //◆  channel, codec, launch and retry pause are this fixture's own.
        internal FixtureEndpoint(IChannelClient channel, IRuntimeLaunch launch, IPayloadCodec codec, IRunnerGate gate, IRetryPause pause, TimeProvider time)
        {
            NextTestGate own = gate as NextTestGate;
            if (own == null) throw new ArgumentException("the runner gate was not made by this unit", nameof(gate));
            _channel = channel;
            _launch = launch;
            _codec = codec;
            _gate = own;
            _time = time;
            _pause = pause;
        }

        //◆ Stamp one budget cut; launch, then connect using the actual returned binding and the same cut.
        //◆ Only Connected means Started. On failure Close and observe launch retirement without killing the host.
        //◆ Preserve primary failure and known Host; Runner comes only from the Started launch answer.
        public StartRuntimeAnswer StartOwnedRuntime(StartRuntimeRequest request, CancellationToken cancellation)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            if (_startAttempted) return new StartRuntimeAnswer(StartRuntimeStatus.Failed, _host);
            _startAttempted = true;
            MonotonicCut cut = Stamp(request.Budget);
            RuntimeLaunchAnswer launched = _launch.Start(request.ScriptIdentity, request.Bootstrap, cut, cancellation);
            if (launched == null || launched.Status != RuntimeLaunchStatus.Started || launched.Binding == null || launched.Host == null || launched.Runner == null)
            {
                ProcessRef known = launched == null ? null : launched.Host;
                _channel.Close(cut, cancellation);
                _launch.Retire(cut, cancellation);
                return new StartRuntimeAnswer(StartStatus(launched == null ? RuntimeLaunchStatus.Failed : launched.Status), known);
            }
            _host = launched.Host;
            _runner = launched.Runner;
            ChannelConnectAnswer connected = _channel.Connect(launched.Binding, cut, cancellation);
            if (connected == ChannelConnectAnswer.Connected)
            {
                _connected = true;
                return new StartRuntimeAnswer(StartRuntimeStatus.Started, _host);
            }
            _channel.Close(cut, cancellation);
            _launch.Retire(cut, cancellation);
            StartRuntimeStatus failed = connected == ChannelConnectAnswer.Expired ? StartRuntimeStatus.Expired
                : connected == ChannelConnectAnswer.Cancelled ? StartRuntimeStatus.Cancelled : StartRuntimeStatus.Failed;
            return new StartRuntimeAnswer(failed, _host);
        }

        //◆ Activate once per fixture. Validate decimal overrides and payload bound before gate mutation or sending.
        //◆ Use the launched Runner, unchanged; null overrides mean absent, other values are never clamped.
        //◆ Capture the predecessor before closing admission. A successful exact binding acknowledges activation.
        //◆ Failed/refused/uncertain bindings never acknowledge; PredecessorUnsettled never replaces the older gate.
        //◆ Only Activated or Existing permits test work; every other first activation runs startup-failure exit.
        public ScriptActivateAnswer Activate(ScriptActivateRequest request, CancellationToken cancellation)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            MonotonicCut cut = Stamp(request.Budget);
            if (_activateAttempted) return new ScriptActivateAnswer(ScriptActivateStatus.Failed, null, "Activate was already asked for this fixture");
            _activateAttempted = true;
            ExecutionBinding named;
            bool lost;
            ScriptActivateAnswer answer = AskFirstActivation(request, cut, cancellation, out named, out lost);
            if (lost) _gate.HoldAfterLostActivation(request.InvocationId);
            if (answer.Status != ScriptActivateStatus.Activated && _connected) StartupFailureExit(named, request.ReleaseBudget, cancellation);
            return answer;
        }

        //◆ Re-ask only decoded Uncertain/Unavailable/Expired and PredecessorWriterBusy, with identical
        //◆ invocation/request, after IRetryPause. PredecessorUnsettled stays one-shot and refuses at once.
        //◆ Check original cut/token before every ask. Never retry lost, malformed, Undelivered or refused replies.
        //◆ With an older predecessor held, a sent activation whose last exchange names no binding and is unknown
        //◆ records a lost-activation hold. Timeout, lost/undelivered/malformed and empty success are unknown.
        //◆ Decoded refusal/failure/cancellation, undispatched OverBound, exhausted decoded uncertainty and local
        //◆ refusal do not create that hold; an activation begun on an open gate does not either.
        //◆ Other invocations then fail locally as PredecessorUnsettled; exact same-invocation recovery owns release.
        private ScriptActivateAnswer AskFirstActivation(ScriptActivateRequest request, MonotonicCut cut, CancellationToken cancellation, out ExecutionBinding named, out bool lost)
        {
            named = null;
            lost = false;
            long seconds = Count(request.DurationOverride);
            if (seconds < -1 || seconds > TimeSpan.MaxValue.Ticks / TimeSpan.TicksPerSecond)
                return new ScriptActivateAnswer(ScriptActivateStatus.Failed, null, "malformed DurationOverride");
            long soft = Count(request.SoftMaximumOverride);
            if (soft < -1 || soft > int.MaxValue) return new ScriptActivateAnswer(ScriptActivateStatus.Failed, null, "malformed SoftMaximumOverride");
            if (!_connected) return new ScriptActivateAnswer(ScriptActivateStatus.Disconnected, null, "no connected runtime host");
            string lostInvocation = _gate.ReadLostActivation();
            if (lostInvocation != null && !string.Equals(lostInvocation, request.InvocationId, StringComparison.Ordinal))
                return new ScriptActivateAnswer(ScriptActivateStatus.PredecessorUnsettled, null, "an earlier activation's reply was lost and its outcome is unknown, so no further test starts in this runner");
            RunnerPredecessor predecessor = _gate.Read();
            bool olderHeld = predecessor.Standing != PredecessorStanding.None && !string.Equals(predecessor.InvocationId, request.InvocationId, StringComparison.Ordinal);
            bool asked = false;
            bool decided = false;
            //◆ Whether the last VALID answer of this exchange was the predecessor's own held origin writer, so
            //◆  an expiry with that still standing reports the predecessor refusal rather than a bare budget end.
            bool writerBusy = false;
            var activation = new RunActivationRequest(request.InvocationId, request.ExternalReferences, seconds >= 0,
                seconds >= 0 ? new TimeSpan(seconds * TimeSpan.TicksPerSecond) : TimeSpan.Zero, soft >= 0, soft >= 0 ? (int)soft : 0,
                _runner, predecessor, cut);
            ImmutableArray<byte> payload = _codec.EncodeActivate(activation);
            if (payload.IsDefault) return new ScriptActivateAnswer(ScriptActivateStatus.Failed, null, "the activation cannot be encoded within the frame bound");
            _gate.TryCloseForInvocation(request.InvocationId, _host);
            ScriptActivateStatus outcome;
            string message;
            while (true)
            {
                CutEnd ended = cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
                if (ended == CutEnd.Expired)
                {
                    //◆ The last valid answer was the predecessor's own held origin writer, so the runner is
                    //◆  told the one thing that is true of it, in the exact words the one-shot refusal uses.
                    if (writerBusy)
                    {
                        named = null;
                        return new ScriptActivateAnswer(ScriptActivateStatus.PredecessorUnsettled, null,
                            "the runner's earlier execution is not settled");
                    }
                    outcome = ScriptActivateStatus.Expired;
                    message = "the activation budget ended";
                    break;
                }
                if (ended == CutEnd.Withdrawn)
                {
                    outcome = ScriptActivateStatus.Cancelled;
                    message = "withdrawn before the activation was asked again";
                    break;
                }
                ChannelReply reply = _channel.Send(new ChannelFrame(ChannelFrameKind.Activate, NextId(), payload), cut, cancellation);
                if (reply.Status != ChannelReplyStatus.OverBound)
                {
                    asked = true;
                    decided = false;
                }
                if (reply.Status == ChannelReplyStatus.Answered)
                {
                    if (_codec.ReplyKindOf(reply.Payload) == ReplyPayloadKind.Timeout && _codec.DecodeTimeout(reply.Payload) != null)
                    {
                        outcome = ScriptActivateStatus.Failed;
                        message = "the execution deadline answered the activation";
                        break;
                    }
                    RunActivationAnswer answer = _codec.DecodeActivationAnswer(reply.Payload);
                    if (answer == null)
                    {
                        outcome = ScriptActivateStatus.Failed;
                        message = "malformed activation answer; the activation is unknown";
                        break;
                    }
                    if (answer.Status == RunActivationStatus.PredecessorUnsettled)
                    {
                        named = null;
                        return new ScriptActivateAnswer(ScriptActivateStatus.PredecessorUnsettled, null, "the runner's earlier execution is not settled");
                    }
                    //◆ Handled BEFORE any supplied binding reaches the gate: the predecessor's exact origin
                    //◆  Commands file is held by some writer now, which is the one retryable blocker. The shape
                    //◆  permits no binding, no policy and no refusal, so a reply carrying any of them is not
                    //◆  this answer and fails closed instead of being read as a wait.
                    //◆ The older gate is PRESERVED: nothing of this exchange closes, refines, acknowledges or
                    //◆  reports anything on it, and only an actually settled predecessor still admits this
                    //◆  activation. The re-ask reuses this same invocation and the same payload under normal
                    //◆  correlation, after the existing IRetryPause on the ORIGINAL activation cut, and the
                    //◆  loop rechecks that cut and the caller's withdrawal before anything is sent again.
                    //◇ decided is set, so a KNOWN busy reply is never counted as a lost activation; a later
                    //◇ transport loss on a further ask keeps its own existing uncertainty handling.
                    if (answer.Status == RunActivationStatus.PredecessorWriterBusy)
                    {
                        if (answer.Binding != null || answer.Policy.HasValue
                            || answer.Refusal != RefusalExplanation.None)
                        {
                            outcome = ScriptActivateStatus.Failed;
                            message = "malformed predecessor-writer answer; the activation is unknown";
                            break;
                        }
                        writerBusy = true;
                        decided = true;
                        _pause.Pause(cut, cancellation);
                        continue;
                    }
                    if (answer.Binding != null)
                    {
                        named = answer.Binding;
                        _gate.CloseFor(request.InvocationId, _host, named);
                    }
                    if (answer.Status == RunActivationStatus.Activated || answer.Status == RunActivationStatus.Existing)
                    {
                        if (named == null)
                        {
                            outcome = ScriptActivateStatus.Failed;
                            message = "the runtime answered activated without naming its execution";
                            break;
                        }
                        _activated = named;
                        _gate.RecordActivationAcknowledged(named);
                        return new ScriptActivateAnswer(ScriptActivateStatus.Activated, named.ExecutionId, null);
                    }
                    if (answer.Status == RunActivationStatus.Uncertain || answer.Status == RunActivationStatus.Unavailable || answer.Status == RunActivationStatus.Expired)
                    {
                        //◆ A later valid answer of another shape replaces the held-writer one, so an expiry
                        //◆  after it reports its own uncertainty rather than the predecessor.
                        writerBusy = false;
                        decided = true;
                        _pause.Pause(cut, cancellation);
                        continue;
                    }
                    decided = true;
                    outcome = answer.Status == RunActivationStatus.Refused ? ScriptActivateStatus.Refused
                        : answer.Status == RunActivationStatus.Cancelled ? ScriptActivateStatus.Cancelled : ScriptActivateStatus.Failed;
                    message = answer.Status == RunActivationStatus.Refused ? RefusedMessage(answer.Refusal) : "the runtime did not activate";
                    break;
                }
                outcome = ReplyFailure(reply.Status);
                message = ReplyMessage(reply.Status);
                break;
            }
            lost = olderHeld && asked && !decided && named == null;
            return new ScriptActivateAnswer(outcome, named == null ? null : named.ExecutionId, message);
        }

        //◆ After activation: vocabulary refusal, translation, one frame under row budget, strict answer decoding.
        //◆ Unknown/malformed/Undelivered/lost means Unestablished/Stop; local or OverBound refusal is Refused/Stop.
        //◆ Timeout is Expired/Stop. Once Stop is answered, later rows are refused locally; no uncertain effect replays.
        //◆ The one closed Login spelling is the sole bounded-course branch (CompanyRowVocabulary.IsLoginCourse);
        //◆  every other row keeps this exact single-line fast path, with no list allocated for it.
        public ScriptRowAnswer Execute(ScriptRowRequest request, CancellationToken cancellation)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            if (_activated == null) return Stop(LineStatus.Refused, "no activated execution");
            if (_rowsStopped) return Stop(LineStatus.Refused, "an earlier row stopped the script; nothing was sent");
            string refusal = FitSharpVocabulary.Refusal(request);
            if (refusal != null) return Stop(LineStatus.Refused, refusal);
            if (CompanyRowVocabulary.IsLoginCourse(request)) return ExecuteLoginCourse(request, cancellation);
            MonotonicCut cut = Stamp(request.Budget);
            AuthoredLine line = FitSharpVocabulary.Translate(request);
            return SendLine(line, cut, cancellation);
        }

        //◆ One source row -> a fixed, finite course of frames, each under its own cut from the row's existing
        //◆  budget (never one 120 s cut for the whole course), and each line's own OperationTimeout travels
        //◆  with it unchanged (the toolbar WaitCondition carries its fixed 60 s; every other step carries
        //◆  none; no SetOperationTimeout/ResetOperationTimeout frame and no paired cleanup effect). Before
        //◆  every frame, SendLine's own pre-dispatch check is the stop/cancel authority, the same one the
        //◆  ordinary single-line fast path already relies on -- no second latch for dispatch. The first
        //◆  non-Passed step (a pre-dispatch Cancelled/Expired included, same as the channel's own Refused/
        //◆  FailedStop/Unestablished) stops this course and names that exact answer.
        //◆ This course's own duty: a non-Passed result that still continues gets latched and closed here.
        //◆  Status, Message and ObservedValue are preserved; an already-stopping result is returned as named.
        private ScriptRowAnswer ExecuteLoginCourse(ScriptRowRequest request, CancellationToken cancellation)
        {
            ImmutableArray<LoginCourseStep> steps = CompanyRowVocabulary.TranslateLoginCourse(request);
            ScriptRowAnswer result = null;
            for (int at = 0; at < steps.Length; at++)
            {
                LoginCourseStep step = steps[at];
                ScriptRowAnswer answer = SendLine(step.Line, Stamp(request.Budget), cancellation);
                result = NameStep(answer, step.Label);
                if (at == steps.Length - 1 || !answer.Passed) break;
            }
            if (!result.Passed && result.ContinueScript)
            {
                _rowsStopped = true;
                result = new ScriptRowAnswer(result.Status, false, result.Message, result.ObservedValue);
            }
            return result;
        }

        //◆ A Passed answer is returned unchanged. Any other status is renamed with the step's own fixed
        //◆  label, so the course's visible failure names the known failed substep rather than the row index.
        private static ScriptRowAnswer NameStep(ScriptRowAnswer answer, string label)
        {
            if (answer.Passed) return answer;
            return new ScriptRowAnswer(answer.Status, answer.ContinueScript, label + ": " + answer.Message, answer.ObservedValue);
        }

        //◆ One line, one frame, one cut: this execution's own supported operation, so an answer that
        //◆  establishes no completion for it is a supported-completion failure, as EndRequest.SupportedCompletionFailed
        //◆  states. An answer that states the runtime's OWN deadline or withdrawal is not, whether it arrives
        //◆  as the typed deadline notice or as a decoded line answer: those carry their own cause.
        //◆ Checked before every dispatch, ordinary single row or one Login course step alike: a cut already
        //◆  lapsed or a caller already withdrawn sends nothing. Expired/Cancelled here carry their own cause
        //◆  exactly as the runtime's own deadline/withdrawal answers do, so neither is a supported-completion
        //◆  failure; this is the existing cut/time/Stop machinery (Before's own pattern), not a second latch.
        private ScriptRowAnswer SendLine(AuthoredLine line, MonotonicCut cut, CancellationToken cancellation)
        {
            CutEnd before = cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
            if (before == CutEnd.Expired) return Stop(LineStatus.Expired, "the row budget ended before this line was sent");
            if (before == CutEnd.Withdrawn) return Stop(LineStatus.Cancelled, "withdrawn before this line was sent");
            string id = NextId();
            ImmutableArray<byte> payload = _codec.EncodeExecute(new ExecuteRequest(_activated, id, line));
            if (payload.IsDefault) return StopAsCompletionFailure(LineStatus.Refused, "the line cannot be encoded within the frame bound");
            ChannelReply reply = _channel.Send(new ChannelFrame(ChannelFrameKind.Execute, id, payload), cut, cancellation);
            if (reply.Status == ChannelReplyStatus.Undelivered) return StopAsCompletionFailure(LineStatus.Unestablished, "Undelivered: the line's outcome is unknown and it is not sent again");
            if (reply.Status == ChannelReplyStatus.OverBound) return StopAsCompletionFailure(LineStatus.Refused, "refused before dispatch (OverBound)");
            if (reply.Status != ChannelReplyStatus.Answered) return StopAsCompletionFailure(LineStatus.Unestablished, ReplyMessage(reply.Status));
            if (_codec.ReplyKindOf(reply.Payload) == ReplyPayloadKind.Timeout)
            {
                return _codec.DecodeTimeout(reply.Payload) == null
                    ? StopAsCompletionFailure(LineStatus.Unestablished, "malformed timeout answer")
                    : Stop(LineStatus.Expired, "the execution deadline answered this line");
            }
            LineAnswer answer = _codec.DecodeLineAnswer(reply.Payload);
            if (answer == null) return StopAsCompletionFailure(LineStatus.Unestablished, "malformed line answer");
            ScriptRowAnswer row = FitSharpVocabulary.Answer(answer);
            //◆ A decoded answer reports too, for a completed failure and for a completion the runtime states it
            //◆  did not establish. The runtime answers the second for its own reasons, including before this row
            //◆  was ever admitted, so the row is then in no fact of its own and nothing downstream carries it.
            //◇ A completed failure is kept here because an accepted result's own append may not be durable, so the
            //◇ runtime's accepted summary cannot be relied on to carry it either.
            if (row.Status == ScriptRowStatus.FailedContinue || row.Status == ScriptRowStatus.FailedStop
                || row.Status == ScriptRowStatus.Unestablished)
                _supportedCompletionFailed = true;
            //◆ RequireVisibleWithin is this one authored login prerequisite: its own classification is the
            //◆  ordinary continuation-permitted Verification wait, so an expired or otherwise non-Passed reply
            //◆  would otherwise let the script continue. Status and Message stay the runtime's own; only
            //◆  ContinueScript is forced here, at the row latch both authoring routes already share.
            if (row.ContinueScript && row.Status != ScriptRowStatus.Passed
                && FitSharpVocabulary.IsRequireVisibleCommand(line.Command))
                row = new ScriptRowAnswer(row.Status, false, row.Message, row.ObservedValue);
            if (!row.ContinueScript) _rowsStopped = true;
            return row;
        }

        //◆ One ReleaseBudget cut: End once. Expired/Cancelled return directly, preserving any reported terminal.
        //◆ Otherwise AwaitRelease carries End's terminal identity when observed, or null when none was observed.
        //◆ Re-ask only decoded Owed after IRetryPause; no ask after lapse/withdrawal. Released alone opens the gate.
        //◆ Other exits send Retire then Close; blockers remain visible without changing the primary exit.
        //◆ Unknown/Undelivered/malformed answers never establish terminal or release; disconnect is RuntimeGone.
        //◆ OutcomeKnown requires End's terminal. Busy/Timeout/refusal/loss are not Owed and never trigger re-ask.
        //◆ A successful runtime release after an earlier fixture stop discloses the separate script stop.
        public ScriptEndAnswer EndExecution(ScriptEndRequest request, CancellationToken cancellation)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            MonotonicCut cut = Stamp(request.Budget);
            bool stoppedBeforeEnd = _rowsStopped;
            _rowsStopped = true;
            ScriptEndAnswer answer = _activated == null
                ? new ScriptEndAnswer(ScriptEndStatus.ReleaseOwed, default(TerminalOutcome), false, "no activated execution to end")
                : EndAndRelease(_activated, cut, cancellation);
            if (answer.Status != ScriptEndStatus.Released) SendRetireFrame(cut, cancellation);
            _channel.Close(cut, cancellation);
            _launch.Retire(cut, cancellation);
            if (stoppedBeforeEnd && answer.Status == ScriptEndStatus.Released
                && answer.OutcomeKnown && answer.Outcome == TerminalOutcome.Succeeded)
                return new ScriptEndAnswer(answer.Status, answer.Outcome, answer.OutcomeKnown,
                    "fixture rows stopped before End");
            return answer;
        }

        //◆ Serial abandonment: one new cut; send Retire if neither release nor Retire was reached, then Close.
        //◆ Observe launch retirement under that same cut; Retired requires both joins, else Owed.
        //◆ Close/launch failure never replaces the primary end answer or opens the gate; later Retire has a new cut.
        public ScriptRetireAnswer Retire(ScriptRetireRequest request, CancellationToken cancellation)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            MonotonicCut cut = Stamp(request.Budget);
            if (!_released) SendRetireFrame(cut, cancellation);
            ChannelCloseAnswer closed = _channel.Close(cut, cancellation);
            RuntimeLaunchRetireAnswer launch = _launch.Retire(cut, cancellation);
            return closed == ChannelCloseAnswer.Closed && launch == RuntimeLaunchRetireAnswer.Retired ? ScriptRetireAnswer.Retired : ScriptRetireAnswer.Owed;
        }

        //◆ After an unsuccessful first activation on a Started host, a known own binding gets End/AwaitRelease
        //◆ under ReleaseBudget; Released opens only that exact gate, while the test still fails.
        //◆ No known own binding, or PredecessorUnsettled, attempts only Retire; an unsettled exit also sends Retire.
        //◆ Retire reports delivery abandonment; it never means release. Close follows, then bounded launch retirement.
        //◆ Never kill, stop or relaunch the host; its lifecycle settles it, or exact operator recovery remains owed.
        //◆ A later caller Retire re-observes this same cleanup under its own budget; it sends no second frame
        //◆  and opens no second release here.
        private void StartupFailureExit(ExecutionBinding named, TimeSpan releaseBudget, CancellationToken cancellation)
        {
            MonotonicCut cut = Stamp(releaseBudget);
            ScriptEndAnswer ended = named == null ? null : EndAndRelease(named, cut, cancellation);
            if (ended == null || ended.Status != ScriptEndStatus.Released) SendRetireFrame(cut, cancellation);
            _channel.Close(cut, cancellation);
            _launch.Retire(cut, cancellation);
        }

        //◆ EndExecution's End and AwaitRelease course (class Protocol) for this binding within the one cut; a course
        //◆  other than Released returns its exit without sending a Retire frame (the caller sends it).
        private ScriptEndAnswer EndAndRelease(ExecutionBinding binding, MonotonicCut cut, CancellationToken cancellation)
        {
            ImmutableArray<ReleaseBlocker> blockers = ImmutableArray<ReleaseBlocker>.Empty;
            ScriptEndAnswer before = Before(cut, cancellation, null, blockers, "End");
            if (before != null) return before;
            ImmutableArray<byte> endPayload = _codec.EncodeEnd(new EndRequest(binding, null, cut,
                _supportedCompletionFailed));
            ChannelReply ended = _channel.Send(new ChannelFrame(ChannelFrameKind.End, NextId(), endPayload), cut, cancellation);
            if (ended.Status != ChannelReplyStatus.Answered) return Exit(EndStatusOf(ended.Status), null, blockers, ReplyMessage(ended.Status));
            if (_codec.ReplyKindOf(ended.Payload) == ReplyPayloadKind.Timeout)
                return Exit(ScriptEndStatus.ReleaseOwed, null, blockers, "the execution deadline answered End; the release is unknown");
            EndAnswer end = _codec.DecodeEndAnswer(ended.Payload);
            if (end == null) return Exit(ScriptEndStatus.ReleaseOwed, null, blockers, "malformed End answer; the release is unknown");
            if (!end.Blockers.IsDefault) blockers = end.Blockers;
            TerminalSnapshot terminal = end.Terminal;
            string terminalIdentity = terminal == null ? null : terminal.Identity;
            if (terminal != null) _gate.RecordReportedTerminal(binding, terminalIdentity);
            if (end.Status == EndStatus.Expired) return Exit(ScriptEndStatus.Expired, terminal, blockers, "the runtime's End expired");
            if (end.Status == EndStatus.Cancelled) return Exit(ScriptEndStatus.Cancelled, terminal, blockers, "the runtime's End was cancelled");
            bool asked = false;
            while (true)
            {
                if (asked) _pause.Pause(cut, cancellation);
                before = Before(cut, cancellation, terminal, blockers, "AwaitRelease");
                if (before != null) return before;
                asked = true;
                ImmutableArray<byte> payload = _codec.EncodeAwaitRelease(new AwaitReleaseRequest(binding, terminalIdentity, cut));
                ChannelReply reply = _channel.Send(new ChannelFrame(ChannelFrameKind.AwaitRelease, NextId(), payload), cut, cancellation);
                if (reply.Status != ChannelReplyStatus.Answered) return Exit(EndStatusOf(reply.Status), terminal, blockers, ReplyMessage(reply.Status));
                if (_codec.ReplyKindOf(reply.Payload) == ReplyPayloadKind.Timeout)
                    return Exit(ScriptEndStatus.ReleaseOwed, terminal, blockers, "the execution deadline answered AwaitRelease; the release is unknown");
                ReleaseAnswer answer = _codec.DecodeReleaseAnswer(reply.Payload);
                if (answer == null) return Exit(ScriptEndStatus.ReleaseOwed, terminal, blockers, "malformed AwaitRelease answer; the release is unknown");
                if (!answer.Blockers.IsDefault && answer.Blockers.Length > 0) blockers = answer.Blockers;
                if (answer.Status == ReleaseStatus.Released)
                {
                    _gate.OpenAfterRelease(binding);
                    _released = true;
                    return Exit(ScriptEndStatus.Released, terminal, ImmutableArray<ReleaseBlocker>.Empty, null);
                }
                if (answer.Status == ReleaseStatus.Owed) continue;
                if (answer.Status == ReleaseStatus.Expired) return Exit(ScriptEndStatus.Expired, terminal, blockers, "the runtime's AwaitRelease expired");
                if (answer.Status == ReleaseStatus.Cancelled) return Exit(ScriptEndStatus.Cancelled, terminal, blockers, "the runtime's AwaitRelease was cancelled");
                return Exit(ScriptEndStatus.ReleaseOwed, terminal, blockers, "the runtime refused the release");
            }
        }

        //◆ null while the cut holds and the caller has not withdrawn; otherwise the exit for that, so no
        //◆  request is sent after the budget's end.
        private ScriptEndAnswer Before(MonotonicCut cut, CancellationToken cancellation, TerminalSnapshot terminal, ImmutableArray<ReleaseBlocker> blockers, string next)
        {
            CutEnd end = cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
            if (end == CutEnd.Expired) return Exit(ScriptEndStatus.Expired, terminal, blockers, "the release budget ended before " + next);
            if (end == CutEnd.Withdrawn) return Exit(ScriptEndStatus.Cancelled, terminal, blockers, "withdrawn before " + next);
            return null;
        }

        private void SendRetireFrame(MonotonicCut cut, CancellationToken cancellation)
        {
            if (_retireFrameReached || !_connected) return;
            _retireFrameReached = true;
            _channel.Send(new ChannelFrame(ChannelFrameKind.Retire, NextId(), default(ImmutableArray<byte>)), cut, cancellation);
        }

        private static ScriptEndAnswer Exit(ScriptEndStatus status, TerminalSnapshot terminal, ImmutableArray<ReleaseBlocker> blockers, string message)
        {
            bool known = terminal != null;
            string text = message;
            if (!blockers.IsDefault && blockers.Length > 0) text = (message ?? "") + "; blockers: " + Names(blockers);
            return new ScriptEndAnswer(status, known ? terminal.Outcome : default(TerminalOutcome), known, text);
        }

        private ScriptRowAnswer Stop(LineStatus status, string message)
        {
            _rowsStopped = true;
            return FitSharpVocabulary.Answer(new LineAnswer(status, message, ContinuationKind.Stop, null, TerminalPersistence.NotApplicable));
        }

        //◆ Stop this row AND report its supported completion as failed. The row's own status is whatever it
        //◆  actually is, Refused as well as Unestablished: a transport that refused the line still left this
        //◆  execution's own supported operation without an established completion.
        private ScriptRowAnswer StopAsCompletionFailure(LineStatus status, string message)
        {
            _supportedCompletionFailed = true;
            return Stop(status, message);
        }

        private MonotonicCut Stamp(TimeSpan budget)
        {
            return new MonotonicCut(_time.GetTimestamp(), budget);
        }

        private string NextId()
        {
            _frames++;
            char[] digits = new char[20];
            int at = digits.Length;
            long value = _frames;
            do
            {
                digits[--at] = (char)('0' + (int)(value % 10));
                value /= 10;
            }
            while (value > 0);
            return "f" + new string(digits, at, digits.Length - at);
        }

        //◆ -1 for null (not overridden); the value of one or more invariant decimal digits; -2 for any
        //◆  other text or a value beyond Int64.
        private static long Count(string text)
        {
            if (text == null) return -1;
            if (text.Length == 0) return -2;
            long value = 0;
            for (int at = 0; at < text.Length; at++)
            {
                char digit = text[at];
                if (digit < '0' || digit > '9') return -2;
                long next = digit - '0';
                if (value > (long.MaxValue - next) / 10) return -2;
                value = value * 10 + next;
            }
            return value;
        }

        private static StartRuntimeStatus StartStatus(RuntimeLaunchStatus status)
        {
            if (status == RuntimeLaunchStatus.Expired) return StartRuntimeStatus.Expired;
            if (status == RuntimeLaunchStatus.Cancelled) return StartRuntimeStatus.Cancelled;
            return StartRuntimeStatus.Failed;
        }

        private static ScriptActivateStatus ReplyFailure(ChannelReplyStatus status)
        {
            if (status == ChannelReplyStatus.Expired) return ScriptActivateStatus.Expired;
            if (status == ChannelReplyStatus.Cancelled) return ScriptActivateStatus.Cancelled;
            if (status == ChannelReplyStatus.Disconnected) return ScriptActivateStatus.Disconnected;
            return ScriptActivateStatus.Failed;
        }

        private static ScriptEndStatus EndStatusOf(ChannelReplyStatus status)
        {
            if (status == ChannelReplyStatus.Expired) return ScriptEndStatus.Expired;
            if (status == ChannelReplyStatus.Cancelled) return ScriptEndStatus.Cancelled;
            if (status == ChannelReplyStatus.Disconnected) return ScriptEndStatus.RuntimeGone;
            return ScriptEndStatus.ReleaseOwed;
        }

        //◆ the runtime's Refused answer keeps its RefusalExplanation in the visible message, so the runner
        //◆  can see why; None adds nothing.
        private static string RefusedMessage(RefusalExplanation refusal)
        {
            return refusal == RefusalExplanation.None ? "the runtime refused the activation" : "the runtime refused the activation (" + refusal + ")";
        }

        private static string ReplyMessage(ChannelReplyStatus status)
        {
            switch (status)
            {
                case ChannelReplyStatus.Undelivered: return "Undelivered: the outcome is unknown and is not asked again";
                case ChannelReplyStatus.OverBound: return "refused before dispatch (OverBound)";
                case ChannelReplyStatus.Expired: return "the channel exchange expired; the outcome is unknown";
                case ChannelReplyStatus.Cancelled: return "the channel exchange was cancelled; the outcome is unknown";
                default: return "the channel is disconnected; the outcome is unknown";
            }
        }

        private static string Names(ImmutableArray<ReleaseBlocker> blockers)
        {
            string text = "";
            for (int at = 0; at < blockers.Length; at++) text = text + (at == 0 ? "" : ", ") + Name(blockers[at]);
            return text;
        }

        private static string Name(ReleaseBlocker blocker)
        {
            switch (blocker)
            {
                case ReleaseBlocker.CaptureOwed: return "CaptureOwed";
                case ReleaseBlocker.BrowserOwed: return "BrowserOwed";
                case ReleaseBlocker.CleanupNotObserved: return "CleanupNotObserved";
                case ReleaseBlocker.WritersOwed: return "WritersOwed";
                case ReleaseBlocker.HandoffOwed: return "HandoffOwed";
                case ReleaseBlocker.RecordCloseOwed: return "RecordCloseOwed";
                case ReleaseBlocker.TerminalOwed: return "TerminalOwed";
                case ReleaseBlocker.LineFactsOwed: return "LineFactsOwed";
                case ReleaseBlocker.LineFactRefused: return "LineFactRefused";
                case ReleaseBlocker.LifecycleFault: return "LifecycleFault";
                default: return "UnknownReleaseBlocker";
            }
        }
    }
}
