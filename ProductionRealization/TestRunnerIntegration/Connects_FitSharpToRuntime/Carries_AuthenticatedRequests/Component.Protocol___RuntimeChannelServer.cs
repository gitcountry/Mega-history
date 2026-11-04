//◆ Dispatches typed requests and independently budgets delivery of their actual answers.
//◆ Best-known arts: boundary validation; explicit time budgets.
//◇ Minimal sufficiency: one run-control dispatch path; no routing framework.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecution.Observes_HostMachine;

namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests
{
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

        //◆ maxFrameBytes: the same whole-frame bound the connection reads with and the codec's ceiling.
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

        //◆ Accept exact peer/credential under one exchange cut, then start the connection before any dispatch.
        //◆ First Refused stays Refused; other setup failure is Unavailable. Close admission, retain cleanup.
        //◆ Exceptions close admission before propagating; duplicate Start refuses without closing healthy serving.
        //◆ Transport owns authentication; failed startup proves neither runner loss nor death.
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

        //◆ Healthy connected peer means Owed, no closure; an unused admission may instead be atomically retired.
        //◆ Closed admission permits a connection join before run retirement, under one shared cut.
        //◆ Retired requires both controller retirement and connection join; later attempts use new cuts.
        //◆ Quiescence belongs to the controller, process exit to Entry; silence is neither loss nor delivery.
        public ServeRetireAnswer Retire(ServeRetireRequest request, CancellationToken cancellation)
        {
            var cut = new MonotonicCut(_time.GetTimestamp(), request.Budget);
            if (_standing.TryCloseUnusedAdmission()) _requests.Close();
            if (!_requests.IsClosed) return ServeRetireAnswer.Owed;
            ConnectionStop stopped = _connection.Stop(cut, cancellation);
            if (!stopped.Joined) return ServeRetireAnswer.Owed;
            RunRetireAnswer retired = _run.Retire(new RunRetireRequest(cut), cancellation);
            return retired.Status == RunRetireStatus.Retired ? ServeRetireAnswer.Retired : ServeRetireAnswer.Owed;
        }

        //◆ Stamp a fresh exchange cut for the timeout notice; first answer wins without waiting for dispatch/storage.
        //◆ Notify outside the State gate; late dispatch answers lose. Undeliverable payload follows the same course.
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

        //◆ Dispatch once under the existing operation budget; Execute keeps its runtime-owned line/execution cut.
        //◆ Receipt-bounded control calls keep that cut; never extend an operation budget to improve delivery.
        //◆ After the actual answer is ready, stamp one fresh bounded write cut for first-answer admission and queuing.
        //◆ First answer still wins; notify outside the State gate. No effect replay or new request is introduced.
        //◆ Malformed Activate is Refused/Invalid; Execute is Refused/Stop with no terminal/NotApplicable.
        //◆ Malformed End is Refused/ReleaseOwed with no blockers; AwaitRelease is Refused; Observe is undispatched
        //◆ with an empty undecodable payload. Preserve every typed predecessor and authored-line field exactly.
        //◆ First Activate Refused/Failed latches the exact answer: later activations are undispatched, never activated.
        //◆ Execute/End/AwaitRelease remain available for a failed binding's delivery exit; the latch activates nothing.
        //◇ The reader owns the dispatch slot: RunnerConnection takes TryBeginDispatch before calling this and
        //◇  FinishDispatch after it returns, so this body neither claims nor frees that slot and is reached only for a
        //◇  request whose dispatch legitimately began. An answer that won first means it was never called at all.
        private void OnRequest(ChannelFrame frame, long receiptTimestamp)
        {
            //◆ the operation's own budget, stamped from the frame's actual receipt: a control call keeps the
            //◆  cut it was received under, and no dispatch budget is extended to make delivery more likely.
            ImmutableArray<byte> payload = Answer(frame, new MonotonicCut(receiptTimestamp, _exchangeBudget));
            //◆ one fresh write cut, stamped only now that the actual answer is ready, because this cut is the
            //◆  writer's own deadline for this reply. Stamping it at receipt would hand the writer a cut a long
            //◆  dispatch had already spent, and the answer would die undelivered through no fault of the peer.
            AnswerAdmission admitted = _requests.TryAnswerFirst(frame.RequestId, Reply(frame.RequestId, payload),
                new MonotonicCut(_time.GetTimestamp(), _exchangeBudget));
            //◆ first answer still wins, and the writer is woken outside the State's gate. A lost race adds
            //◆  nothing, replays no effect and introduces no second request.
            if (admitted == AnswerAdmission.First) _connection.NotifyReplyQueued();
        }

        //◆ Missing/unencodable payload or over-bound whole envelope becomes Undelivered, same id, no payload.
        //◆ Never truncate or fabricate a typed answer; OverBound remains the undispatched Busy refusal.
        //◆ Undelivered does not claim whether dispatch occurred; first-answer and retirement rules are unchanged.
        private ChannelReply Reply(string requestId, ImmutableArray<byte> payload)
        {
            if (payload.IsDefault || ChannelEnvelope.Length(requestId, payload) > _maxFrameBytes) return Undelivered(requestId);
            return new ChannelReply(ChannelReplyStatus.Answered, requestId, payload);
        }

        //◆ the one place the Undelivered course's reply is made.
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

        //◆ Retire or definitive channel loss reports Runner/Disconnected once, naming relayed invocation and binding.
        //◆ ReadClock supplies receipt time; null remains unknown. The controller latches loss without its attempt slot.
        //◆ Close admission even when clock/report throws; timeout or silence never proves loss or delivery.
        private void OnLoss(ConnectionLoss loss)
        {
            if (!_standing.TryClaimLoss()) return;
            try
            {
                //◆ A broken transport can arrive before the native exit signal. Retire never needs to wait.
                var lossCut = new MonotonicCut(loss.ReceiptTimestamp, _exchangeBudget);
                TimeSpan remaining = lossCut.Remaining(_time.GetElapsedTime(loss.ReceiptTimestamp, _time.GetTimestamp()));
                uint wait = loss.Kind == ConnectionLossKind.TransportLost
                    ? (uint)Math.Min(20, remaining.TotalMilliseconds) : 0;
                bool runnerExited = _transport.TryReadPeerExit(out DateTimeOffset? exitUtc, wait);
                ClockReading reading = _observation.ReadClock();
                ObservationTime observed = reading == null ? null : reading.Observed;
                _run.ObserveBoundary(new BoundaryObservationRequest(_standing.InvocationId, _standing.Binding,
                    BoundaryKind.Runner, BoundaryObservationKind.Disconnected, _standing.Runner, observed,
                    runnerExited, exitUtc), CancellationToken.None);
            }
            finally
            {
                _requests.Close();
            }
        }
    }
}
