//◆ Checks decode-before-dispatch, serving, receipt cuts, malformed refusals, loss and retirement.
//◆ Best-known arts: controlled protocol tests; real codec/outstanding-request state.
//◇ Minimal sufficiency: literal payloads and fake time; no native-pipe claim.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestRunnerIntegration.Connects_FitSharpToRuntime;
using Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace Mega.Tests.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests
{
    public sealed class RuntimeChannelServerUnitTest
    {
        private static readonly TimeSpan ExchangeBudget = TimeSpan.FromSeconds(7);
        private static readonly ProcessRef Peer = new ProcessRef(55, new DateTimeOffset(2026, 10, 25, 8, 0, 0, TimeSpan.Zero), null);
        private static readonly ExecutionBinding Named = new ExecutionBinding(new StorageRoot("r"), "e1", "a1");

        private static ChannelFrame Frame(ChannelFrameKind kind, string requestId, byte[] payload)
        {
            return new ChannelFrame(kind, requestId, payload == null ? default(ImmutableArray<byte>) : ImmutableArray.Create(payload));
        }

        private static byte[] Cut(byte[] bytes, int length)
        {
            byte[] copy = new byte[length];
            Array.Copy(bytes, copy, length);
            return copy;
        }

        [Fact]
        public void Retire_BeforeStart_ClosesUnusedAdmission_RetiresRunControlAndTheRealConnection_AndForbidsLateStart()
        {
            var clock = new FakeTimeProvider();
            var transport = new ScriptedTransport();
            var requests = new OutstandingRequests();
            var run = new ScriptedRunControl();
            var observation = new ScriptedObservation();
            var connection = new RunnerConnection(transport, requests, 4096, clock);
            var server = new RuntimeChannelServer(run, observation, transport, requests, connection, new PayloadCodec(4096), 4096, "endpoint-1", ExchangeBudget, clock);
            long entered = clock.GetTimestamp();
            run.RetireAnswer = RunRetireStatus.Owed;
            using (var watchdog = new CancellationTokenSource(ScriptedTransport.Watchdog))
            {
                Assert.Equal(ServeRetireAnswer.Owed, server.Retire(new ServeRetireRequest(TimeSpan.FromSeconds(3)), watchdog.Token));
                Assert.False(watchdog.IsCancellationRequested);
            }
            Assert.True(requests.IsClosed);
            Assert.Equal(1, transport.CloseCalls);
            Assert.Equal(entered, run.Retires.Single().Cut.EntryTimestamp);
            Assert.Equal(TimeSpan.FromSeconds(3), run.Retires.Single().Cut.Bound);
            run.RetireAnswer = RunRetireStatus.Retired;
            Assert.Equal(ServeRetireAnswer.Retired, server.Retire(new ServeRetireRequest(TimeSpan.FromSeconds(4)), CancellationToken.None));
            Assert.Equal(ServeAnswer.Refused, server.StartServing(new ServeRequest(Peer, "digest-1"), CancellationToken.None));
            Assert.Equal(0, transport.AcceptCalls);
            Assert.Equal(0, transport.ReadCalls);
            Assert.Empty(run.Boundaries);
            Assert.Equal(0, observation.Reads);
            Assert.Equal(RequestAdmission.Closed, requests.Open("late", new MonotonicCut(entered, ExchangeBudget)));
        }

        [Fact]
        public void StartServing_WhenAcceptThrows_ClosesAdmissionBeforePropagating_AndRetireJoinsTheRealConnection()
        {
            var clock = new FakeTimeProvider();
            var transport = new ScriptedTransport();
            var requests = new OutstandingRequests();
            var run = new ScriptedRunControl();
            var failure = new InvalidOperationException("ordinary Accept failure");
            transport.AcceptFailure = failure;
            var server = new RuntimeChannelServer(run, new ScriptedObservation(), transport, requests, new RunnerConnection(transport, requests, 4096, clock), new PayloadCodec(4096), 4096, "endpoint-1", ExchangeBudget, clock);
            Assert.Same(failure, Assert.Throws<InvalidOperationException>(() => server.StartServing(new ServeRequest(Peer, "digest-1"), CancellationToken.None)));
            Assert.Equal(1, transport.AcceptCalls);
            Assert.True(requests.IsClosed);
            using (var watchdog = new CancellationTokenSource(ScriptedTransport.Watchdog))
            {
                Assert.Equal(ServeRetireAnswer.Retired, server.Retire(new ServeRetireRequest(TimeSpan.FromSeconds(3)), watchdog.Token));
                Assert.False(watchdog.IsCancellationRequested);
            }
            Assert.Single(run.Retires);
            Assert.Equal(1, transport.CloseCalls);
            Assert.Empty(run.Boundaries);
            Assert.Equal(ServeAnswer.Refused, server.StartServing(new ServeRequest(Peer, "digest-1"), CancellationToken.None));
            Assert.Equal(1, transport.AcceptCalls);
        }

        [Fact]
        public void StartServing_WhenConnectionStartThrows_ClosesAdmissionBeforePropagating_AndRetireStillAsksBothOwners()
        {
            var h = new Harness();
            var failure = new InvalidOperationException("ordinary connection startup failure");
            h.Connection.StartFailure = failure;
            Assert.Same(failure, Assert.Throws<InvalidOperationException>(() => h.Serve()));
            Assert.Equal(1, h.Transport.AcceptCalls);
            Assert.Equal(1, h.Connection.StartCalls);
            Assert.True(h.Requests.IsClosed);
            Assert.Empty(h.Run.Boundaries);
            Assert.Equal(ServeRetireAnswer.Retired, h.Subject.Retire(new ServeRetireRequest(TimeSpan.FromSeconds(3)), CancellationToken.None));
            Assert.Single(h.Run.Retires);
            Assert.Equal(1, h.Connection.StopCalls);
            Assert.Equal(ServeAnswer.Refused, h.Serve());
            Assert.Equal(1, h.Connection.StartCalls);
        }

        [Fact]
        public void Retire_DuringAcceptedStartup_AnswersOwedWithoutClosing_AndTheWinningStartStillServes()
        {
            var h = new Harness();
            h.Transport.AcceptGate.Reset();
            ServeAnswer answer = ServeAnswer.Unavailable;
            var starting = new Thread(() => answer = h.Serve());
            starting.Start();
            try
            {
                Assert.True(h.Transport.AcceptEntered.Wait(ScriptedTransport.Watchdog));
                Assert.Equal(ServeRetireAnswer.Owed, h.Subject.Retire(new ServeRetireRequest(TimeSpan.FromSeconds(3)), CancellationToken.None));
                Assert.False(h.Requests.IsClosed);
                Assert.Empty(h.Run.Retires);
                Assert.Equal(0, h.Connection.StopCalls);
            }
            finally
            {
                h.Transport.ReleaseAll();
                Assert.True(starting.Join(ScriptedTransport.Watchdog));
            }
            Assert.Equal(ServeAnswer.Serving, answer);
            h.Receive(Frame(ChannelFrameKind.Execute, "after-retire", PayloadVectors.ExecuteTimeout), 5);
            Assert.Single(h.Run.Lines);
        }

        [Fact]
        public void StartServing_AcceptsOnceWithThePeerDigestAndOneBudgetCut_AndServesOnlyOnceTheConnectionStarted()
        {
            var h = new Harness();
            long before = h.Clock.GetTimestamp();
            Assert.Equal(ServeAnswer.Serving, h.Serve());
            Assert.Equal(1, h.Transport.AcceptCalls);
            Assert.Equal("endpoint-1", h.Transport.AcceptEndpoint);
            Assert.Same(Peer, h.Transport.AcceptPeer);
            Assert.Equal("digest-1", h.Transport.AcceptDigest);
            Assert.Equal(before, h.Transport.AcceptCut.EntryTimestamp);
            Assert.Equal(ExchangeBudget, h.Transport.AcceptCut.Bound);
            Assert.Equal(1, h.Connection.StartCalls);
            Assert.Equal(ServeAnswer.Refused, h.Serve());
            Assert.Equal(1, h.Transport.AcceptCalls);
            Assert.Equal(1, h.Connection.StartCalls);
            Assert.False(h.Requests.IsClosed);
            Assert.Equal(0, h.Connection.StopCalls);
        }

        [Fact]
        public void StartServing_ThatAcceptDidNotComplete_ClosesAdmission_StartsNoConnection_AndReportsNoLoss()
        {
            var cases = new[]
            {
                Tuple.Create(TransportStatus.Refused, ServeAnswer.Refused),
                Tuple.Create(TransportStatus.Expired, ServeAnswer.Unavailable),
                Tuple.Create(TransportStatus.Disconnected, ServeAnswer.Unavailable),
            };
            foreach (var shape in cases)
            {
                var h = new Harness();
                h.Transport.AcceptAnswer = shape.Item1;
                Assert.Equal(shape.Item2, h.Serve());
                Assert.True(h.Requests.IsClosed);
                Assert.Equal(0, h.Connection.StartCalls);
                Assert.Empty(h.Run.Boundaries);
            }
        }

        [Fact]
        public void FailedConnectionStartup_AnswersUnavailable_AndRetireThenRetiresThoughNoPeerEndWasReported()
        {
            var h = new Harness();
            h.Connection.StartAnswer = ConnectionStart.Failed;
            Assert.Equal(ServeAnswer.Unavailable, h.Serve());
            Assert.True(h.Requests.IsClosed);
            Assert.Empty(h.Run.Boundaries);
            Assert.Equal(ServeRetireAnswer.Retired, h.Subject.Retire(new ServeRetireRequest(TimeSpan.FromSeconds(3)), CancellationToken.None));
            Assert.Single(h.Run.Retires);
            Assert.Equal(1, h.Connection.StopCalls);
        }

        [Fact]
        public void Retire_WhileThePeerIsConnected_AnswersOwedAndClosesNothing()
        {
            var h = new Harness();
            h.Serve();
            Assert.Equal(ServeRetireAnswer.Owed, h.Subject.Retire(new ServeRetireRequest(TimeSpan.FromSeconds(3)), CancellationToken.None));
            Assert.Empty(h.Run.Retires);
            Assert.Equal(0, h.Connection.StopCalls);
            Assert.False(h.Requests.IsClosed);
        }

        [Fact]
        public void Retire_AfterThePeerEnded_JoinsConnectionBeforeRetiringRunControl()
        {
            var h = new Harness();
            h.Serve();
            h.Connection.Lose();
            long now = h.Clock.GetTimestamp();
            h.Run.RetireAnswer = RunRetireStatus.Owed;
            Assert.Equal(ServeRetireAnswer.Owed, h.Subject.Retire(new ServeRetireRequest(TimeSpan.FromSeconds(3)), CancellationToken.None));
            Assert.Equal(now, h.Run.Retires[0].Cut.EntryTimestamp);
            Assert.Equal(TimeSpan.FromSeconds(3), h.Run.Retires[0].Cut.Bound);
            h.Run.RetireAnswer = RunRetireStatus.Retired;
            h.Connection.StopJoined = false;
            Assert.Equal(ServeRetireAnswer.Owed, h.Subject.Retire(new ServeRetireRequest(TimeSpan.FromSeconds(4)), CancellationToken.None));
            Assert.Single(h.Run.Retires);
            h.Connection.StopJoined = true;
            Assert.Equal(ServeRetireAnswer.Retired, h.Subject.Retire(new ServeRetireRequest(TimeSpan.FromSeconds(5)), CancellationToken.None));
            Assert.Equal(TimeSpan.FromSeconds(5), h.Connection.StopCuts[2].Bound);
            Assert.Equal(2, h.Run.Retires.Count);
            Assert.Equal(h.Connection.StopCuts[2].Bound, h.Run.Retires[1].Cut.Bound);
        }

        [Fact]
        public void Activate_DecodesTheLiteralVector_DispatchesOnceWithTheCutStampedFromItsReceipt_AndQueuesTheEncodedAnswer()
        {
            var h = new Harness();
            h.Serve();
            h.Run.ActivateAnswer = new RunActivationAnswer(RunActivationStatus.Activated, null, null, RefusalExplanation.None);
            h.Clock.Advance(TimeSpan.FromSeconds(30));
            long receipt = h.Clock.GetTimestamp() - TimeSpan.FromSeconds(20).Ticks;
            long stamped = h.Clock.GetTimestamp();
            QueuedReply reply = h.Receive(Frame(ChannelFrameKind.Activate, "r1", PayloadVectors.ActivateAcknowledged), receipt);
            Assert.Single(h.Run.Activations);
            RunActivationRequest dispatched = h.Run.Activations[0];
            Assert.Equal(receipt, dispatched.Cut.EntryTimestamp);
            Assert.Equal(ExchangeBudget, dispatched.Cut.Bound);
            Assert.True(dispatched.Predecessor.ActivationAcknowledged);
            Assert.Equal("i", dispatched.InvocationId);
            Assert.Same(h.Subject, h.Run.Stops[0]);
            Assert.Equal(ChannelReplyStatus.Answered, reply.Reply.Status);
            Assert.Equal("r1", reply.Reply.RequestId);
            Assert.Equal(PayloadVectors.ActivationPolicyAbsent, reply.Reply.Payload.ToArray());
            //◆ the DISPATCH kept the receipt cut above; the reply's own cut is stamped fresh once the answer
            //◆  is ready, because RunnerConnection hands exactly this cut to Transport.Write as the write
            //◆  deadline. A receipt-stamped reply cut would spend the dispatch's elapsed time before the writer
            //◆  ever saw it, so an answer to a slow call would die undelivered through no fault of the peer.
            Assert.Equal(stamped, reply.Cut.EntryTimestamp);
            Assert.NotEqual(receipt, reply.Cut.EntryTimestamp);
            Assert.Equal(ExchangeBudget, reply.Cut.Bound);
            Assert.Equal(1, h.Connection.Notified);
        }

        [Fact]
        public void Activate_WithAFalseAcknowledgement_DispatchesItFalse()
        {
            var h = new Harness();
            h.Serve();
            h.Receive(Frame(ChannelFrameKind.Activate, "r1", PayloadVectors.ActivateUnacknowledged), 5);
            Assert.False(h.Run.Activations.Single().Predecessor.ActivationAcknowledged);
        }

        [Fact]
        public void Activate_MissingOrTruncatedAtTheAcknowledgement_IsRefusedInvalid_AndNeverDispatched()
        {
            var payloads = new[]
            {
                Cut(PayloadVectors.ActivateAcknowledged, PayloadVectors.ActivateAcknowledgementOffset),
                Cut(PayloadVectors.ActivateUnacknowledged, PayloadVectors.ActivateAcknowledgementOffset),
                Cut(PayloadVectors.ActivateUnacknowledged, PayloadVectors.ActivateAcknowledgementOffset + 1),
                null,
            };
            foreach (byte[] payload in payloads)
            {
                var h = new Harness();
                h.Serve();
                QueuedReply reply = h.Receive(Frame(ChannelFrameKind.Activate, "r1", payload), 5);
                Assert.Empty(h.Run.Activations);
                Assert.Equal(ChannelReplyStatus.Answered, reply.Reply.Status);
                RunActivationAnswer refused = new PayloadCodec(4096).DecodeActivationAnswer(reply.Reply.Payload);
                Assert.Equal(RunActivationStatus.Refused, refused.Status);
                Assert.Equal(RefusalExplanation.Invalid, refused.Refusal);
                Assert.Null(refused.Binding);
                Assert.Null(refused.Policy);
            }
        }

        [Fact]
        public void Execute_DispatchesTheTypedLineWithTheFramesRequestId_AndAnswersUnestablishedByItsExactValue()
        {
            var h = new Harness();
            h.Serve();
            h.Run.LineAnswer = new LineAnswer(LineStatus.Unestablished, "m", ContinuationKind.Stop, null, TerminalPersistence.NotApplicable);
            QueuedReply reply = h.Receive(Frame(ChannelFrameKind.Execute, "r2", PayloadVectors.ExecuteTimeout), 5);
            ExecuteRequest line = h.Run.Lines.Single();
            Assert.Equal("r2", line.RequestId);
            Assert.Equal(CommandIntent.SetOperationTimeout, line.Line.Intent);
            Assert.Equal(TimeSpan.FromMilliseconds(1500), line.Line.OperationTimeout);
            Assert.Equal(PayloadVectors.LineUnestablished, reply.Reply.Payload.ToArray());
        }

        [Fact]
        public void Execute_MissingItsIntentOrTimeoutPresence_IsRefusedWithStop_AndNeverDispatched()
        {
            foreach (int length in new[] { PayloadVectors.ExecuteIntentOffset, PayloadVectors.ExecuteIntentOffset + 8 })
            {
                var h = new Harness();
                h.Serve();
                QueuedReply reply = h.Receive(Frame(ChannelFrameKind.Execute, "r2", Cut(PayloadVectors.ExecuteNoTimeout, length)), 5);
                Assert.Empty(h.Run.Lines);
                LineAnswer refused = new PayloadCodec(4096).DecodeLineAnswer(reply.Reply.Payload);
                Assert.Equal(LineStatus.Refused, refused.Status);
                Assert.Equal(ContinuationKind.Stop, refused.Continuation);
                Assert.Null(refused.Terminal);
                Assert.Equal(TerminalPersistence.NotApplicable, refused.Persistence);
            }
        }

        [Fact]
        public void End_DispatchesTheBindingWithTheFramesIdAndReceiptCut_AndAMalformedEndIsRefusedUndispatched()
        {
            var h = new Harness();
            h.Serve();
            h.Run.EndAnswer = new EndAnswer(EndStatus.Owed, null, true, ImmutableArray.Create(ReleaseBlocker.TerminalOwed), null);
            QueuedReply reply = h.Receive(Frame(ChannelFrameKind.End, "r3", PayloadVectors.EndR), 77);
            EndRequest end = h.Run.Ends.Single();
            Assert.Equal("r3", end.RequestId);
            Assert.Equal("e1", end.Binding.ExecutionId);
            Assert.Equal(77, end.Cut.EntryTimestamp);
            Assert.Equal(PayloadVectors.EndOwedTerminalOwed, reply.Reply.Payload.ToArray());
            var second = new Harness();
            second.Serve();
            EndAnswer refused = new PayloadCodec(4096).DecodeEndAnswer(second.Receive(Frame(ChannelFrameKind.End, "r3", Cut(PayloadVectors.EndR, 9)), 77).Reply.Payload);
            Assert.Empty(second.Run.Ends);
            Assert.Equal(EndStatus.Refused, refused.Status);
        }

        [Fact]
        public void AwaitRelease_MalformedIsRefusedUndispatched_AndAnObserveFrameIsAnsweredEmptyUndispatched()
        {
            var h = new Harness();
            h.Serve();
            ReleaseAnswer refused = new PayloadCodec(4096).DecodeReleaseAnswer(h.Receive(Frame(ChannelFrameKind.AwaitRelease, "r4", PayloadVectors.EndR), 5).Reply.Payload);
            Assert.Equal(ReleaseStatus.Refused, refused.Status);
            Assert.Empty(h.Run.Releases);
            var observe = new Harness();
            observe.Serve();
            QueuedReply reply = observe.Receive(Frame(ChannelFrameKind.Observe, "r5", new byte[] { 0x01 }), 5);
            Assert.Equal(ChannelReplyStatus.Answered, reply.Reply.Status);
            Assert.False(reply.Reply.Payload.IsDefault);
            Assert.Empty(reply.Reply.Payload);
            Assert.Equal(0, observe.Run.Calls);
        }

        [Fact]
        public void AnAnswerOverTheCeiling_IsQueuedUndelivered_NeverOverBound_WithNoPayload()
        {
            var h = new Harness(64);
            h.Serve();
            var oversized = new ExecutionBinding(new StorageRoot("r"), new string('e', 40), "a1");
            h.Run.ActivateAnswer = new RunActivationAnswer(RunActivationStatus.Activated, oversized, null, RefusalExplanation.None);
            QueuedReply reply = h.Receive(Frame(ChannelFrameKind.Activate, "r1", PayloadVectors.ActivateAcknowledged), 5);
            Assert.Single(h.Run.Activations);
            Assert.Equal(ChannelReplyStatus.Undelivered, reply.Reply.Status);
            Assert.True(reply.Reply.Payload.IsDefault);
            Assert.Equal(1, h.Connection.Notified);
        }

        [Fact]
        public void AnswerTimeout_QueuesTheTimeoutPayloadFirstWithANowCut_WakesTheWriterOnce_AndALateAnswerIsDropped()
        {
            var h = new Harness();
            h.Serve();
            h.Run.ExecuteGate.Reset();
            var receiving = new Thread(() => h.Deliver(Frame(ChannelFrameKind.Execute, "r2", PayloadVectors.ExecuteTimeout), 5));
            receiving.Start();
            Assert.True(h.Run.ExecuteEntered.Wait(ScriptedTransport.Watchdog));
            h.Clock.Advance(TimeSpan.FromSeconds(2));
            long now = h.Clock.GetTimestamp();
            var notice = new TimeoutNotice(null, StopStanding.Requested, TerminalPersistence.Unconfirmed, null);
            Assert.Equal(ScriptStopAnswer.Enqueued, h.Subject.AnswerTimeout(new ScriptStopRequest(Named, "r2", notice)));
            Assert.Equal(1, h.Connection.Notified);
            QueuedReply timeout;
            Assert.True(h.Requests.TryDequeueSend(out timeout));
            Assert.Equal(PayloadVectors.TimeoutUnconfirmed, timeout.Reply.Payload.ToArray());
            Assert.Equal(ChannelReplyStatus.Answered, timeout.Reply.Status);
            Assert.Equal(now, timeout.Cut.EntryTimestamp);
            Assert.Equal(ExchangeBudget, timeout.Cut.Bound);
            Assert.Equal(ScriptStopAnswer.NoOutstanding, h.Subject.AnswerTimeout(new ScriptStopRequest(Named, "r2", notice)));
            h.Run.ExecuteGate.Set();
            Assert.True(receiving.Join(ScriptedTransport.Watchdog));
            Assert.Equal(1, h.Connection.Notified);
            QueuedReply late;
            Assert.False(h.Requests.TryDequeueSend(out late));
            Assert.Equal(ScriptStopAnswer.NoOutstanding, h.Subject.AnswerTimeout(new ScriptStopRequest(Named, "r9", notice)));
            h.Requests.Close();
            Assert.Equal(ScriptStopAnswer.ChannelGone, h.Subject.AnswerTimeout(new ScriptStopRequest(Named, "r2", notice)));
            Assert.Equal(1, h.Connection.Notified);
        }

        //◆ The reason the write cut is stamped after the answer and not at receipt. The dispatch is held past
        //◆  the whole exchange budget on the run controller's own gate, so when it returns a receipt-stamped cut
        //◆  would already have lapsed; RunnerConnection passes exactly this cut to Transport.Write, so that answer
        //◆  would be written against a spent deadline and die undelivered though the peer did nothing wrong.
        //◆ The dispatch's own budget is untouched by this: nothing here extends an operation to buy delivery,
        //◆  and the request keeps the single answer it already won.
        //◇ Held on the existing ExecuteGate/ExecuteEntered rendezvous and a controlled clock; no sleep, no
        //◇  wall-clock timing and no new test hook.
        [Fact]
        public void ALateCompletedDispatch_GetsAFreshWriteBudget_SoItsAnswerDoesNotReachTheWriterAlreadySpent()
        {
            var h = new Harness();
            h.Serve();
            long receipt = h.Clock.GetTimestamp();
            h.Run.ExecuteGate.Reset();
            var receiving = new Thread(() => h.Deliver(Frame(ChannelFrameKind.Execute, "r2", PayloadVectors.ExecuteTimeout), receipt));
            receiving.Start();
            try
            {
                Assert.True(h.Run.ExecuteEntered.Wait(ScriptedTransport.Watchdog));
                h.Clock.Advance(ExchangeBudget + TimeSpan.FromSeconds(1));
            }
            finally
            {
                h.Run.ExecuteGate.Set();
                Assert.True(receiving.Join(ScriptedTransport.Watchdog));
            }
            long ready = h.Clock.GetTimestamp();
            QueuedReply reply;
            Assert.True(h.Requests.TryDequeueSend(out reply));
            Assert.Equal(ChannelReplyStatus.Answered, reply.Reply.Status);
            Assert.Equal("r2", reply.Reply.RequestId);
            Assert.Equal(ready, reply.Cut.EntryTimestamp);
            Assert.Equal(ExchangeBudget, reply.Cut.Bound);
            //◆ the fresh cut still has its whole budget for the writer; the receipt cut it replaced is spent.
            Assert.False(reply.Cut.Lapsed(h.Clock.GetElapsedTime(reply.Cut.EntryTimestamp)));
            Assert.True(new MonotonicCut(receipt, ExchangeBudget).Lapsed(h.Clock.GetElapsedTime(receipt)));
            Assert.Single(h.Run.Lines);
            Assert.Equal(1, h.Connection.Notified);
        }

        [Fact]
        public void Loss_IsReportedOnceWithTheRelayedInvocationTheNamedBindingThePeerAndTheClockReading_ThenClosesAdmission()
        {
            var h = new Harness();
            h.Serve();
            h.Run.ActivateAnswer = new RunActivationAnswer(RunActivationStatus.Activated, Named, null, RefusalExplanation.None);
            h.Receive(Frame(ChannelFrameKind.Activate, "r1", PayloadVectors.ActivateAcknowledged), 5);
            var observed = new ObservationTime("host", true, 1, 2, Disposition.Observed, new DateTimeOffset(2026, 10, 25, 9, 0, 0, TimeSpan.Zero), new DateTimeOffset(2026, 10, 25, 9, 0, 1, TimeSpan.Zero), TimeShape.Interval, TimeSpan.FromTicks(1));
            h.Observation.Reading = new ClockReading(h.Clock.GetTimestamp(), observed);
            h.Connection.Lose();
            h.Connection.Lose();
            BoundaryObservationRequest report = h.Run.Boundaries.Single();
            Assert.Equal("i", report.InvocationId);
            Assert.Same(Named, report.Binding);
            Assert.Equal(BoundaryKind.Runner, report.Boundary);
            Assert.Equal(BoundaryObservationKind.Disconnected, report.Observation);
            Assert.Same(Peer, report.Participant);
            Assert.Same(observed, report.Observed);
            Assert.True(h.Requests.IsClosed);
        }

        [Fact]
        public void Loss_WithNoEstablishedClockReading_ReportsANullObservedTime_AndBeforeAnyActivateANullInvocation()
        {
            var h = new Harness();
            h.Serve();
            h.Observation.Reading = null;
            h.Transport.PeerExited = true;
            h.Connection.Lose();
            BoundaryObservationRequest report = h.Run.Boundaries.Single();
            Assert.Null(report.Observed);
            Assert.True(report.RunnerExitObserved);
            Assert.Null(report.RunnerExitUtc);
            Assert.Null(report.InvocationId);
            Assert.Null(report.Binding);
            Assert.Equal(1, h.Observation.Reads);
        }

        [Fact]
        public void AwaitRelease_DecodesTheLiteralVector_DispatchesItWithTheReceiptCut_AndAnswersTheEncodedRelease()
        {
            var h = new Harness();
            h.Serve();
            h.Clock.Advance(TimeSpan.FromSeconds(9));
            QueuedReply reply = h.Receive(Frame(ChannelFrameKind.AwaitRelease, "r6", PayloadVectors.AwaitReleaseT), 88);
            AwaitReleaseRequest release = h.Run.Releases.Single();
            Assert.Equal("r", release.Binding.Root.Identity);
            Assert.Equal("e1", release.Binding.ExecutionId);
            Assert.Equal("a1", release.Binding.ActivationId);
            Assert.Equal("t", release.TerminalIdentity);
            Assert.Equal(88, release.Cut.EntryTimestamp);
            Assert.Equal(ExchangeBudget, release.Cut.Bound);
            Assert.Equal(ChannelReplyStatus.Answered, reply.Reply.Status);
            Assert.Equal(PayloadVectors.ReleasedEmpty, reply.Reply.Payload.ToArray());
            //◆ the dispatch kept the receipt cut (88) above; the reply's write cut is stamped fresh.
            Assert.Equal(h.Clock.GetTimestamp(), reply.Cut.EntryTimestamp);
            Assert.NotEqual(88, reply.Cut.EntryTimestamp);
            var truncated = new Harness();
            truncated.Serve();
            ReleaseAnswer refused = new PayloadCodec(4096).DecodeReleaseAnswer(truncated.Receive(Frame(ChannelFrameKind.AwaitRelease, "r6", Cut(PayloadVectors.AwaitReleaseT, PayloadVectors.AwaitReleaseTerminalIdentityOffset + 4)), 88).Reply.Payload);
            Assert.Equal(ReleaseStatus.Refused, refused.Status);
            Assert.Empty(truncated.Run.Releases);
        }

        [Fact]
        public void AReplyWhoseWholeFrameExceedsMaxFrameBytes_IsNeverQueuedAnswered_ThoughItsPayloadFitsTheCeiling()
        {
            //◇ a LineAnswer payload is 23 + 2 x message units; its reply envelope for id "r2" adds 13.
            var fits = new LineAnswer(LineStatus.Unestablished, new string('m', 32), ContinuationKind.Stop, null, TerminalPersistence.NotApplicable);
            var over = new LineAnswer(LineStatus.Unestablished, new string('m', 33), ContinuationKind.Stop, null, TerminalPersistence.NotApplicable);
            Assert.Equal(87, new PayloadCodec(100).EncodeLineAnswer(fits).Length);
            Assert.Equal(89, new PayloadCodec(100).EncodeLineAnswer(over).Length);
            var edge = new Harness(100);
            edge.Serve();
            edge.Run.LineAnswer = fits;
            QueuedReply answered = edge.Receive(Frame(ChannelFrameKind.Execute, "r2", PayloadVectors.ExecuteTimeout), 5);
            Assert.Equal(ChannelReplyStatus.Answered, answered.Reply.Status);
            Assert.Equal(100, ChannelEnvelope.EncodeReply(answered.Reply).Length);
            var beyond = new Harness(100);
            beyond.Serve();
            beyond.Run.LineAnswer = over;
            QueuedReply undelivered = beyond.Receive(Frame(ChannelFrameKind.Execute, "r2", PayloadVectors.ExecuteTimeout), 5);
            Assert.Single(beyond.Run.Lines);
            Assert.Equal(ChannelReplyStatus.Undelivered, undelivered.Reply.Status);
            Assert.True(undelivered.Reply.Payload.IsDefault);
            Assert.True(ChannelEnvelope.EncodeReply(undelivered.Reply).Length <= 100);
            Assert.Equal(1, beyond.Connection.Notified);
        }

        //◆ The same envelope-versus-ceiling asymmetry at the published bound, in the reply direction: a
        //◆  LineAnswer payload is 23 + 2 x message units and a reply envelope for the 2-unit id "r2" adds 13, so
        //◆  32,750 units fill the bound exactly and are queued answered; one more UNIT costs two more bytes, and
        //◆  though that payload still fits the codec's byte ceiling, the whole frame cannot be queued answered.
        [Fact]
        public void AReplyFillingThePublishedBound_IsQueuedAnswered_AndOneBeyondItIsUndeliveredThoughItsPayloadFitsTheCeiling()
        {
            const int bound = 65536;
            const int envelopeOfATwoUnitId = 9 + 2 * 2;
            Assert.Equal(bound, ChannelFraming.MaximumFrameBytes);
            var fits = new LineAnswer(LineStatus.Unestablished, new string('m', 32750), ContinuationKind.Stop, null, TerminalPersistence.NotApplicable);
            var over = new LineAnswer(LineStatus.Unestablished, new string('m', 32751), ContinuationKind.Stop, null, TerminalPersistence.NotApplicable);
            Assert.Equal(bound - envelopeOfATwoUnitId, new PayloadCodec(bound).EncodeLineAnswer(fits).Length);
            Assert.Equal(bound - envelopeOfATwoUnitId + 2, new PayloadCodec(bound).EncodeLineAnswer(over).Length);
            var edge = new Harness(bound);
            edge.Serve();
            edge.Run.LineAnswer = fits;
            QueuedReply answered = edge.Receive(Frame(ChannelFrameKind.Execute, "r2", PayloadVectors.ExecuteTimeout), 5);
            Assert.Equal(ChannelReplyStatus.Answered, answered.Reply.Status);
            Assert.Equal(bound, ChannelEnvelope.EncodeReply(answered.Reply).Length);
            var beyond = new Harness(bound);
            beyond.Serve();
            beyond.Run.LineAnswer = over;
            QueuedReply undelivered = beyond.Receive(Frame(ChannelFrameKind.Execute, "r2", PayloadVectors.ExecuteTimeout), 5);
            Assert.Single(beyond.Run.Lines);
            Assert.Equal(ChannelReplyStatus.Undelivered, undelivered.Reply.Status);
            Assert.True(undelivered.Reply.Payload.IsDefault);
            Assert.True(ChannelEnvelope.EncodeReply(undelivered.Reply).Length <= bound);
            Assert.Equal(1, beyond.Connection.Notified);
        }

        [Fact]
        public void AMalformedActivate_ClosesTheHost_SoEveryLaterActivateGetsTheSameRefusal_AndIsNeverDispatched()
        {
            var h = new Harness();
            h.Serve();
            h.Receive(Frame(ChannelFrameKind.Activate, "r1", Cut(PayloadVectors.ActivateAcknowledged, PayloadVectors.ActivateAcknowledgementOffset)), 5);
            foreach (string id in new[] { "r2", "r3" })
            {
                QueuedReply later = h.Receive(Frame(ChannelFrameKind.Activate, id, PayloadVectors.ActivateAcknowledged), 6);
                RunActivationAnswer answer = new PayloadCodec(4096).DecodeActivationAnswer(later.Reply.Payload);
                Assert.Equal(RunActivationStatus.Refused, answer.Status);
                Assert.Equal(RefusalExplanation.Invalid, answer.Refusal);
            }
            Assert.Empty(h.Run.Activations);
            h.Run.LineAnswer = new LineAnswer(LineStatus.Unestablished, "m", ContinuationKind.Stop, null, TerminalPersistence.NotApplicable);
            h.Receive(Frame(ChannelFrameKind.Execute, "r4", PayloadVectors.ExecuteTimeout), 7);
            Assert.Single(h.Run.Lines);
        }

        [Fact]
        public void ARefusalFromRunControl_ClosesTheHost_SoALaterWellFormedActivateGetsThatRefusal_NeverActivated()
        {
            var h = new Harness();
            h.Serve();
            var refusal = new RunActivationAnswer(RunActivationStatus.Refused, null, null, RefusalExplanation.Foreign);
            h.Run.ActivateAnswer = refusal;
            h.Receive(Frame(ChannelFrameKind.Activate, "r1", PayloadVectors.ActivateAcknowledged), 5);
            h.Run.ActivateAnswer = new RunActivationAnswer(RunActivationStatus.Activated, null, null, RefusalExplanation.None);
            QueuedReply later = h.Receive(Frame(ChannelFrameKind.Activate, "r2", PayloadVectors.ActivateUnacknowledged), 6);
            RunActivationAnswer answer = new PayloadCodec(4096).DecodeActivationAnswer(later.Reply.Payload);
            Assert.Equal(RunActivationStatus.Refused, answer.Status);
            Assert.Equal(RefusalExplanation.Foreign, answer.Refusal);
            Assert.Single(h.Run.Activations);
        }

        [Fact]
        public void AFailedActivation_ClosesTheHost_ReplayingFailedToALaterActivate_WhileEndAndAwaitReleaseAreStillServed()
        {
            var h = new Harness();
            h.Serve();
            h.Run.ActivateAnswer = new RunActivationAnswer(RunActivationStatus.Failed, Named, null, RefusalExplanation.None);
            h.Receive(Frame(ChannelFrameKind.Activate, "r1", PayloadVectors.ActivateAcknowledged), 5);
            h.Run.ActivateAnswer = new RunActivationAnswer(RunActivationStatus.Activated, null, null, RefusalExplanation.None);
            QueuedReply later = h.Receive(Frame(ChannelFrameKind.Activate, "r2", PayloadVectors.ActivateUnacknowledged), 6);
            RunActivationAnswer answer = new PayloadCodec(4096).DecodeActivationAnswer(later.Reply.Payload);
            Assert.Equal(RunActivationStatus.Failed, answer.Status);
            Assert.Equal("e1", answer.Binding.ExecutionId);
            Assert.Single(h.Run.Activations);
            h.Run.EndAnswer = new EndAnswer(EndStatus.Owed, null, true, ImmutableArray.Create(ReleaseBlocker.TerminalOwed), null);
            Assert.Equal(PayloadVectors.EndOwedTerminalOwed, h.Receive(Frame(ChannelFrameKind.End, "r3", PayloadVectors.EndR), 7).Reply.Payload.ToArray());
            Assert.Equal(PayloadVectors.ReleasedEmpty, h.Receive(Frame(ChannelFrameKind.AwaitRelease, "r4", PayloadVectors.AwaitReleaseT), 8).Reply.Payload.ToArray());
            Assert.Single(h.Run.Ends);
            Assert.Single(h.Run.Releases);
        }

        [Fact]
        public void ANullActivationAnswer_TakesTheUndeliveredCourse_WithoutFailingTheDispatch()
        {
            var h = new Harness();
            h.Serve();
            h.Run.ActivateAnswer = null;
            QueuedReply reply = h.Receive(Frame(ChannelFrameKind.Activate, "r1", PayloadVectors.ActivateAcknowledged), 5);
            Assert.Equal(ChannelReplyStatus.Undelivered, reply.Reply.Status);
            Assert.True(reply.Reply.Payload.IsDefault);
        }

        [Fact]
        public void Loss_WhoseReportThrows_StillClosesAdmission_SoRetireProceeds()
        {
            foreach (bool clockThrows in new[] { false, true })
            {
                var h = new Harness();
                h.Serve();
                h.Observation.ThrowOnRead = clockThrows;
                h.Run.ThrowOnBoundary = !clockThrows;
                Assert.Throws<InvalidOperationException>(() => h.Connection.Lose());
                Assert.True(h.Requests.IsClosed);
                h.Connection.Lose();
                Assert.Equal(clockThrows ? 0 : 1, h.Run.Boundaries.Count);
                Assert.Equal(ServeRetireAnswer.Retired, h.Subject.Retire(new ServeRetireRequest(TimeSpan.FromSeconds(3)), CancellationToken.None));
            }
        }

        //◆ Undelivered (5), id "r2", missing payload (-1), written by hand from the declared envelope.
        private static readonly byte[] UndeliveredR2 = { 0x05, 0x02, 0x00, 0x00, 0x00, 0x72, 0x00, 0x32, 0x00, 0xFF, 0xFF, 0xFF, 0xFF };

        [Fact]
        public void OverTheRealConnectionAndClient_ADispatchedOversizeAnswerArrivesUndelivered_BesideABoundedAnsweredTwin()
        {
            var clock = new FakeTimeProvider(new DateTimeOffset(2026, 10, 26, 4, 0, 0, TimeSpan.Zero));
            var host = new ScriptedTransport();
            var requests = new OutstandingRequests();
            var run = new ScriptedRunControl();
            var server = new RuntimeChannelServer(run, new ScriptedObservation(), host, requests, new RunnerConnection(host, requests, 100, clock), new PayloadCodec(100), 100, "endpoint-1", ExchangeBudget, clock);
            Assert.Equal(ServeAnswer.Serving, server.StartServing(new ServeRequest(Peer, "digest-1"), CancellationToken.None));
            //◆ Prerequisite of the REPLY claim below: the request this case dispatches must itself fit the
            //◆  100-byte bound, or the client refuses it OverBound before any transport and the reply direction
            //◆  is never reached. 84 payload bytes plus the 13-byte envelope of a 2-unit id is 97.
            //◇ Stated as literals, independent of the encoder: this test's own run control needs no authored
            //◇ timeout, and the 92-byte timeout-bearing vector would exceed the bound at 105.
            Assert.Equal(84, PayloadVectors.ExecuteNoTimeout.Length);
            Assert.True(84 + (9 + 2 * 2) <= 100);
            //◇ a LineAnswer payload is 23 + 2 x message units, so 32 units fill the 100-byte frame exactly
            //◇ beside the 13-byte envelope for id "r1"/"r2", and 33 units are two bytes beyond it.
            run.LineAnswer = new LineAnswer(LineStatus.Unestablished, new string('m', 32), ContinuationKind.Stop, null, TerminalPersistence.NotApplicable);
            host.QueueRead(TransportStatus.Done, ChannelEnvelope.EncodeRequest(Frame(ChannelFrameKind.Execute, "r1", PayloadVectors.ExecuteNoTimeout)).ToArray());
            Assert.True(host.AwaitWrites(1));
            run.LineAnswer = new LineAnswer(LineStatus.Unestablished, new string('m', 33), ContinuationKind.Stop, null, TerminalPersistence.NotApplicable);
            host.QueueRead(TransportStatus.Done, ChannelEnvelope.EncodeRequest(Frame(ChannelFrameKind.Execute, "r2", PayloadVectors.ExecuteNoTimeout)).ToArray());
            Assert.True(host.AwaitWrites(2));
            Assert.Equal(2, run.Lines.Count);
            Assert.Equal(100, host.Written[0].Length);
            Assert.Equal(UndeliveredR2, host.Written[1]);
            var fixture = new ScriptedTransport();
            var client = new RuntimeChannelClient(fixture, 100);
            Assert.Equal(ChannelConnectAnswer.Connected, client.Connect(new ChannelBinding(new LaunchBootstrap("endpoint-1", "credential-1", "digest-1"), Peer), new MonotonicCut(clock.GetTimestamp(), ExchangeBudget), CancellationToken.None));
            fixture.QueueRead(TransportStatus.Done, host.Written[0]);
            fixture.QueueRead(TransportStatus.Done, host.Written[1]);
            ChannelReply answered = client.Send(Frame(ChannelFrameKind.Execute, "r1", PayloadVectors.ExecuteNoTimeout), new MonotonicCut(clock.GetTimestamp(), ExchangeBudget), CancellationToken.None);
            Assert.Equal(ChannelReplyStatus.Answered, answered.Status);
            Assert.Equal(LineStatus.Unestablished, new PayloadCodec(100).DecodeLineAnswer(answered.Payload).Status);
            ChannelReply undelivered = client.Send(Frame(ChannelFrameKind.Execute, "r2", PayloadVectors.ExecuteNoTimeout), new MonotonicCut(clock.GetTimestamp(), ExchangeBudget), CancellationToken.None);
            Assert.Equal(ChannelReplyStatus.Undelivered, undelivered.Status);
            Assert.Equal("r2", undelivered.RequestId);
            Assert.True(undelivered.Payload.IsDefault);
            host.QueueRead(TransportStatus.Disconnected, null);
            Assert.True(run.BoundaryReported.Wait(ScriptedTransport.Watchdog));
            using (var watchdog = new CancellationTokenSource(ScriptedTransport.Watchdog))
            {
                Assert.Equal(ServeRetireAnswer.Retired, server.Retire(new ServeRetireRequest(TimeSpan.FromHours(1)), watchdog.Token));
            }
        }

        [Fact]
        public void OverTheRealConnection_AnActivateFrameIsAnswered_ThePeersEndIsReported_AndRetireThenRetires()
        {
            var clock = new FakeTimeProvider(new DateTimeOffset(2026, 10, 25, 21, 0, 0, TimeSpan.Zero));
            var transport = new ScriptedTransport();
            var requests = new OutstandingRequests();
            var run = new ScriptedRunControl();
            run.ActivateAnswer = new RunActivationAnswer(RunActivationStatus.Activated, null, null, RefusalExplanation.None);
            var observation = new ScriptedObservation();
            var connection = new RunnerConnection(transport, requests, 4096, clock);
            var server = new RuntimeChannelServer(run, observation, transport, requests, connection, new PayloadCodec(4096), 4096, "endpoint-1", ExchangeBudget, clock);
            Assert.Equal(ServeAnswer.Serving, server.StartServing(new ServeRequest(Peer, "digest-1"), CancellationToken.None));
            Assert.Equal(ServeRetireAnswer.Owed, server.Retire(new ServeRetireRequest(TimeSpan.FromSeconds(3)), CancellationToken.None));
            Assert.Empty(run.Retires);
            Assert.Equal(0, transport.CloseCalls);
            Assert.False(requests.IsClosed);
            transport.QueueRead(TransportStatus.Done, ChannelEnvelope.EncodeRequest(Frame(ChannelFrameKind.Activate, "r1", PayloadVectors.ActivateAcknowledged)).ToArray());
            Assert.True(transport.AwaitWrites(1));
            ChannelReply written = ChannelEnvelope.DecodeReply(transport.Written[0]);
            Assert.Equal(ChannelReplyStatus.Answered, written.Status);
            Assert.Equal("r1", written.RequestId);
            Assert.Equal(PayloadVectors.ActivationPolicyAbsent, written.Payload.ToArray());
            transport.QueueRead(TransportStatus.Disconnected, null);
            Assert.True(run.BoundaryReported.Wait(ScriptedTransport.Watchdog));
            Assert.Equal("i", run.Boundaries.Single().InvocationId);
            using (var watchdog = new CancellationTokenSource(ScriptedTransport.Watchdog))
            {
                Assert.Equal(ServeRetireAnswer.Retired, server.Retire(new ServeRetireRequest(TimeSpan.FromHours(1)), watchdog.Token));
            }
        }

        [Fact]
        public void Retire_ReportsPeerLossAndLeavesLiveUntouchedUntilRealDispatchJoins()
        {
            var clock = new FakeTimeProvider(new DateTimeOffset(2026, 10, 25, 21, 0, 0, TimeSpan.Zero));
            var transport = new ScriptedTransport();
            var requests = new OutstandingRequests();
            var run = new ScriptedRunControl();
            var connection = new RunnerConnection(transport, requests, 4096, clock);
            var server = new RuntimeChannelServer(run, new ScriptedObservation(), transport, requests,
                connection, new PayloadCodec(4096), 4096, "endpoint-1", ExchangeBudget, clock);
            run.ExecuteGate.Reset();
            try
            {
                Assert.Equal(ServeAnswer.Serving, server.StartServing(new ServeRequest(Peer, "digest-1"),
                    CancellationToken.None));
                transport.QueueRead(TransportStatus.Done, ChannelEnvelope.EncodeRequest(
                    Frame(ChannelFrameKind.Execute, "r1", PayloadVectors.ExecuteTimeout)).ToArray());
                Assert.True(run.ExecuteEntered.Wait(ScriptedTransport.Watchdog));
                transport.QueueRead(TransportStatus.Disconnected, null);
                Assert.True(run.BoundaryReported.Wait(ScriptedTransport.Watchdog));
                Assert.True(SpinWait.SpinUntil(() => requests.IsClosed, ScriptedTransport.Watchdog));

                Assert.Equal(ServeRetireAnswer.Owed, server.Retire(new ServeRetireRequest(TimeSpan.Zero),
                    CancellationToken.None));
                Assert.Empty(run.Retires);
            }
            finally
            {
                run.ExecuteGate.Set();
                using (var watchdog = new CancellationTokenSource(ScriptedTransport.Watchdog))
                {
                    Assert.Equal(ServeRetireAnswer.Retired,
                        server.Retire(new ServeRetireRequest(TimeSpan.FromHours(1)), watchdog.Token));
                }
            }
            Assert.Single(run.Boundaries);
            Assert.Single(run.Retires);
        }

        //◆ One server over substitutes: Receive opens the request as the connection's reader would,
        //◆  delivers it through the captured onRequest on the calling thread and answers the reply it queued.
        private sealed class Harness
        {
            internal readonly FakeTimeProvider Clock = new FakeTimeProvider(new DateTimeOffset(2026, 10, 25, 21, 0, 0, TimeSpan.Zero));
            internal readonly ScriptedTransport Transport = new ScriptedTransport();
            internal readonly OutstandingRequests Requests = new OutstandingRequests();
            internal readonly ScriptedConnection Connection = new ScriptedConnection();
            internal readonly ScriptedRunControl Run = new ScriptedRunControl();
            internal readonly ScriptedObservation Observation = new ScriptedObservation();
            internal readonly RuntimeChannelServer Subject;

            internal Harness(int ceiling = 4096)
            {
                Subject = new RuntimeChannelServer(Run, Observation, Transport, Requests, Connection, new PayloadCodec(ceiling), ceiling, "endpoint-1", ExchangeBudget, Clock);
            }

            internal ServeAnswer Serve()
            {
                return Subject.StartServing(new ServeRequest(Peer, "digest-1"), CancellationToken.None);
            }

            internal void Deliver(ChannelFrame frame, long receipt)
            {
                Assert.Equal(RequestAdmission.Admitted, Requests.Open(frame.RequestId, new MonotonicCut(receipt, TimeSpan.FromSeconds(1))));
                Connection.OnRequest(frame, receipt);
            }

            internal QueuedReply Receive(ChannelFrame frame, long receipt)
            {
                Deliver(frame, receipt);
                QueuedReply reply;
                Assert.True(Requests.TryDequeueSend(out reply));
                return reply;
            }
        }

        private sealed class ScriptedConnection : IRunnerConnection
        {
            internal ConnectionStart StartAnswer = ConnectionStart.Started;
            internal Exception StartFailure;
            internal bool StopJoined = true;
            internal int StartCalls;
            internal int StopCalls;
            internal int Notified;
            internal readonly List<MonotonicCut> StopCuts = new List<MonotonicCut>();
            internal Action<ChannelFrame, long> OnRequest;
            internal Action<ConnectionLoss> OnLoss;

            public ConnectionStart Start(Action<ChannelFrame, long> onRequest, Action<ConnectionLoss> onLoss)
            {
                StartCalls++;
                OnRequest = onRequest;
                OnLoss = onLoss;
                if (StartFailure != null) throw StartFailure;
                return StartAnswer;
            }

            public void NotifyReplyQueued()
            {
                Interlocked.Increment(ref Notified);
            }

            public ConnectionStop Stop(MonotonicCut cut, CancellationToken cancellation)
            {
                StopCalls++;
                StopCuts.Add(cut);
                return new ConnectionStop(StopJoined, StopJoined ? ConnectionActivity.None : ConnectionActivity.Reader);
            }

            internal void Lose()
            {
                OnLoss(new ConnectionLoss(ConnectionLossKind.TransportLost, 9));
            }
        }

        private sealed class ScriptedObservation : IHostObservation
        {
            internal ClockReading Reading;
            internal int Reads;
            internal bool ThrowOnRead;

            public ObserveProcessesResult ObserveProcesses(ObserveProcessesRequest request, CancellationToken cancellation)
            {
                throw new InvalidOperationException("the server observes no process");
            }

            public MachineSampleResult SampleMachine(MachineSampleRequest request, CancellationToken cancellation)
            {
                throw new InvalidOperationException("the server samples no machine");
            }

            public ClockReading ReadClock()
            {
                Interlocked.Increment(ref Reads);
                if (ThrowOnRead) throw new InvalidOperationException("scripted clock failure");
                return Reading;
            }
        }

        private sealed class ScriptedRunControl : IRunControl
        {
            private readonly object _gate = new object();
            internal RunActivationAnswer ActivateAnswer = new RunActivationAnswer(RunActivationStatus.Activated, null, null, RefusalExplanation.None);
            internal LineAnswer LineAnswer = new LineAnswer(LineStatus.Unestablished, "m", ContinuationKind.Stop, null, TerminalPersistence.NotApplicable);
            internal EndAnswer EndAnswer = new EndAnswer(EndStatus.Owed, null, true, ImmutableArray<ReleaseBlocker>.Empty, null);
            internal RunRetireStatus RetireAnswer = RunRetireStatus.Retired;
            internal ReleaseAnswer ReleaseAnswer = new ReleaseAnswer(ReleaseStatus.Released, ImmutableArray<ReleaseBlocker>.Empty, null);
            internal readonly ManualResetEventSlim ExecuteGate = new ManualResetEventSlim(true);
            internal readonly ManualResetEventSlim ExecuteEntered = new ManualResetEventSlim(false);
            internal readonly ManualResetEventSlim BoundaryReported = new ManualResetEventSlim(false);
            internal readonly List<RunActivationRequest> Activations = new List<RunActivationRequest>();
            internal readonly List<IScriptStop> Stops = new List<IScriptStop>();
            internal readonly List<ExecuteRequest> Lines = new List<ExecuteRequest>();
            internal readonly List<EndRequest> Ends = new List<EndRequest>();
            internal readonly List<AwaitReleaseRequest> Releases = new List<AwaitReleaseRequest>();
            internal readonly List<BoundaryObservationRequest> Boundaries = new List<BoundaryObservationRequest>();
            internal readonly List<RunRetireRequest> Retires = new List<RunRetireRequest>();
            internal int Calls;
            internal bool ThrowOnBoundary;

            public RunActivationAnswer Activate(RunActivationRequest request, IScriptStop stop, CancellationToken cancellation)
            {
                lock (_gate)
                {
                    Calls++;
                    Activations.Add(request);
                    Stops.Add(stop);
                    return ActivateAnswer;
                }
            }

            public LineAnswer Execute(ExecuteRequest request, CancellationToken cancellation)
            {
                lock (_gate)
                {
                    Calls++;
                    Lines.Add(request);
                }
                ExecuteEntered.Set();
                ExecuteGate.Wait(ScriptedTransport.Watchdog);
                return LineAnswer;
            }

            public ObservationAnswer ObserveBoundary(BoundaryObservationRequest request, CancellationToken cancellation)
            {
                lock (_gate)
                {
                    Calls++;
                    Boundaries.Add(request);
                }
                BoundaryReported.Set();
                if (ThrowOnBoundary) throw new InvalidOperationException("scripted report failure");
                return ObservationAnswer.Recorded;
            }

            public EndAnswer End(EndRequest request, CancellationToken cancellation)
            {
                lock (_gate)
                {
                    Calls++;
                    Ends.Add(request);
                    return EndAnswer;
                }
            }

            public ReleaseAnswer AwaitRelease(AwaitReleaseRequest request, CancellationToken cancellation)
            {
                lock (_gate)
                {
                    Calls++;
                    Releases.Add(request);
                    return ReleaseAnswer;
                }
            }

            public RunRetireAnswer Retire(RunRetireRequest request, CancellationToken cancellation)
            {
                lock (_gate)
                {
                    Calls++;
                    Retires.Add(request);
                    return new RunRetireAnswer(RetireAnswer);
                }
            }
        }
    }
}
