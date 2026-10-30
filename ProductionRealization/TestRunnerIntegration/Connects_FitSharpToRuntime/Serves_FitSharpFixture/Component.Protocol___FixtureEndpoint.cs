// ◆ FitSharp-side translation and the end protocol: terminal report, then release confirmation; the runner gate decides
//   what a later fixture may ask.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests;
using Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Launches_PrivateRuntimeHost;

namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Serves_FitSharpFixture
{
    // [Constraint] Protocol: StartOwnedRuntime stamps one cut from its budget, calls launch.Start(script,
    //   request.Bootstrap, cut), then channel.Connect(the actual returned Binding, same cut). Only Connected answers
    //   Started; otherwise Close under that cut, preserve the known Host and primary failed/expired answer, and observe
    //   launch.Retire without killing a published host. Partial connection stays the transport's owned work. No binding
    //   is guessed from script identity. The Started launch answer's Host and Runner (the runner's exact Self the
    //   launch read and encoded into the host's arguments) are kept as this fixture's launch facts; nothing else
    //   supplies them.
    // [Constraint] Protocol: Activate: NextTestGate.TryCloseForInvocation(invocation id, the host StartOwnedRuntime
    //   launched) before the first Activate frame (a gate already closed for an earlier execution stays as it is and is
    //   named in this request). A runtime answer of Uncertain, Unavailable or Expired is re-asked with the same
    //   invocation id and request within this activation's budget, each re-ask after one IRetryPause interval and only
    //   while the cut holds and the caller has not withdrawn (both read before every ask; a withdrawal answers
    //   Cancelled); the runtime resumes its held startup. A lost or unknown reply (the client's Expired, Cancelled or
    //   Disconnected, an Undelivered reply or a malformed answer) is never re-asked. An answer that names a binding
    //   refines the gate (CloseFor), except a PredecessorUnsettled answer: it never refines or replaces the gate,
    //   whatever binding it carries, so the earlier, unsettled predecessor stays held (a binding it names for this
    //   invocation's own retry was already put into the gate by the answer that first named it) and the exit below
    //   takes the no-binding course. Only Activated or Existing lets setup or test activity begin; every other outcome
    //   fails the test visibly, and cleanup never turns it into a successful activation. Activate is asked once per
    //   fixture: a later Activate answers Failed and does nothing else, so an activation that succeeded is never
    //   retired because a duplicate was refused.
    // [Constraint] Protocol: Lost-activation hold (REQ-017). An Activate for which a frame was sent, no answer named a
    //   binding, and an older predecessor was held when it began, and whose last exchange was not a decoded answer (a
    //   lost or unknown reply, an Undelivered reply, a malformed answer, a Timeout reply, or an activated answer naming
    //   nothing, which is no valid answer) leaves that older predecessor held and records the invocation in
    //   NextTestGate: a newer invocation may have started that no answer named. A lost re-ask after a decoded
    //   Uncertain, Unavailable or Expired answer without a binding is such a last exchange and records. While it is
    //   recorded, any other invocation's Activate sends no Activate frame and answers PredecessorUnsettled naming the
    //   lost reply; the bounded cleanup of the unknown activation (Retire frame, Close, launch Retire) and of the
    //   refused fixture still run. A known PredecessorUnsettled, any decoded Refused, Failed or Cancelled answer, a
    //   decoded Uncertain, Unavailable or Expired answer without a binding that lasts until the budget ends or a
    //   withdrawal (the runtime answers those before any acquisition began), a reply refused before dispatch
    //   (OverBound, even on a re-ask after such a decoded answer), a local refusal and an activation that began on an
    //   open gate record nothing, and a known successful activation with its real release advances as usual. Recovery
    //   limit: the record is cleared only by a later Activate for that same invocation id whose answer names its
    //   binding; the older predecessor's release, time and other invocations do not clear it. If that outcome cannot be
    //   learned with the supported operations, the runner process stays blocked: there is no automatic recovery within
    //   the runner.
    // [Constraint] Protocol: the Activate frame's fields. Runner is the Started launch answer's Runner, never read
    //   again or replaced. DurationOverride and SoftMaximumOverride: null is not overridden; otherwise one or more
    //   invariant decimal digits (whole seconds for the duration, a count for the soft maximum), parsed here and never
    //   clamped (the runtime judges the range). Any other text answers Failed naming the field before the gate changes
    //   or any Activate or End frame is sent, and so does a payload that cannot be encoded within the frame bound; the
    //   startup-failure exit then runs. An Undelivered reply or a malformed answer keeps the activation unknown: it
    //   answers Failed, is never retried and never acknowledged, and the gate stays closed (by invocation id unless an
    //   earlier answer named the binding). A reply refused before dispatch (OverBound) answers Failed. A Timeout reply
    //   (the execution deadline answered first) answers Failed. A runtime Refused answers Refused and names its
    //   RefusalExplanation in the message.
    // [Constraint] Protocol: Activation acknowledgement, the producer rule. Each Activate frame names the predecessor
    //   as the gate held it before this fixture's TryCloseForInvocation: Standing None with ActivationAcknowledged
    //   false when the gate was open (never this fixture's own invocation), otherwise the earlier predecessor it held,
    //   with its latch unchanged, true or false. When this fixture answers ScriptActivateStatus.Activated for its exact
    //   invocation (the runtime answered Activated or Existing naming the binding, including a successful retry after
    //   Uncertain, Unavailable, Expired or a lost reply), it calls NextTestGate.RecordActivationAcknowledged(that
    //   binding) before answering. A binding learned from Failed, Refused, Uncertain, Expired or the startup-failure
    //   delivery exit is never acknowledgement, and no other path sets it.
    // [Constraint] Protocol: Startup-failure delivery exit. It runs after the first Activate of a fixture whose
    //   StartOwnedRuntime answered Started whenever that Activate does not answer Activated (Failed, including a
    //   malformed override or a payload that cannot be encoded, Refused, Expired, Cancelled, Disconnected or
    //   PredecessorUnsettled), so a failed first activation never leaves the connection and host owned. When an answer
    //   named a binding, one bounded exit runs within ReleaseBudget over this fixture's own channel
    //   (IChannelClient.Send): the same end course as EndExecution (End once, then AwaitRelease, asked again only after
    //   a decoded Owed). Released opens the gate for that exact binding (OpenAfterRelease); the test still fails. Any
    //   other exit, or the budget's end: a Retire frame (ChannelFrameKind.Retire) tells the runtime the runner will not
    //   ask for release (the runtime records the channel loss, so delivery becomes Undeliverable and its own ending
    //   proceeds), and the gate stays closed. With no answer that named a binding (the channel failed first, the reply
    //   was Undelivered, or the activation was refused locally before any frame), or when the answer was
    //   PredecessorUnsettled whatever it carried, only the Retire frame is attempted and the gate stays as it was
    //   (closed by invocation id once the Activate frame was reachable, untouched by a local refusal). This fixture
    //   never kills, stops or relaunches the host; it holds only Start (IRuntimeLaunch) and Send (IChannelClient), and
    //   the host settles and exits through its own lifecycle. A predecessor the runtime can never settle remains the
    //   operator's exact recovery (design 6.8, section 14).
    // [Constraint] Protocol: Execute, after Activated: FitSharpVocabulary.Refusal, then Translate, one Execute frame
    //   (the frame's own id) within the row's budget, and FitSharpVocabulary.Answer of the strictly decoded LineAnswer.
    //   Any answer that is not established (an Undelivered reply, a malformed or undecodable answer, the client's
    //   Expired, Cancelled or Disconnected) answers LineStatus.Unestablished with Stop; a vocabulary refusal, a line
    //   too large to encode or a reply refused before dispatch (OverBound) answers Refused with Stop; a Timeout reply
    //   answers Expired with Stop. Once any row answered Stop, every later Execute answers Refused with Stop and sends
    //   nothing, so no next line runs and no line's effect is ever sent again; the runner follows EndExecution.
    // [Constraint] Protocol: EndExecution: End exactly once, then AwaitRelease naming End's reported terminal (none
    //   when End answered Owed or Refused), within the one ReleaseBudget cut, never restamped. AwaitRelease, the
    //   idempotent release read, is asked again only after a decoded Owed answer, each time after one IRetryPause
    //   interval and only while the cut holds and the caller has not withdrawn (both read before every request), so
    //   no request follows the budget's end. Released opens the gate. Every other exit (ReleaseOwed, Expired,
    //   Cancelled, a refusal, the budget's end) first sends one Retire frame, so a runner that lives on never leaves
    //   the host owing delivery: the runtime records the channel loss and Undeliverable; the gate stays closed until
    //   ReadSettlement reads Settled. On such an exit the answer's Message names the last End or AwaitRelease blockers
    //   (for example TerminalOwed or LineFactRefused), so a held defect is visible to the runner; the blockers never
    //   change the exit. An End or AwaitRelease answered
    //   Undelivered, or with a malformed answer, keeps the release unknown: it is never asked again on that status,
    //   the exit is ReleaseOwed, and nothing reports a terminal or a release. No other answer is asked again: End is
    //   never repeated, and a reply refused before dispatch (Busy), a Timeout reply, a refusal, a lost transport or
    //   any answer that did not establish Owed ends the course with its exit. A Disconnected channel answers
    //   RuntimeGone. OutcomeKnown is true only when End reported a terminal.
    // [Constraint] Protocol: a Retire frame is one-way (IChannelClient.Send): its answer is never read as a reply.
    //   When a lapsed cut prevents its write, the following Close ends the transport, which the host reports as the
    //   same channel loss.
    // [Constraint] Protocol: Connection exit, owned here on every completed end path. EndExecution: after Released (the
    //   gate already opened by OpenAfterRelease) or after its one Retire frame, IChannelClient.Close within the same
    //   budget. The startup-failure delivery exit: after its End, AwaitRelease or Retire-frame course, Close. Close
    //   always follows AwaitRelease or the Retire frame, never precedes them, and a channel close never opens the gate
    //   or stands for a durable release. A Close answering Owed or failing never replaces the exit's primary answer or
    //   failure; the owed close stays observable by Retire. Ask the launch owner's Retire within that same exit cut as
    //   a bounded observation of its autonomous pin cleanup, not a host-exit wait. A launch Owed never replaces the
    //   primary answer or delays OpenAfterRelease; its real owner keeps progressing it.
    // [Constraint] Protocol: Retire(budget), the idempotent abandonment exit (the Entry's Dispose; not a required
    //   runner hook): stamp one cut; when neither Released nor a Retire frame was reached, send one Retire frame first;
    //   then Close and launch.Retire: Retired only when both joined; otherwise Owed, and a later Retire is a new
    //   operation with its own budget. It never opens the gate, never kills or relaunches the runtime, and is never
    //   called concurrently with another member of the same fixture (a serial owner).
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
        private bool _released;
        private bool _retireFrameReached;
        private long _frames;

        // [Constraint] The gate is the runner scope's, shared by every fixture object of this runner process; the
        //   channel, codec, launch and retry pause are this fixture's own. It arrives as this unit's opaque IRunnerGate
        //   and is recovered here as the NextTestGate UnitFactory.CreateGate made; any other IRunnerGate is refused at
        //   construction.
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

        public ScriptRowAnswer Execute(ScriptRowRequest request, CancellationToken cancellation)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            MonotonicCut cut = Stamp(request.Budget);
            if (_activated == null) return Stop(LineStatus.Refused, "no activated execution");
            if (_rowsStopped) return Stop(LineStatus.Refused, "an earlier row stopped the script; nothing was sent");
            string refusal = FitSharpVocabulary.Refusal(request);
            if (refusal != null) return Stop(LineStatus.Refused, refusal);
            AuthoredLine line = FitSharpVocabulary.Translate(request);
            string id = NextId();
            ImmutableArray<byte> payload = _codec.EncodeExecute(new ExecuteRequest(_activated, id, line));
            if (payload.IsDefault) return Stop(LineStatus.Refused, "the line cannot be encoded within the frame bound");
            ChannelReply reply = _channel.Send(new ChannelFrame(ChannelFrameKind.Execute, id, payload), cut, cancellation);
            if (reply.Status == ChannelReplyStatus.Undelivered) return Stop(LineStatus.Unestablished, "Undelivered: the line's outcome is unknown and it is not sent again");
            if (reply.Status == ChannelReplyStatus.OverBound) return Stop(LineStatus.Refused, "refused before dispatch (OverBound)");
            if (reply.Status != ChannelReplyStatus.Answered) return Stop(LineStatus.Unestablished, ReplyMessage(reply.Status));
            if (_codec.ReplyKindOf(reply.Payload) == ReplyPayloadKind.Timeout)
            {
                return _codec.DecodeTimeout(reply.Payload) == null
                    ? Stop(LineStatus.Unestablished, "malformed timeout answer")
                    : Stop(LineStatus.Expired, "the execution deadline answered this line");
            }
            LineAnswer answer = _codec.DecodeLineAnswer(reply.Payload);
            if (answer == null) return Stop(LineStatus.Unestablished, "malformed line answer");
            ScriptRowAnswer row = FitSharpVocabulary.Answer(answer);
            if (!row.ContinueScript) _rowsStopped = true;
            return row;
        }

        public ScriptEndAnswer EndExecution(ScriptEndRequest request, CancellationToken cancellation)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            MonotonicCut cut = Stamp(request.Budget);
            _rowsStopped = true;
            ScriptEndAnswer answer = _activated == null
                ? new ScriptEndAnswer(ScriptEndStatus.ReleaseOwed, default(TerminalOutcome), false, "no activated execution to end")
                : EndAndRelease(_activated, cut, cancellation);
            if (answer.Status != ScriptEndStatus.Released) SendRetireFrame(cut, cancellation);
            _channel.Close(cut, cancellation);
            _launch.Retire(cut, cancellation);
            return answer;
        }

        public ScriptRetireAnswer Retire(ScriptRetireRequest request, CancellationToken cancellation)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            MonotonicCut cut = Stamp(request.Budget);
            if (!_released) SendRetireFrame(cut, cancellation);
            ChannelCloseAnswer closed = _channel.Close(cut, cancellation);
            RuntimeLaunchRetireAnswer launch = _launch.Retire(cut, cancellation);
            return closed == ChannelCloseAnswer.Closed && launch == RuntimeLaunchRetireAnswer.Retired ? ScriptRetireAnswer.Retired : ScriptRetireAnswer.Owed;
        }

        private void StartupFailureExit(ExecutionBinding named, TimeSpan releaseBudget, CancellationToken cancellation)
        {
            MonotonicCut cut = Stamp(releaseBudget);
            ScriptEndAnswer ended = named == null ? null : EndAndRelease(named, cut, cancellation);
            if (ended == null || ended.Status != ScriptEndStatus.Released) SendRetireFrame(cut, cancellation);
            _channel.Close(cut, cancellation);
            _launch.Retire(cut, cancellation);
        }

        // [Constraint] End exactly once, then AwaitRelease for the same binding, all within the one cut (never
        //   restamped). Only a decoded Owed release answer is asked again, each re-ask after one IRetryPause interval
        //   and only while the cut holds and the caller has not withdrawn (both read before every request). Released
        //   opens the gate for exactly this binding. Every other course returns its exit without sending a Retire
        //   frame (the caller sends it).
        private ScriptEndAnswer EndAndRelease(ExecutionBinding binding, MonotonicCut cut, CancellationToken cancellation)
        {
            ImmutableArray<ReleaseBlocker> blockers = ImmutableArray<ReleaseBlocker>.Empty;
            ScriptEndAnswer before = Before(cut, cancellation, null, blockers, "End");
            if (before != null) return before;
            ImmutableArray<byte> endPayload = _codec.EncodeEnd(new EndRequest(binding, null, cut));
            ChannelReply ended = _channel.Send(new ChannelFrame(ChannelFrameKind.End, NextId(), endPayload), cut, cancellation);
            if (ended.Status != ChannelReplyStatus.Answered) return Exit(EndStatusOf(ended.Status), null, blockers, ReplyMessage(ended.Status));
            if (_codec.ReplyKindOf(ended.Payload) == ReplyPayloadKind.Timeout)
                return Exit(ScriptEndStatus.ReleaseOwed, null, blockers, "the execution deadline answered End; the release is unknown");
            EndAnswer end = _codec.DecodeEndAnswer(ended.Payload);
            if (end == null) return Exit(ScriptEndStatus.ReleaseOwed, null, blockers, "malformed End answer; the release is unknown");
            if (!end.Blockers.IsDefault) blockers = end.Blockers;
            if (end.Status == EndStatus.Expired) return Exit(ScriptEndStatus.Expired, null, blockers, "the runtime's End expired");
            if (end.Status == EndStatus.Cancelled) return Exit(ScriptEndStatus.Cancelled, null, blockers, "the runtime's End was cancelled");
            TerminalSnapshot terminal = end.Status == EndStatus.TerminalReported ? end.Terminal : null;
            string terminalIdentity = terminal == null ? null : terminal.Identity;
            if (terminal != null) _gate.RecordReportedTerminal(binding, terminalIdentity);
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

        // [Constraint] null while the cut holds and the caller has not withdrawn; otherwise the exit for that, so no
        //   request is sent after the budget's end.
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

        // [Constraint] -1 for null (not overridden); the value of one or more invariant decimal digits; -2 for any
        //   other text or a value beyond Int64.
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

        // [Constraint] the runtime's Refused answer keeps its RefusalExplanation in the visible message, so the runner
        //   can see why; None adds nothing.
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
                case ReleaseBlocker.AuthorityOwed: return "AuthorityOwed";
                case ReleaseBlocker.TerminalOwed: return "TerminalOwed";
                case ReleaseBlocker.LineFactsOwed: return "LineFactsOwed";
                case ReleaseBlocker.LineFactRefused: return "LineFactRefused";
                case ReleaseBlocker.LifecycleFault: return "LifecycleFault";
                default: return "UnknownReleaseBlocker";
            }
        }
    }
}
