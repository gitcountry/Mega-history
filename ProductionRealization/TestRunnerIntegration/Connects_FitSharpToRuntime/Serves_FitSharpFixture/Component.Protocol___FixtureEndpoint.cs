//◆ Scope: Translates fixture calls and confirms release before next-test admission.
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
        private TimeSpan? _loginStepTimeout;
        private RowStopOrigin _rowStop;
        private ScriptRowStatus _stoppingStatus;
        private long _rowCalls;
        private long _stoppingCall;
        private bool _rowsEnded;
        //◆ Invariant:    EndRequest.SupportedCompletionFailed keeps any supported completion failure this endpoint
        //◆               observed. A later passing row cannot clear it.
        private bool _supportedCompletionFailed;
        private bool _released;
        private bool _retireFrameReached;
        private long _frames;

        private enum RowStopOrigin { None, Endpoint, Entry }

        public string EntryRowStopMessage => _rowStop == RowStopOrigin.Entry
            ? "Mega row refused: an earlier row was refused, so the script stopped; nothing was sent." : null;

        //◆ Scope:
        //◆   Covers:     This fixture's channel, codec, launch and retry pause.
        //◆   Excludes:   Ownership of the gate shared by all fixtures in the runner scope.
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

        //◆ Duty:
        //◆   Actor:      Fixture endpoint.
        //◆   Do:         Stamp one start cut. Launch and connect with the returned binding under that cut. Report
        //◆               Started only for Connected. On failure preserve the primary answer and any known Host, then
        //◆               close the channel and observe passive launch retirement.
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

        //◆ Duty:
        //◆   Actor:      Fixture endpoint.
        //◆   Do:         Activate once. Validate overrides and the payload bound before gate mutation or dispatch. Keep
        //◆               null overrides absent and use the launched Runner unchanged. Capture the predecessor before
        //◆               closing admission.
        //◆ BoundInference:
        //◆   From:       A decoded Activated or Existing answer with a named binding.
        //◆   Warrants:   Acknowledge that activation and allow test work. An unsuccessful activation takes startup
        //◆               cleanup after any allowed retries. PredecessorUnsettled preserves the older gate.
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

        //◆ Duty:
        //◆   When:       A decoded activation answer is Uncertain, Unavailable, Expired or
        //◆               PredecessorWriterBusy.
        //◆   Actor:      Fixture endpoint.
        //◆   Do:         Pause and re-ask the same activation only while the original cut and token allow it. Lost,
        //◆               malformed, Undelivered and refused replies are never retried, and PredecessorUnsettled
        //◆               refuses at once.
        //◆ Duty:
        //◆   When:       With an older predecessor held, the last exchange of a sent Activate is unknown and names no
        //◆               binding.
        //◆   Actor:      Fixture endpoint.
        //◆   Do:         Hold the lost invocation. A deadline notice, lost or malformed answer, Undelivered or a
        //◆               success with no binding can leave this unknown. A decided reply, exhausted decoded
        //◆               uncertainty, undispatched OverBound, local refusal or an open predecessor gate does not create
        //◆               the hold.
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
                    //◆ Precondition: Decide this reply before any supplied binding reaches the gate, and
                    //◆               fail closed on any shape the contract does not permit for a wait.
                    //◇ JustifyNonobviousChoice:
                    //◇   Choice:     Mark this exchange decided.
                    //◇   Because:    A known busy reply is then never counted as a lost activation, while a
                    //◇               later transport loss keeps its own uncertainty handling.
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
                        _loginStepTimeout = request.LoginStepTimeout;
                        _activated = named;
                        _gate.RecordActivationAcknowledged(named);
                        return new ScriptActivateAnswer(ScriptActivateStatus.Activated, named.ExecutionId, null);
                    }
                    if (answer.Status == RunActivationStatus.Uncertain || answer.Status == RunActivationStatus.Unavailable || answer.Status == RunActivationStatus.Expired)
                    {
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

        //◆ Precondition: An acknowledged activation and an unstopped row path.
        //◆ Duty:
        //◆   Actor:      Fixture endpoint.
        //◆   Do:         Validate vocabulary before translating. Use one frame under the row budget and decode the
        //◆               answer strictly. Malformed, lost or Undelivered is Unestablished and Stop. Local or OverBound
        //◆               refusal is Refused and Stop. A valid deadline notice is Expired and Stop. After Stop refuse
        //◆               later rows locally without replay.
        //◆ Invariant:    Only the company login spelling takes a bounded multi-frame course. Other rows use the
        //◆               single-line path.
        public ScriptRowAnswer Execute(ScriptRowRequest request, CancellationToken cancellation)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            if (_activated == null && _rowStop != RowStopOrigin.Entry)
                return Stop(LineStatus.Refused, "no activated execution");
            long call = CountRowCall();
            int? sourceRow = request.HasSourceRow ? (int?)request.Row : null;
            if (_rowStop != RowStopOrigin.None || _rowsEnded)
                return new ScriptRowAnswer(ScriptRowStatus.Refused, false, RefusalAfterStop(call, sourceRow));
            string refusal = FitSharpVocabulary.Refusal(request);
            ScriptRowAnswer answer;
            if (refusal != null) answer = Stop(LineStatus.Refused, refusal);
            else if (CompanyRowVocabulary.IsLoginCourse(request)) answer = ExecuteLoginCourse(request, cancellation);
            else
            {
                MonotonicCut cut = Stamp(request.Budget);
                answer = SendLine(FitSharpVocabulary.Translate(request), cut, cancellation);
            }
            if (_rowStop == RowStopOrigin.None) return answer;
            _stoppingCall = call;
            return new ScriptRowAnswer(answer.Status, answer.ContinueScript, WithRowCall(answer.Message, call, sourceRow),
                answer.ObservedValue);
        }

        public string RejectEntryRow(string message, int? sourceRow)
        {
            long call = CountRowCall();
            if (_rowStop == RowStopOrigin.Entry)
                return RefusalAfterStop(call, sourceRow);
            if (_activated != null && (_rowStop != RowStopOrigin.None || _rowsEnded))
                return RefusalAfterStop(call, sourceRow, message);
            _rowStop = RowStopOrigin.Entry;
            _stoppingStatus = ScriptRowStatus.Refused;
            _stoppingCall = call;
            return WithRowCall(message, call, sourceRow);
        }

        private long CountRowCall() => _activated != null && !_rowsEnded ? ++_rowCalls : 0;

        private string RefusalAfterStop(long call, int? sourceRow, string message = null)
        {
            message = message ?? EntryRowStopMessage ?? "Refused: an earlier row stopped the script; nothing was sent";
            if (call == 0 || _stoppingCall == 0) return message;
            return message + "; call #" + Decimal(call) + " stopped by call #" + Decimal(_stoppingCall)
                + " (" + _stoppingStatus + ")" + SourceRow(sourceRow);
        }

        private static string WithRowCall(string message, long call, int? sourceRow) => call == 0 ? message
            : message + "; call #" + Decimal(call) + SourceRow(sourceRow);

        private static string SourceRow(int? sourceRow) => sourceRow.HasValue && sourceRow.Value >= 0
            ? "; source row " + Decimal(sourceRow.Value) : "";

        //◆ Duty:
        //◆   Actor:      Fixture endpoint.
        //◆   Do:         Send the fixed login steps with a fresh cut from the row budget for each frame and leave each
        //◆               step's operation timeout unchanged. Check the cut and cancellation before each dispatch. Stop
        //◆               at the first non-Passed result, name that step and force continuation false if the result
        //◆               still permitted it.
        //◆ Scope:
        //◆   Covers:     Sequencing the fixed login steps and preserving their typed answers.
        //◆   Excludes:   A shared cut across the whole course or a synthetic setting/reset or cleanup effect. The
        //◆               vocabulary owns the toolbar wait's fixed operation timeout.
        private ScriptRowAnswer ExecuteLoginCourse(ScriptRowRequest request, CancellationToken cancellation)
        {
            ImmutableArray<LoginCourseStep> steps = CompanyRowVocabulary.TranslateLoginCourse(request, _loginStepTimeout);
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
                RememberStop(result.Status);
                result = new ScriptRowAnswer(result.Status, false, result.Message, result.ObservedValue);
            }
            return result;
        }

        //◆ Invariant:    Passed is unchanged. Otherwise prefix the message with this step's fixed label.
        private static ScriptRowAnswer NameStep(ScriptRowAnswer answer, string label)
        {
            if (answer.Passed) return answer;
            return new ScriptRowAnswer(answer.Status, answer.ContinueScript, label + ": " + answer.Message, answer.ObservedValue);
        }

        //◆ Duty:
        //◆   When:       Before dispatching an ordinary line or a login step.
        //◆   Actor:      Fixture endpoint.
        //◆   Do:         Check the cut and caller token. Answer Expired or Cancelled without sending if either ended.
        //◆               Do not mark that as a supported-completion failure.
        //◆ BoundInference:
        //◆   From:       A supported operation with no established completion.
        //◆   Warrants:   Report that failure on End. A typed deadline or withdrawal carries its own cause and does
        //◆               not set this witness.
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
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Remember decoded FailedContinue, FailedStop and Unestablished at the fixture.
            //◇   Because:    The runtime may have refused admission before creating a fact, or its accepted result
            //◇               append may not yet be durable.
            if (row.Status == ScriptRowStatus.FailedContinue || row.Status == ScriptRowStatus.FailedStop
                || row.Status == ScriptRowStatus.Unestablished)
                _supportedCompletionFailed = true;
            //◆ Duty:
            //◆   When:       RequireVisibleWithin returns a non-Passed answer that would allow continuation.
            //◆   Actor:      Fixture endpoint.
            //◆   Do:         Stop later rows at the shared latch while preserving the answer's Status, Message and
            //◆               ObservedValue.
            if (row.ContinueScript && row.Status != ScriptRowStatus.Passed
                && FitSharpVocabulary.IsRequireVisibleCommand(line.Command))
                row = new ScriptRowAnswer(row.Status, false, row.Message, row.ObservedValue);
            if (!row.ContinueScript) RememberStop(row.Status);
            return row;
        }

        //◆ Duty:
        //◆   Actor:      Fixture endpoint.
        //◆   Do:         Send End once under the release cut. Return a decoded Expired or Cancelled with any terminal
        //◆               it carries. Otherwise ask AwaitRelease with End's observed terminal ID or null. Pause and
        //◆               retry only decoded Owed under the same cut. On Released close the channel and return, with
        //◆               the notice "Browser cleanup pending at release" when the answer says so. On non-release send
        //◆               Retire, close and observe launch retirement, and keep the primary answer and visible blockers.
        //◆ BoundInference:
        //◆   From:       An observed End terminal and a separate release answer.
        //◆   Warrants:   End's terminal alone establishes OutcomeKnown. A later failed release reply leaves that
        //◆               terminal intact. Only confirmed release can open the exact held gate. Disconnect reports
        //◆               RuntimeGone. Unknown, Undelivered and malformed replies establish no new terminal or release.
        //◆ Duty:
        //◆   When:       Released with known Succeeded after the fixture stopped rows.
        //◆   Actor:      Fixture endpoint.
        //◆   Do:         Disclose the fixture stop separately, ahead of any release notice.
        public ScriptEndAnswer EndExecution(ScriptEndRequest request, CancellationToken cancellation)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            MonotonicCut cut = Stamp(request.Budget);
            bool stoppedBeforeEnd = _rowStop != RowStopOrigin.None || _rowsEnded;
            _rowsEnded = true;
            ScriptEndAnswer answer = _activated == null
                ? new ScriptEndAnswer(ScriptEndStatus.ReleaseOwed, default(TerminalOutcome), false, "no activated execution to end")
                : EndAndRelease(_activated, cut, cancellation);
            bool released = answer.Status == ScriptEndStatus.Released;
            if (!released) SendRetireFrame(cut, cancellation);
            _channel.Close(cut, cancellation);
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Leave launch retirement unobserved after this activation's confirmed release.
            //◇   Because:    The host's exit cannot change Released or the gate it opened, and the launch keeps
            //◇               passive exact-pin release after Started. A later Retire leaves it unobserved too.
            if (!released) _launch.Retire(cut, cancellation);
            if (stoppedBeforeEnd && released
                && answer.OutcomeKnown && answer.Outcome == TerminalOutcome.Succeeded)
            {
                string stopped = _rowStop == RowStopOrigin.Entry ? "entry refused an authored row before dispatch" : "fixture rows stopped before End";
                return new ScriptEndAnswer(answer.Status, answer.Outcome, answer.OutcomeKnown,
                    answer.Message == null ? stopped : stopped + "; " + answer.Message);
            }
            return answer;
        }

        //◆ Duty:
        //◆   Actor:      Fixture endpoint.
        //◆   Do:         Use a new cut for serial abandonment. Send Retire only if neither release nor a prior Retire
        //◆               was reached. Observe the channel join under that cut. When this fixture's acknowledged
        //◆               activation was confirmed released, leave launch retirement unobserved and return Released
        //◆               if the channel joined. Otherwise observe the launch join too. Return Owed unless every
        //◆               observed join completed. Leave the gate unchanged.
        public ScriptRetireAnswer Retire(ScriptRetireRequest request, CancellationToken cancellation)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            MonotonicCut cut = Stamp(request.Budget);
            if (!_released) SendRetireFrame(cut, cancellation);
            ChannelCloseAnswer closed = _channel.Close(cut, cancellation);
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Require the acknowledged activation as well as confirmed release.
            //◇   Because:    Startup-failure cleanup can confirm release while no activation was acknowledged.
            if (_released && _activated != null)
                return closed == ChannelCloseAnswer.Closed ? ScriptRetireAnswer.Released : ScriptRetireAnswer.Owed;
            RuntimeLaunchRetireAnswer launch = _launch.Retire(cut, cancellation);
            return closed == ChannelCloseAnswer.Closed && launch == RuntimeLaunchRetireAnswer.Retired ? ScriptRetireAnswer.Retired : ScriptRetireAnswer.Owed;
        }

        //◆ Duty:
        //◆   When:       First activation failed after connecting to the launched host.
        //◆   Actor:      Fixture endpoint.
        //◆   Do:         For a known own binding attempt End and AwaitRelease under ReleaseBudget. Otherwise, or if
        //◆               release remains unconfirmed, send Retire. Then close the connection and observe launch
        //◆               retirement. Keep the primary activation failure.
        //◆ BoundInference:
        //◆   From:       Retire on the startup exit.
        //◆   Warrants:   Delivery is abandoned. Later Retire observes cleanup under a fresh cut without another frame.
        //◆               This grants no authority to kill, stop or relaunch the host.
        //◆   LeavesOpen: Whether release was established.
        private void StartupFailureExit(ExecutionBinding named, TimeSpan releaseBudget, CancellationToken cancellation)
        {
            MonotonicCut cut = Stamp(releaseBudget);
            ScriptEndAnswer ended = named == null ? null : EndAndRelease(named, cut, cancellation);
            if (ended == null || ended.Status != ScriptEndStatus.Released) SendRetireFrame(cut, cancellation);
            _channel.Close(cut, cancellation);
            _launch.Retire(cut, cancellation);
        }

        //◆ Scope:
        //◆   Covers:     End and AwaitRelease for this binding under one cut.
        //◆   Excludes:   Sending the Retire frame. The caller owns that exit.
        //◆ Invariant:    A Timeout tag names this exchange's deadline only when its own body decodes, as on a line.
        //◆               An undecodable timeout body reaches the branch that already classifies a malformed answer,
        //◆               so it fabricates no deadline, establishes no release, and keeps any terminal End reported.
        private ScriptEndAnswer EndAndRelease(ExecutionBinding binding, MonotonicCut cut, CancellationToken cancellation)
        {
            ImmutableArray<ReleaseBlocker> blockers = ImmutableArray<ReleaseBlocker>.Empty;
            ScriptEndAnswer before = Before(cut, cancellation, null, blockers, "End");
            if (before != null) return before;
            ImmutableArray<byte> endPayload = _codec.EncodeEnd(new EndRequest(binding, null, cut,
                _supportedCompletionFailed));
            ChannelReply ended = _channel.Send(new ChannelFrame(ChannelFrameKind.End, NextId(), endPayload), cut, cancellation);
            if (ended.Status != ChannelReplyStatus.Answered) return Exit(EndStatusOf(ended.Status), null, blockers, ReplyMessage(ended.Status));
            if (_codec.ReplyKindOf(ended.Payload) == ReplyPayloadKind.Timeout
                && _codec.DecodeTimeout(ended.Payload) != null)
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
                if (_codec.ReplyKindOf(reply.Payload) == ReplyPayloadKind.Timeout
                    && _codec.DecodeTimeout(reply.Payload) != null)
                    return Exit(ScriptEndStatus.ReleaseOwed, terminal, blockers, "the execution deadline answered AwaitRelease; the release is unknown");
                ReleaseAnswer answer = _codec.DecodeReleaseAnswer(reply.Payload);
                if (answer == null) return Exit(ScriptEndStatus.ReleaseOwed, terminal, blockers, "malformed AwaitRelease answer; the release is unknown");
                if (!answer.Blockers.IsDefault && answer.Blockers.Length > 0) blockers = answer.Blockers;
                if (answer.Status == ReleaseStatus.Released)
                {
                    _gate.OpenAfterRelease(binding);
                    _released = true;
                    return Exit(ScriptEndStatus.Released, terminal, ImmutableArray<ReleaseBlocker>.Empty,
                        answer.BrowserCleanupPending ? "Browser cleanup pending at release" : null);
                }
                if (answer.Status == ReleaseStatus.Owed) continue;
                if (answer.Status == ReleaseStatus.Expired) return Exit(ScriptEndStatus.Expired, terminal, blockers, "the runtime's AwaitRelease expired");
                if (answer.Status == ReleaseStatus.Cancelled) return Exit(ScriptEndStatus.Cancelled, terminal, blockers, "the runtime's AwaitRelease was cancelled");
                return Exit(ScriptEndStatus.ReleaseOwed, terminal, blockers, "the runtime refused the release");
            }
        }

        //◆ BoundInference:
        //◆   From:       Before returning null.
        //◆   Warrants:   The cut still holds and the caller has not withdrawn. Otherwise return the corresponding exit
        //◆               before dispatch.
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
            ScriptRowAnswer answer = FitSharpVocabulary.Answer(new LineAnswer(status, message, ContinuationKind.Stop,
                null, TerminalPersistence.NotApplicable));
            RememberStop(answer.Status);
            return answer;
        }

        private void RememberStop(ScriptRowStatus status)
        {
            if (_rowStop != RowStopOrigin.None) return;
            _rowStop = RowStopOrigin.Endpoint;
            _stoppingStatus = status;
        }

        //◆ Duty:
        //◆   Actor:      Fixture endpoint.
        //◆   Do:         Stop the row and retain its supported-completion failure without changing its status. Even a
        //◆               transport refusal can leave a supported operation without established completion.
        private ScriptRowAnswer StopAsCompletionFailure(LineStatus status, string message)
        {
            _supportedCompletionFailed = true;
            return Stop(status, message);
        }

        private MonotonicCut Stamp(TimeSpan budget)
        {
            return new MonotonicCut(_time.GetTimestamp(), budget);
        }

        private string NextId() => "f" + Decimal(++_frames);

        private static string Decimal(long value)
        {
            char[] digits = new char[20];
            int at = digits.Length;
            do
            {
                digits[--at] = (char)('0' + (int)(value % 10));
                value /= 10;
            }
            while (value > 0);
            return new string(digits, at, digits.Length - at);
        }

        //◆ BoundInference:
        //◆   From:       Count's sentinel values.
        //◆   Warrants:   -1 means an absent override. -2 means malformed text or overflow beyond Int64. Nonempty ASCII
        //◆               decimal digits within range yield their value.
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
