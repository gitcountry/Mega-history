//◆ Scope: Dispatches typed requests and independently budgets delivery of their actual answers.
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

        //◆ Invariant:    The connection's whole-frame read limit and the codec's ceiling use the same maxFrameBytes.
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

        //◆ Duty:
        //◆   Actor:      Runtime channel server.
        //◆   Do:         Accept the exact peer and credential under one cut, then start the connection before dispatch.
        //◆               On failed initial setup close admission and retain cleanup. Propagate exceptions after
        //◆               closure. Duplicate Start refuses without closing healthy serving.
        //◆ BoundInference:
        //◆   From:       An initial serving failure.
        //◆   Warrants:   A transport Refused stays Refused. Other setup failure is Unavailable.
        //◆   LeavesOpen: Runner loss or death.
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

        //◆ Duty:
        //◆   Actor:      Runtime channel server.
        //◆   Do:         Leave a healthy connected peer alone and return Owed. Retire unused admission atomically. Once
        //◆               admission is closed, join the connection before asking run control to retire under the same
        //◆               cut. A later Retire uses a new cut.
        //◆ Scope:
        //◆   Covers:     Connection quiescence and the run-control retirement observation.
        //◆   Excludes:   Deciding process exit, which belongs to Entry.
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

        //◆ Duty:
        //◆   When:       A timeout notice is offered for a request ID.
        //◆   Actor:      Runtime channel server.
        //◆   Do:         Give it a fresh write cut and offer it as the first answer for that exact ID without waiting
        //◆               for dispatch or storage. Wake outside the state lock only if it won. Apply the same envelope
        //◆               bound and Undelivered rule.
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

        //◆ Precondition: The connection owns a begun dispatch slot. It skips dispatch if an answer already won and
        //◆               finishes the slot after this callback returns.
        //◆ Invariant:    Receipt-bounded control calls retain their receipt cut. Execute retains its runtime-owned line
        //◆               and execution limits. Never extend the operation to buy reply delivery.
        //◆ Invariant:    Malformed Activate is Refused/Invalid. Malformed Execute is Refused/Stop with no terminal and
        //◆               NotApplicable persistence. Malformed End is Refused with release owed and no blockers.
        //◆               Malformed AwaitRelease is Refused. Observe dispatches no operation and supplies an empty
        //◆               undecodable payload.
        //◆ Invariant:    Preserve typed predecessor and authored-line fields. The first Refused or Failed activation
        //◆               answer is replayed as the same answer without dispatching later Activate. Execute, End and
        //◆               AwaitRelease remain available for the failed binding's exit.
        private void OnRequest(ChannelFrame frame, long receiptTimestamp)
        {
            ImmutableArray<byte> payload = Answer(frame, new MonotonicCut(receiptTimestamp, _exchangeBudget));
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Stamp a separate write cut after the actual answer is ready.
            //◇   Because:    Long dispatch may already have spent the receipt cut. The writer needs its own bounded
            //◇               opportunity without extending the operation.
            AnswerAdmission admitted = _requests.TryAnswerFirst(frame.RequestId, Reply(frame.RequestId, payload),
                new MonotonicCut(_time.GetTimestamp(), _exchangeBudget));
            //◆ Duty:
            //◆   When:       First-answer admission succeeds.
            //◆   Actor:      Runtime channel server.
            //◆   Do:         Wake the writer outside the state lock. Losing the race does not replay an effect or add a
            //◆               request.
            if (admitted == AnswerAdmission.First) _connection.NotifyReplyQueued();
        }

        //◆ Duty:
        //◆   When:       The typed payload is missing, unencodable or makes the envelope over-bound.
        //◆   Actor:      Runtime channel server.
        //◆   Do:         Form Undelivered for the same request ID with an absent payload, subject to first-answer
        //◆               admission. Reserve OverBound for undispatched Busy refusal.
        private ChannelReply Reply(string requestId, ImmutableArray<byte> payload)
        {
            if (payload.IsDefault || ChannelEnvelope.Length(requestId, payload) > _maxFrameBytes) return Undelivered(requestId);
            return new ChannelReply(ChannelReplyStatus.Answered, requestId, payload);
        }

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

        //◆ Duty:
        //◆   When:       Retire or definitive channel loss.
        //◆   Actor:      Runtime channel server.
        //◆   Do:         Claim one loss report and submit Runner/Disconnected with the relayed invocation and binding.
        //◆               A missing clock reading stays unknown. A thrown observation can prevent submission. Close
        //◆               admission even if observation or reporting throws.
        //◆ BoundInference:
        //◆   From:       Timeout or silence.
        //◆   Warrants:   The exchange has no established loss or delivery from this observation alone.
        private void OnLoss(ConnectionLoss loss)
        {
            if (!_standing.TryClaimLoss()) return;
            try
            {
                //◇ CiteReliedOnFact:
                //◇   Source:     Native process observation.
                //◇   Fact:       The broken pipe can precede the process exit signal. A declared Retire need not await
                //◇               that signal.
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
