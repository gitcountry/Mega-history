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
    //   dispatch occurs before successful connection startup. An Accept or Start exception closes admission before
    //   propagating; partial work remains for retirement. A second StartServing answers Refused without closing an
    //   already healthy serving connection. Failure is not a fabricated runner-loss/process-death observation. The
    //   transport alone authenticates (exact peer and credential); this Protocol never re-checks either.
    // [Constraint] Protocol: onRequest(frame, receiptTimestamp), on the connection's dispatch: stamp this request's one
    //   cut from that receipt timestamp and the exchange budget (never restamped; a request is dispatched once), call
    //   IRunControl for the frame's kind (Activate supplies this server as IScriptStop), then
    //   OutstandingRequests.TryAnswerFirst(id, reply, that cut), and when it answers First,
    //   IRunnerConnection.NotifyReplyQueued() outside the State's gate. Every reply is Answered with the codec's
    //   Result payload of the request's own answer type, unless it cannot be delivered (next Constraint).
    // [Constraint] Protocol: one course (Undelivered) for a reply that cannot be delivered as Answered: the codec
    //   answered no payload (over the ceiling, an undeclared enum value, or a null answer or notice), or the whole
    //   reply envelope (ChannelEnvelope.Length: 9 bytes, 2 per request id unit, the payload) exceeds maxFrameBytes, so
    //   the peer's read would refuse it and end its channel. Such a frame is never written; the reply is
    //   ChannelReplyStatus.Undelivered with the request's own id and no payload, never OverBound (OverBound stays the
    //   host's Busy refusal). Nothing is truncated or made up in the answer's place. The course is the same whether
    //   the request was dispatched (run control's answer, or a timeout notice, could not be delivered) or refused
    //   undispatched (a malformed frame's refusal could not be delivered): the server sends Undelivered for both and
    //   the status says neither, so a malformed request is never described as dispatched. The request's admission
    //   and retirement course are unchanged: it is answered once, through TryAnswerFirst, like any other reply.
    // [Constraint] Protocol: decoding, through IPayloadCodec. An Activate payload decodes into RunActivationRequest
    //   with its Predecessor field for field, ActivationAcknowledged unchanged (true stays true, false stays false). A
    //   payload missing a required field, that one included, or truncated before it is malformed: it is answered
    //   RunActivationStatus.Refused with RefusalExplanation.Invalid, never dispatched to IRunControl and never decoded
    //   with a defaulted false. An Execute payload decodes into ExecuteRequest and its typed AuthoredLine field for
    //   field. A payload missing a required field (Intent, WaitIntent and OperationTimeout, present or null, included)
    //   or truncated before it is malformed: it is answered LineStatus.Refused with Continuation Stop, no terminal and
    //   NotApplicable, never dispatched to IRunControl and never decoded with a defaulted value. Refused because the
    //   line was not admitted (an established fact, not Unestablished); Stop because the two sides disagree about the
    //   wire, and later lines must not run past a line that was skipped. A malformed End is answered EndStatus.Refused
    //   (ReleaseOwed, no blockers) and a malformed AwaitRelease ReleaseStatus.Refused, each undispatched. An Observe
    //   frame has no version-1 payload: it gets an undispatched refusal, Answered with an empty payload that no v1
    //   decoder accepts; it is no answer.
    // [Constraint] Protocol: an Activate answered Refused or Failed (the server's own undispatched Refused/Invalid
    //   for a malformed payload, or run control's Refused or Failed) carries RunActivationStatus's meaning for both:
    //   this private host serves no further invocation. The first such closing answer is latched in ServingStanding
    //   (CloseActivation), and every later Activate on this host, well-formed or not, is answered that same latched
    //   answer (a Failed keeps its binding), undispatched, never Activated. The latch activates nothing, so retirement
    //   stays governed by the peer's end as before. Execute, End and AwaitRelease frames are still decoded and
    //   dispatched, and run control answers them: a Failed with a binding needs its startup-failure delivery exit
    //   (End, then AwaitRelease). No two Activates are ever dispatched concurrently, so latching after the dispatch
    //   answered loses no window: StartServing admits one connection, whose one dispatch activity calls onRequest
    //   serially, and OutstandingRequests keeps a request's admission until its dispatch has returned (a frame
    //   arriving meanwhile is answered Busy, undispatched), so the next Activate is admitted only after this
    //   dispatch, and its latch, are done.
    // [Constraint] Protocol: AnswerTimeout(request): stamp one cut now from the exchange budget and
    //   TryAnswerFirst(request id, the timeout reply, that cut): First answers Enqueued after
    //   IRunnerConnection.NotifyReplyQueued() (outside the State's gate); AlreadyAnswered or
    //   NoOutstanding answer NoOutstanding; ChannelGone answers ChannelGone. It never waits for the blocked dispatch or
    //   for storage, so a timeout still answers while dispatch is blocked; the first answer wins and a later one is
    //   dropped. The timeout reply is Answered with the codec's Timeout payload of the request's TimeoutNotice, or
    //   takes the Undelivered course.
    // [Constraint] Protocol: a Retire frame from the authenticated peer, or a definitive loss of its channel (onLoss:
    //   transport loss, failed write or peer overrun), is reported once to IRunControl.ObserveBoundary(Runner,
    //   Disconnected) with its observation time (IHostObservation.ReadClock), the invocation id of the Activate frame
    //   this server relayed (known before any reply) and the binding a reply named, if any: the channel is known
    //   closed, so terminal delivery becomes Undeliverable. The controller latches it at once without its lifecycle
    //   attempt slot and answers Recorded, so one report suffices; OutstandingRequests is then closed, in every course:
    //   a ReadClock or ObserveBoundary that throws still leaves admission closed, so Retire can proceed. A request that
    //   merely timed out, or silence, is not reported as a loss and is never Delivered. When ReadClock answers null
    //   (no reading was established), the report's Observed is null: no time, zero, endpoint or budget is made up.
    // [Constraint] Protocol: Retire(budget): stamps one cut for this call; while the authenticated peer is still
    //   connected it answers Owed and closes nothing (an established answer may still be served to it, REQ-034). This
    //   healthy-serving rule does not strand an unused root: retirement may instead claim ServingStanding's unused
    //   admission and close OutstandingRequests, excluding later startup. Otherwise OutstandingRequests.IsClosed
    //   establishes a reported peer end or failed serving setup, never mere silence. With that actual closure,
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
        private readonly int _maxFrameBytes;

        // [Constraint] maxFrameBytes: the same whole-frame bound the connection reads with and the codec's ceiling.
        internal RuntimeChannelServer(IRunControl run, IHostObservation observation, ITransport transport, OutstandingRequests requests, IRunnerConnection connection, IPayloadCodec codec, int maxFrameBytes, string endpoint, TimeSpan exchangeBudget, TimeProvider time)
        {
            _maxFrameBytes = maxFrameBytes;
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
            bool serving = false;
            try
            {
                var cut = new MonotonicCut(_time.GetTimestamp(), _exchangeBudget);
                TransportOutcome accepted = _transport.Accept(_endpoint, request == null ? null : request.ExpectedPeer, request == null ? null : request.AuthenticationDigest, cut, cancellation);
                if (accepted.Status != TransportStatus.Done) return accepted.Status == TransportStatus.Refused ? ServeAnswer.Refused : ServeAnswer.Unavailable;
                serving = _connection.Start(OnRequest, OnLoss) == ConnectionStart.Started;
                return serving ? ServeAnswer.Serving : ServeAnswer.Unavailable;
            }
            finally
            {
                if (!serving) _requests.Close();
            }
        }

        public ServeRetireAnswer Retire(ServeRetireRequest request, CancellationToken cancellation)
        {
            var cut = new MonotonicCut(_time.GetTimestamp(), request.Budget);
            if (_standing.TryCloseUnusedAdmission()) _requests.Close();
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

        private ChannelReply Reply(string requestId, ImmutableArray<byte> payload)
        {
            if (payload.IsDefault || ChannelEnvelope.Length(requestId, payload) > _maxFrameBytes) return Undelivered(requestId);
            return new ChannelReply(ChannelReplyStatus.Answered, requestId, payload);
        }

        // [Constraint] the one place the Undelivered course's reply is made.
        private static ChannelReply Undelivered(string requestId)
        {
            return new ChannelReply(ChannelReplyStatus.Undelivered, requestId, default(ImmutableArray<byte>));
        }

        private ImmutableArray<byte> Answer(ChannelFrame frame, MonotonicCut cut)
        {
            switch (frame.Kind)
            {
                case ChannelFrameKind.Activate:
                    RunActivationAnswer closed = _standing.ClosingActivation;
                    if (closed != null) return _codec.EncodeActivationAnswer(closed);
                    RunActivationRequest activation = _codec.DecodeActivate(frame.Payload, cut);
                    if (activation == null) return _codec.EncodeActivationAnswer(_standing.CloseActivation(new RunActivationAnswer(RunActivationStatus.Refused, null, null, RefusalExplanation.Invalid)));
                    _standing.Relayed(activation.InvocationId);
                    RunActivationAnswer activated = _run.Activate(activation, this, CancellationToken.None);
                    if (activated != null && activated.Binding != null) _standing.Named(activated.Binding);
                    if (activated != null && (activated.Status == RunActivationStatus.Refused || activated.Status == RunActivationStatus.Failed)) activated = _standing.CloseActivation(activated);
                    return _codec.EncodeActivationAnswer(activated);
                case ChannelFrameKind.Execute:
                    ExecuteRequest line = _codec.DecodeExecute(frame.Payload, frame.RequestId);
                    if (line == null) return _codec.EncodeLineAnswer(new LineAnswer(LineStatus.Refused, "malformed Execute payload", ContinuationKind.Stop, null, TerminalPersistence.NotApplicable));
                    return _codec.EncodeLineAnswer(_run.Execute(line, CancellationToken.None));
                case ChannelFrameKind.End:
                    EndRequest end = _codec.DecodeEnd(frame.Payload, frame.RequestId, cut);
                    if (end == null) return _codec.EncodeEndAnswer(new EndAnswer(EndStatus.Refused, null, true, ImmutableArray<ReleaseBlocker>.Empty, null));
                    return _codec.EncodeEndAnswer(_run.End(end, CancellationToken.None));
                case ChannelFrameKind.AwaitRelease:
                    AwaitReleaseRequest release = _codec.DecodeAwaitRelease(frame.Payload, cut);
                    if (release == null) return _codec.EncodeReleaseAnswer(new ReleaseAnswer(ReleaseStatus.Refused, ImmutableArray<ReleaseBlocker>.Empty, null));
                    return _codec.EncodeReleaseAnswer(_run.AwaitRelease(release, CancellationToken.None));
                default:
                    return ImmutableArray<byte>.Empty;
            }
        }

        private void OnLoss(ConnectionLoss loss)
        {
            if (!_standing.TryClaimLoss()) return;
            try
            {
                ClockReading reading = _observation.ReadClock();
                ObservationTime observed = reading == null ? null : reading.Observed;
                _run.ObserveBoundary(new BoundaryObservationRequest(_standing.InvocationId, _standing.Binding, BoundaryKind.Runner, BoundaryObservationKind.Disconnected, _standing.Runner, observed), CancellationToken.None);
            }
            finally
            {
                _requests.Close();
            }
        }
    }
}
