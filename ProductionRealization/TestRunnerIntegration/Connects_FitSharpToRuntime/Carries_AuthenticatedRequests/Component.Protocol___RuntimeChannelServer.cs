// ◆ Host side: starts serving over the authenticated transport, stamps one MonotonicCut per received request from its
//   receipt and the agreed exchange budget, decodes it through the payload codec, dispatches it to run control, and
//   supplies itself as the stop contract.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Observes_HostMachine;

namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests
{
    // [Constraint] Protocol: StartServing, once: stamp one cut from the exchange budget, then Accept(endpoint, the
    //   request's ExpectedPeer and AuthenticationDigest, that cut, the caller's token). Done:
    //   IRunnerConnection.Start(onRequest, onLoss); Started alone answers Serving. Failed/Stopped answers Unavailable
    //   and closes OutstandingRequests, retaining partial work for retirement. A first Accept Refused answers Refused,
    //   any other Accept failure Unavailable; both close admission and retain any transport cleanup. No request
    //   dispatch occurs before successful connection startup. A second StartServing answers Refused without closing an
    //   already healthy serving connection. Failure is not a fabricated runner-loss/process-death observation. The
    //   transport alone authenticates (exact peer and credential); this Protocol never re-checks either.
    // [Constraint] Protocol: onRequest(frame, receiptTimestamp), on the connection's dispatch: stamp this request's one
    //   cut from that receipt timestamp and the exchange budget (never restamped; a request is dispatched once), call
    //   IRunControl for the frame's kind (Activate supplies this server as IScriptStop), then
    //   OutstandingRequests.TryAnswerFirst(id, reply, that cut), and when it answers First,
    //   IRunnerConnection.NotifyReplyQueued() outside the State's gate. Every reply is Answered with the codec's
    //   Result payload of the request's own answer type. When the codec answers no payload (the answer would exceed
    //   the maxFrameBytes ceiling), the reply is OverBound with a missing payload, distinct from a Busy refusal's empty
    //   one: the dispatched answer is not delivered and nothing is truncated or made up in its place.
    // [Constraint] Protocol: decoding, through IPayloadCodec. An Activate payload decodes into RunActivationRequest
    //   with its Predecessor field for field, ActivationAcknowledged unchanged (true stays true, false stays false). A
    //   payload missing a required field, that one included, or truncated before it is malformed: it is answered
    //   RunActivationStatus.Refused with RefusalExplanation.Invalid, never dispatched to IRunControl and never decoded
    //   with a defaulted false. An Execute payload decodes into ExecuteRequest and its typed AuthoredLine field for
    //   field. A payload missing a required field (Intent, WaitIntent and OperationTimeout, present or null, included)
    //   or truncated before it is malformed: it is answered LineStatus.Refused with Continuation Stop, no terminal and
    //   NotApplicable, never dispatched to IRunControl and never decoded with a defaulted value. A malformed End is
    //   answered EndStatus.Refused (ReleaseOwed, no blockers) and a malformed AwaitRelease ReleaseStatus.Refused, each
    //   undispatched. An Observe frame has no version-1 payload: it is answered with an empty payload, undispatched.
    // [Constraint] Protocol: AnswerTimeout(request): stamp one cut now from the exchange budget and
    //   TryAnswerFirst(request id, the timeout reply, that cut): First answers Enqueued after
    //   IRunnerConnection.NotifyReplyQueued() (outside the State's gate); AlreadyAnswered or
    //   NoOutstanding answer NoOutstanding; ChannelGone answers ChannelGone. It never waits for the blocked dispatch or
    //   for storage, so a timeout still answers while dispatch is blocked; the first answer wins and a later one is
    //   dropped. The timeout reply is Answered with the codec's Timeout payload of the request's TimeoutNotice, or
    //   OverBound with a missing payload when the codec answers none.
    // [Constraint] Protocol: a Retire frame from the authenticated peer, or a definitive loss of its channel (onLoss:
    //   transport loss, failed write or peer overrun), is reported once to IRunControl.ObserveBoundary(Runner,
    //   Disconnected) with its observation time (IHostObservation.ReadClock), the invocation id of the Activate frame
    //   this server relayed (known before any reply) and the binding a reply named, if any: the channel is known
    //   closed, so terminal delivery becomes Undeliverable. The controller latches it at once without its lifecycle
    //   attempt slot and answers Recorded, so one report suffices; OutstandingRequests is then closed. A request that
    //   merely timed out, or silence, is not reported as a loss and is never Delivered. When ReadClock answers null
    //   (no reading was established), the report's Observed is null: no time, zero, endpoint or budget is made up.
    // [Constraint] Protocol: Retire(budget): stamps one cut for this call; while the authenticated peer is still
    //   connected it answers Owed and closes nothing (an established answer may still be served to it, REQ-034). This
    //   healthy-serving rule does not strand failed initial setup: OutstandingRequests.IsClosed establishes either a
    //   reported peer end or failed serving setup, never mere silence. With that actual closure,
    //   IRunControl.Retire(cut) is asked, then IRunnerConnection.Stop(cut): Retired only when the controller answered
    //   Retired and the connection joined, so the entry may let the process exit; otherwise Owed, and the entry asks
    //   again with a new budget (a new operation, never this call's cut extended). The server decides nothing about the
    //   run: quiescence is the controller's answer, process exit the entry's.
    internal sealed class RuntimeChannelServer : IScriptServer, IScriptStop
    {
        private readonly IRunControl _run;
        private readonly IHostObservation _observation;
        private readonly ITransport _transport;
        private readonly OutstandingRequests _requests;
        private readonly IRunnerConnection _connection;
        private readonly IPayloadCodec _codec;
        private readonly ServingStanding _standing = new ServingStanding();
        private readonly string _endpoint;
        private readonly TimeSpan _exchangeBudget;
        private readonly TimeProvider _time;

        internal RuntimeChannelServer(IRunControl run, IHostObservation observation, ITransport transport, OutstandingRequests requests, IRunnerConnection connection, IPayloadCodec codec, string endpoint, TimeSpan exchangeBudget, TimeProvider time)
        {
            _run = run;
            _observation = observation;
            _transport = transport;
            _requests = requests;
            _connection = connection;
            _codec = codec;
            _endpoint = endpoint;
            _exchangeBudget = exchangeBudget;
            _time = time;
        }

        public ServeAnswer StartServing(ServeRequest request, CancellationToken cancellation)
        {
            if (!_standing.TryBegin(request == null ? null : request.ExpectedPeer)) return ServeAnswer.Refused;
            var cut = new MonotonicCut(_time.GetTimestamp(), _exchangeBudget);
            TransportOutcome accepted = _transport.Accept(_endpoint, request == null ? null : request.ExpectedPeer, request == null ? null : request.AuthenticationDigest, cut, cancellation);
            if (accepted.Status != TransportStatus.Done)
            {
                _requests.Close();
                return accepted.Status == TransportStatus.Refused ? ServeAnswer.Refused : ServeAnswer.Unavailable;
            }
            if (_connection.Start(OnRequest, OnLoss) == ConnectionStart.Started) return ServeAnswer.Serving;
            _requests.Close();
            return ServeAnswer.Unavailable;
        }

        public ServeRetireAnswer Retire(ServeRetireRequest request, CancellationToken cancellation)
        {
            var cut = new MonotonicCut(_time.GetTimestamp(), request.Budget);
            if (!_requests.IsClosed) return ServeRetireAnswer.Owed;
            RunRetireAnswer retired = _run.Retire(new RunRetireRequest(cut), cancellation);
            ConnectionStop stopped = _connection.Stop(cut, cancellation);
            return retired.Status == RunRetireStatus.Retired && stopped.Joined ? ServeRetireAnswer.Retired : ServeRetireAnswer.Owed;
        }

        public ScriptStopAnswer AnswerTimeout(ScriptStopRequest request)
        {
            var cut = new MonotonicCut(_time.GetTimestamp(), _exchangeBudget);
            ChannelReply reply = Reply(request.RequestId, _codec.EncodeTimeout(request.Notice));
            AnswerAdmission admitted = _requests.TryAnswerFirst(request.RequestId, reply, cut);
            if (admitted == AnswerAdmission.First)
            {
                _connection.NotifyReplyQueued();
                return ScriptStopAnswer.Enqueued;
            }
            return admitted == AnswerAdmission.ChannelGone ? ScriptStopAnswer.ChannelGone : ScriptStopAnswer.NoOutstanding;
        }

        private void OnRequest(ChannelFrame frame, long receiptTimestamp)
        {
            var cut = new MonotonicCut(receiptTimestamp, _exchangeBudget);
            ChannelReply reply = Reply(frame.RequestId, Answer(frame, cut));
            if (_requests.TryAnswerFirst(frame.RequestId, reply, cut) == AnswerAdmission.First) _connection.NotifyReplyQueued();
        }

        private static ChannelReply Reply(string requestId, ImmutableArray<byte> payload)
        {
            return new ChannelReply(payload.IsDefault ? ChannelReplyStatus.OverBound : ChannelReplyStatus.Answered, requestId, payload);
        }

        private ImmutableArray<byte> Answer(ChannelFrame frame, MonotonicCut cut)
        {
            switch (frame.Kind)
            {
                case ChannelFrameKind.Activate:
                    RunActivationRequest activation = _codec.DecodeActivate(frame.Payload, cut);
                    if (activation == null) return _codec.EncodeActivationAnswer(new RunActivationAnswer(RunActivationStatus.Refused, null, null, RefusalExplanation.Invalid));
                    _standing.Relayed(activation.InvocationId);
                    RunActivationAnswer activated = _run.Activate(activation, this, CancellationToken.None);
                    if (activated.Binding != null) _standing.Named(activated.Binding);
                    return _codec.EncodeActivationAnswer(activated);
                case ChannelFrameKind.Execute:
                    ExecuteRequest line = _codec.DecodeExecute(frame.Payload, frame.RequestId);
                    if (line == null) return _codec.EncodeLineAnswer(new LineAnswer(LineStatus.Refused, "malformed Execute payload", ContinuationKind.Stop, null, TerminalPersistence.NotApplicable));
                    return _codec.EncodeLineAnswer(_run.Execute(line, CancellationToken.None));
                case ChannelFrameKind.End:
                    EndRequest end = _codec.DecodeEnd(frame.Payload, frame.RequestId, cut);
                    if (end == null) return _codec.EncodeEndAnswer(new EndAnswer(EndStatus.Refused, null, true, ImmutableArray<ReleaseBlocker>.Empty));
                    return _codec.EncodeEndAnswer(_run.End(end, CancellationToken.None));
                case ChannelFrameKind.AwaitRelease:
                    AwaitReleaseRequest release = _codec.DecodeAwaitRelease(frame.Payload, cut);
                    if (release == null) return _codec.EncodeReleaseAnswer(new ReleaseAnswer(ReleaseStatus.Refused, ImmutableArray<ReleaseBlocker>.Empty));
                    return _codec.EncodeReleaseAnswer(_run.AwaitRelease(release, CancellationToken.None));
                default:
                    return ImmutableArray<byte>.Empty;
            }
        }

        private void OnLoss(ConnectionLoss loss)
        {
            if (!_standing.TryClaimLoss()) return;
            ClockReading reading = _observation.ReadClock();
            ObservationTime observed = reading == null ? null : reading.Observed;
            _run.ObserveBoundary(new BoundaryObservationRequest(_standing.InvocationId, _standing.Binding, BoundaryKind.Runner, BoundaryObservationKind.Disconnected, _standing.Runner, observed), CancellationToken.None);
            _requests.Close();
        }
    }
}
