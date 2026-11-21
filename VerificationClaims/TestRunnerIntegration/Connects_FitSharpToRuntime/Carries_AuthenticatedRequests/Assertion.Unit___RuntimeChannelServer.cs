//◆ Scope: Checks decode-before-dispatch, serving, receipt cuts, timeout correlation, refusals, loss and retirement.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Runtime.ExceptionServices;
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
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Let the foreign binding differ from Named only in its activation.
        //◇   Because:    A field-by-field match is the claim, and sharing root and execution isolates it.
        private static readonly ExecutionBinding Foreign = new ExecutionBinding(new StorageRoot("r"), "e1", "a2");

        [Fact]
        public void ScriptedRunControl_RefusesAnExpiredHold_AndReleasedHoldsKeepTheirAnswers()
        {
            Action<ScriptedRunControl>[] calls =
            {
                run => run.Activate(null, null, CancellationToken.None),
                run => run.Execute(null, CancellationToken.None),
                run => run.End(null, CancellationToken.None),
                run => run.AwaitRelease(null, CancellationToken.None)
            };
            string[] names = { "Activate", "Execute", "End", "AwaitRelease" };
            for (int at = 0; at < calls.Length; at++)
            {
                var run = new ScriptedRunControl { HoldBound = TimeSpan.Zero };
                run.ActivateGate.Reset();
                run.ExecuteGate.Reset();
                run.EndGate.Reset();
                run.ReleaseGate.Reset();
                TimeoutException failure = Assert.Throws<TimeoutException>(() => calls[at](run));
                Assert.Contains(names[at], failure.Message);
                Assert.Same(failure, run.HoldFailure);
                run.ActivateGate.Set();
                run.ExecuteGate.Set();
                run.EndGate.Set();
                run.ReleaseGate.Set();
                calls[at](run);
            }
        }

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
        public void Retire_AfterThePeerRequestedRetirement_JoinsConnectionBeforeRetiringRunControl()
        {
            var h = new Harness();
            h.Serve();
            h.Connection.Lose(ConnectionLossKind.RetireFrame);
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
        public void Retire_AfterPipeLossReportsALaterPinnedExit_AndOnlyThenDropsTheConnection()
        {
            var h = new Harness();
            h.Serve();
            h.Run.ActivateAnswer = new RunActivationAnswer(RunActivationStatus.Activated, Named, null,
                RefusalExplanation.None);
            h.Receive(Frame(ChannelFrameKind.Activate, "r1", PayloadVectors.ActivateAcknowledged), 5);
            h.Observation.Reading = new ClockReading(h.Clock.GetTimestamp(), null);
            h.Connection.Lose();

            var retire = new ServeRetireRequest(TimeSpan.FromSeconds(3));
            h.Run.RetireAnswer = RunRetireStatus.Owed;
            Assert.Equal(ServeRetireAnswer.Owed, h.Subject.Retire(retire, CancellationToken.None));
            Assert.Equal(0, h.Connection.StopCalls);
            Assert.False(Assert.Single(h.Run.Boundaries).RunnerExitObserved);

            var exitUtc = new DateTimeOffset(2026, 10, 25, 9, 0, 0, TimeSpan.Zero);
            var observed = new ObservationTime("host", true, 1, 2, Disposition.Observed, exitUtc,
                exitUtc.AddTicks(1), TimeShape.Interval, TimeSpan.FromTicks(1));
            h.Observation.Reading = new ClockReading(h.Clock.GetTimestamp(), observed);
            h.Transport.PeerExited = true;
            h.Transport.PeerExitUtc = exitUtc;
            Assert.Equal(ServeRetireAnswer.Owed, h.Subject.Retire(retire, CancellationToken.None));
            Assert.Equal(1, h.Connection.StopCalls);
            Assert.Equal(2, h.Run.Boundaries.Count);
            BoundaryObservationRequest report = h.Run.Boundaries[1];
            Assert.Equal(BoundaryObservationKind.ProcessExitObserved, report.Observation);
            Assert.True(report.RunnerExitObserved);
            Assert.Equal(exitUtc, report.RunnerExitUtc);
            Assert.Same(Peer, report.Participant);
            Assert.Same(Named, report.Binding);
            Assert.Same(observed, report.Observed);

            h.Run.RetireAnswer = RunRetireStatus.Retired;
            Assert.Equal(ServeRetireAnswer.Retired, h.Subject.Retire(retire, CancellationToken.None));
            Assert.Equal(2, h.Run.Boundaries.Count);
        }

        [Fact]
        public void Retire_AfterPipeLossCanJoinTheRunWhileTheExactRunnerStillLives()
        {
            var h = new Harness();
            h.Serve();
            h.Connection.Lose();
            var retire = new ServeRetireRequest(TimeSpan.FromSeconds(3));

            h.Run.RetireAnswer = RunRetireStatus.Owed;
            Assert.Equal(ServeRetireAnswer.Owed, h.Subject.Retire(retire, CancellationToken.None));
            Assert.Equal(0, h.Connection.StopCalls);

            h.Run.RetireAnswer = RunRetireStatus.Retired;
            Assert.Equal(ServeRetireAnswer.Retired, h.Subject.Retire(retire, CancellationToken.None));
            Assert.Equal(1, h.Connection.StopCalls);
            Assert.False(Assert.Single(h.Run.Boundaries).RunnerExitObserved);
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

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Build the one Execute payload that carries a binding with the real codec.
        //◇   Because:    Both literal Execute vectors carry no binding, and this correlation claim needs the frame's
        //◇               own decoded binding. The codec's own Unit owns those exact bytes; this case only needs a
        //◇               well-formed authored line, and it asserts the binding the runtime actually decoded.
        private static byte[] ExecuteBearing(ExecutionBinding binding)
        {
            var line = new AuthoredLine("a", 7, "c", CommandIntent.SetOperationTimeout, WaitIntent.NotAWait,
                TimeSpan.FromMilliseconds(1500), null, "", ImmutableArray<string>.Empty, null, null,
                default(ImmutableArray<string>), null, BrowserReadSelection.None);
            return new PayloadCodec(4096).EncodeExecute(new ExecuteRequest(binding, "not-on-wire", line)).ToArray();
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Hold an authored line's dispatch and name its exact decoded binding, with a stop ID that is
        //◇               not the frame ID and a foreign binding that differs only in activation.
        //◇   Because:    Lifecycle supplies the invocation and the binding, never the frame ID. Only the channel
        //◇               knows which frame dispatches that binding, and an authored line is the script operation
        //◇               whose answer the runner is actually waiting for when its own deadline lapses.
        [Fact]
        public void AnswerTimeout_FindsTheHeldAuthoredLinesOwnFrame_QueuesItFirstWithANowCut_WakesTheWriterOnce_AndTheLateAnswerIsDropped()
        {
            var h = new Harness();
            h.Serve();
            var notice = new TimeoutNotice(null, StopStanding.Requested, TerminalPersistence.Unconfirmed, null);
            Assert.Equal(ScriptStopAnswer.NoOutstanding, h.Subject.AnswerTimeout(new ScriptStopRequest(Named, "inv-1", notice)));
            h.Run.LineAnswer = new LineAnswer(LineStatus.Unestablished, "m", ContinuationKind.Stop, null, TerminalPersistence.NotApplicable);
            h.Run.ExecuteGate.Reset();
            RunHeldDispatch(h, h.Run.ExecuteGate, () => h.Deliver(Frame(ChannelFrameKind.Execute, "f-line", ExecuteBearing(Named)), 5), receiving =>
            {
                Assert.True(h.Run.ExecuteEntered.Wait(ScriptedTransport.Watchdog));
                h.Clock.Advance(TimeSpan.FromSeconds(2));
                long now = h.Clock.GetTimestamp();
                Assert.Equal(ScriptStopAnswer.NoOutstanding, h.Subject.AnswerTimeout(new ScriptStopRequest(Foreign, "inv-1", notice)));
                Assert.Equal(ScriptStopAnswer.Enqueued, h.Subject.AnswerTimeout(new ScriptStopRequest(Named, "inv-1", notice)));
                Assert.Equal(1, h.Connection.Notified);
                QueuedReply timeout;
                Assert.True(h.Requests.TryDequeueSend(out timeout));
                Assert.Equal("f-line", timeout.Reply.RequestId);
                Assert.Equal(PayloadVectors.TimeoutUnconfirmed, timeout.Reply.Payload.ToArray());
                Assert.Equal(ChannelReplyStatus.Answered, timeout.Reply.Status);
                Assert.Equal(now, timeout.Cut.EntryTimestamp);
                Assert.Equal(ExchangeBudget, timeout.Cut.Bound);
                Assert.Equal(ScriptStopAnswer.NoOutstanding, h.Subject.AnswerTimeout(new ScriptStopRequest(Named, "inv-1", notice)));
                h.Run.ExecuteGate.Set();
                Assert.True(receiving.Join(ScriptedTransport.Watchdog));
            });
            ExecuteRequest dispatched = h.Run.Lines.Single();
            Assert.Equal("f-line", dispatched.RequestId);
            Assert.Equal("r", dispatched.Binding.Root.Identity);
            Assert.Equal("e1", dispatched.Binding.ExecutionId);
            Assert.Equal("a1", dispatched.Binding.ActivationId);
            Assert.Equal(1, h.Connection.Notified);
            QueuedReply late;
            Assert.False(h.Requests.TryDequeueSend(out late));
            h.Requests.Close();
            Assert.Equal(ScriptStopAnswer.ChannelGone, h.Subject.AnswerTimeout(new ScriptStopRequest(Named, "inv-1", notice)));
            Assert.Equal(1, h.Connection.Notified);
        }

        //◆ BoundInference:
        //◆   From:       A held End, then a held AwaitRelease, each carrying the very binding the stop names.
        //◆   Warrants:   Neither cleanup frame admits the script timeout. Each ordinary cleanup answer wins its frame.
        //◆   LeavesOpen: Whether Lifecycle offers a notice, proved in its own Unit.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Name the stop with the exact binding both literal cleanup vectors carry.
        //◇   Because:    A refusal from a mismatched binding would prove nothing. The refusal must come from the
        //◇               frame's kind being cleanup, not from its identity.
        [Fact]
        public void AnswerTimeout_DuringAHeldEndOrAwaitRelease_NamesNoCleanupFrame_SoTheRunnersOwnCleanupAnswerStillWins()
        {
            var notice = new TimeoutNotice(null, StopStanding.Requested, TerminalPersistence.Unconfirmed, null);
            var ending = new Harness();
            ending.Serve();
            ending.Run.EndAnswer = new EndAnswer(EndStatus.Owed, null, true, ImmutableArray.Create(ReleaseBlocker.TerminalOwed), null);
            ending.Run.EndGate.Reset();
            RunHeldDispatch(ending, ending.Run.EndGate, () => ending.Deliver(Frame(ChannelFrameKind.End, "f-end", PayloadVectors.EndR), 5), endDispatch =>
            {
                Assert.True(ending.Run.EndEntered.Wait(ScriptedTransport.Watchdog));
                Assert.Equal(ScriptStopAnswer.NoOutstanding, ending.Subject.AnswerTimeout(new ScriptStopRequest(Named, "inv-1", notice)));
                Assert.Equal(0, ending.Connection.Notified);
                ending.Run.EndGate.Set();
                Assert.True(endDispatch.Join(ScriptedTransport.Watchdog));
            });
            QueuedReply endReply;
            Assert.True(ending.Requests.TryDequeueSend(out endReply));
            Assert.Equal("f-end", endReply.Reply.RequestId);
            Assert.Equal(PayloadVectors.EndOwedTerminalOwed, endReply.Reply.Payload.ToArray());
            Assert.Equal(1, ending.Connection.Notified);

            var releasing = new Harness();
            releasing.Serve();
            releasing.Run.ReleaseGate.Reset();
            RunHeldDispatch(releasing, releasing.Run.ReleaseGate, () => releasing.Deliver(
                Frame(ChannelFrameKind.AwaitRelease, "f-release", PayloadVectors.AwaitReleaseT), 5), releaseDispatch =>
            {
            Assert.True(releasing.Run.ReleaseEntered.Wait(ScriptedTransport.Watchdog));
            Assert.Equal(ScriptStopAnswer.NoOutstanding, releasing.Subject.AnswerTimeout(new ScriptStopRequest(Named, "inv-1", notice)));
            Assert.Equal(0, releasing.Connection.Notified);
            releasing.Run.ReleaseGate.Set();
            Assert.True(releaseDispatch.Join(ScriptedTransport.Watchdog));
            });
            QueuedReply releaseReply;
            Assert.True(releasing.Requests.TryDequeueSend(out releaseReply));
            Assert.Equal("f-release", releaseReply.Reply.RequestId);
            Assert.Equal(PayloadVectors.ReleasedEmpty, releaseReply.Reply.Payload.ToArray());
            Assert.Equal(1, releasing.Connection.Notified);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Hold Activate inside run control and name only the invocation its payload carried, while
        //◇               naming the very binding that activation is about to publish as the control.
        //◇   Because:    The channel cannot know the binding until Activate returns, so a binding-only rule would
        //◇               drop a legitimate timeout for the whole held activation.
        [Fact]
        public void AnswerTimeout_DuringAHeldActivate_FindsItsFrameByTheRelayedInvocationAlone_BeforeAnyBindingIsPublished()
        {
            var h = new Harness();
            h.Serve();
            h.Run.ActivateAnswer = new RunActivationAnswer(RunActivationStatus.Activated, Named, null, RefusalExplanation.None);
            h.Run.ActivateGate.Reset();
            var notice = new TimeoutNotice(null, StopStanding.Requested, TerminalPersistence.Unconfirmed, null);
            RunHeldDispatch(h, h.Run.ActivateGate, () => h.Deliver(Frame(ChannelFrameKind.Activate, "f-act", PayloadVectors.ActivateAcknowledged), 5), receiving =>
            {
                Assert.True(h.Run.ActivateEntered.Wait(ScriptedTransport.Watchdog));
                Assert.Equal(ScriptStopAnswer.NoOutstanding, h.Subject.AnswerTimeout(new ScriptStopRequest(Named, "other-invocation", notice)));
                Assert.Equal(ScriptStopAnswer.Enqueued, h.Subject.AnswerTimeout(new ScriptStopRequest(Foreign, "i", notice)));
                QueuedReply timeout;
                Assert.True(h.Requests.TryDequeueSend(out timeout));
                Assert.Equal("f-act", timeout.Reply.RequestId);
                Assert.Equal(PayloadVectors.TimeoutUnconfirmed, timeout.Reply.Payload.ToArray());
                h.Run.ActivateGate.Set();
                Assert.True(receiving.Join(ScriptedTransport.Watchdog));
            });
            Assert.Equal("i", h.Run.Activations.Single().InvocationId);
            QueuedReply late;
            Assert.False(h.Requests.TryDequeueSend(out late));
            Assert.Equal(1, h.Connection.Notified);
        }

        //◆ BoundInference:
        //◆   From:       A held Execute without a decoded binding and an answered malformed End whose admission is
        //◆               still open.
        //◆   Warrants:   Neither frame is associated with a stop, and the ordinary answer wins its own frame.
        //◆   LeavesOpen: What happens to a well-formed Execute carrying its activation’s binding.
        [Fact]
        public void AnswerTimeout_AssociatesNeitherAFrameThatPublishedNoBindingNorARefusedUndispatchedOne()
        {
            var notice = new TimeoutNotice(null, StopStanding.Requested, TerminalPersistence.Unconfirmed, null);
            var h = new Harness();
            h.Serve();
            h.Run.LineAnswer = new LineAnswer(LineStatus.Unestablished, "m", ContinuationKind.Stop, null, TerminalPersistence.NotApplicable);
            h.Run.ExecuteGate.Reset();
            RunHeldDispatch(h, h.Run.ExecuteGate, () => h.Deliver(Frame(ChannelFrameKind.Execute, "f-exec", PayloadVectors.ExecuteTimeout), 5), receiving =>
            {
                Assert.True(h.Run.ExecuteEntered.Wait(ScriptedTransport.Watchdog));
                Assert.Equal(ScriptStopAnswer.NoOutstanding, h.Subject.AnswerTimeout(new ScriptStopRequest(Named, "inv-1", notice)));
                Assert.Equal(ScriptStopAnswer.NoOutstanding, h.Subject.AnswerTimeout(new ScriptStopRequest(null, null, notice)));
                h.Run.ExecuteGate.Set();
                Assert.True(receiving.Join(ScriptedTransport.Watchdog));
            });
            Assert.Null(h.Run.Lines.Single().Binding);
            QueuedReply ordinary;
            Assert.True(h.Requests.TryDequeueSend(out ordinary));
            Assert.Equal("f-exec", ordinary.Reply.RequestId);
            Assert.Equal(PayloadVectors.LineUnestablished, ordinary.Reply.Payload.ToArray());
            Assert.Equal(1, h.Connection.Notified);
            var refused = new Harness();
            refused.Serve();
            refused.Deliver(Frame(ChannelFrameKind.End, "f-bad", Cut(PayloadVectors.EndR, 9)), 5);
            Assert.Empty(refused.Run.Ends);
            Assert.Equal(ScriptStopAnswer.NoOutstanding, refused.Subject.AnswerTimeout(new ScriptStopRequest(Named, "inv-1", notice)));
            QueuedReply refusal;
            Assert.True(refused.Requests.TryDequeueSend(out refusal));
            Assert.Equal(EndStatus.Refused, new PayloadCodec(4096).DecodeEndAnswer(refusal.Reply.Payload).Status);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Hold dispatch past its full budget on the run-control rendezvous and move the case clock.
        //◇   Because:    A receipt-stamped write cut would already be spent. Assert a fresh delivery cut while keeping
        //◇               the dispatch cut and first-answer ownership. No sleep or native timing is needed.
        [Fact]
        public void ALateCompletedDispatch_GetsAFreshWriteBudget_SoItsAnswerDoesNotReachTheWriterAlreadySpent()
        {
            var h = new Harness();
            h.Serve();
            long receipt = h.Clock.GetTimestamp();
            h.Run.ExecuteGate.Reset();
            RunHeldDispatch(h, h.Run.ExecuteGate,
                () => h.Deliver(Frame(ChannelFrameKind.Execute, "r2", PayloadVectors.ExecuteTimeout), receipt), receiving =>
            {
                Assert.True(h.Run.ExecuteEntered.Wait(ScriptedTransport.Watchdog));
                h.Clock.Advance(ExchangeBudget + TimeSpan.FromSeconds(1));
            });
            long ready = h.Clock.GetTimestamp();
            QueuedReply reply;
            Assert.True(h.Requests.TryDequeueSend(out reply));
            Assert.Equal(ChannelReplyStatus.Answered, reply.Reply.Status);
            Assert.Equal("r2", reply.Reply.RequestId);
            Assert.Equal(ready, reply.Cut.EntryTimestamp);
            Assert.Equal(ExchangeBudget, reply.Cut.Bound);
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
            Assert.Equal(h.Clock.GetTimestamp(), reply.Cut.EntryTimestamp);
            Assert.NotEqual(88, reply.Cut.EntryTimestamp);
            var truncated = new Harness();
            truncated.Serve();
            ReleaseAnswer refused = new PayloadCodec(4096).DecodeReleaseAnswer(truncated.Receive(Frame(ChannelFrameKind.AwaitRelease, "r6", Cut(PayloadVectors.AwaitReleaseT, PayloadVectors.AwaitReleaseTerminalIdentityOffset + 4)), 88).Reply.Payload);
            Assert.Equal(ReleaseStatus.Refused, refused.Status);
            Assert.Empty(truncated.Run.Releases);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use the last admitted reply and the next UTF-16 unit at the published frame bound.
        //◇   Because:    32,750 units fill the frame. The next unit costs two bytes and still fits the payload codec,
        //◇               isolating the whole-envelope refusal.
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

        //◇ CiteReliedOnFact:
        //◇   Source:     Hand-written envelope.
        //◇   Fact:       Undelivered (5), ID r2, absent payload (-1).
        private static readonly byte[] UndeliveredR2 = { 0x05, 0x02, 0x00, 0x00, 0x00, 0x72, 0x00, 0x32, 0x00, 0xFF, 0xFF, 0xFF, 0xFF };

        [Fact]
        public void OverTheRealConnectionAndClient_ADispatchedOversizeAnswerArrivesUndelivered_BesideABoundedAnsweredTwin()
        {
            var clock = new FakeTimeProvider(new DateTimeOffset(2026, 10, 26, 4, 0, 0, TimeSpan.Zero));
            var host = new ScriptedTransport();
            var requests = new OutstandingRequests();
            var run = new ScriptedRunControl();
            var server = new RuntimeChannelServer(run, new ScriptedObservation(), host, requests, new RunnerConnection(host, requests, 100, clock), new PayloadCodec(100), 100, "endpoint-1", ExchangeBudget, clock);
            RunRealConnectionCase(server, host, requests, run, () =>
            {
                Assert.Equal(ServeAnswer.Serving, server.StartServing(new ServeRequest(Peer, "digest-1"), CancellationToken.None));
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Use the literal timeout-free Execute to reach the reply side.
                //◇   Because:    85 payload bytes and a 13-byte envelope total 98, below the 100-byte cap. The 93-byte
                //◇               timeout-bearing payload would fail at 106 before transport.
                Assert.Equal(85, PayloadVectors.ExecuteNoTimeout.Length);
                Assert.True(85 + (9 + 2 * 2) <= 100);
                //◇ CiteReliedOnFact:
                //◇   Source:     Literal reply-size arithmetic.
                //◇   Fact:       23 payload bytes plus 13 for the envelope and 64 for 32 UTF-16 units total 100.
                //◇               One more unit exceeds the bound by two.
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
                Assert.True(SpinWait.SpinUntil(() => requests.IsClosed, ScriptedTransport.Watchdog));
            });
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
            RunRealConnectionCase(server, transport, requests, run, () =>
            {
                run.BoundaryGate.Reset();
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
                Assert.False(requests.IsClosed);
                Assert.Equal(ServeRetireAnswer.Owed, server.Retire(new ServeRetireRequest(TimeSpan.Zero),
                    CancellationToken.None));
                Assert.Empty(run.Retires);
                run.BoundaryGate.Set();
                Assert.True(SpinWait.SpinUntil(() => requests.IsClosed, ScriptedTransport.Watchdog));
            });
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
            RunRealConnectionCase(server, transport, requests, run, () =>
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
            });
            Assert.Single(run.Boundaries);
            Assert.Single(run.Retires);
        }

        //◆ Scope: The setup helper preserves an early failure without inventing closure work on an unstarted server.
        [Fact]
        public void RealConnectionCase_PreservesTheOriginalFailure_WhenAcceptNeverStarted()
        {
            var clock = new FakeTimeProvider();
            var transport = new ScriptedTransport();
            var requests = new OutstandingRequests();
            var run = new ScriptedRunControl();
            var server = new RuntimeChannelServer(run, new ScriptedObservation(), transport, requests,
                new RunnerConnection(transport, requests, 4096, clock), new PayloadCodec(4096), 4096,
                "endpoint-1", ExchangeBudget, clock);
            var primary = new InvalidOperationException("case setup stopped before StartServing");
            Exception observed = Record.Exception(() => RunRealConnectionCase(server, transport, requests, run,
                () => throw primary));
            Assert.Same(primary, observed);
            Assert.False(transport.AcceptEntered.IsSet);
            Assert.True(requests.IsClosed);
            Assert.Single(run.Retires);
        }

        //◇ Scope: Owns started connection work and signal disposal, including an early failure before serving.
        private static void RunRealConnectionCase(RuntimeChannelServer server, ScriptedTransport transport,
            OutstandingRequests requests, ScriptedRunControl run, Action check)
        {
            var failures = new List<Exception>();
            try { check(); }
            catch (Exception error) { failures.Add(error); }
            run.ExecuteGate.Set();
            run.ActivateGate.Set();
            run.EndGate.Set();
            run.ReleaseGate.Set();
            run.BoundaryGate.Set();
            if (transport.AcceptEntered.IsSet)
            {
                if (!requests.IsClosed) transport.QueueRead(TransportStatus.Disconnected, null);
                if (!SpinWait.SpinUntil(() => requests.IsClosed, ScriptedTransport.Watchdog))
                    failures.Add(new TimeoutException("the real connection did not close admission after loss"));
                if (!SpinWait.SpinUntil(() => !requests.DispatchActing, ScriptedTransport.Watchdog))
                    failures.Add(new TimeoutException("the real connection dispatch did not finish after release"));
            }
            bool retired = false;
            try
            {
                using (var watchdog = new CancellationTokenSource(ScriptedTransport.Watchdog))
                {
                    ServeRetireAnswer answer = server.Retire(new ServeRetireRequest(TimeSpan.FromHours(1)),
                        watchdog.Token);
                    retired = answer == ServeRetireAnswer.Retired;
                    Assert.Equal(ServeRetireAnswer.Retired, answer);
                }
            }
            catch (Exception error) { failures.Add(error); }
            if (retired)
            {
                if (run.HoldFailure != null) failures.Add(run.HoldFailure);
                if (transport.HoldFailure != null) failures.Add(transport.HoldFailure);
                foreach (ManualResetEventSlim signal in new[] { run.ExecuteGate, run.ExecuteEntered,
                    run.ActivateGate, run.ActivateEntered, run.EndGate, run.EndEntered, run.ReleaseGate,
                    run.ReleaseEntered, run.BoundaryGate, run.BoundaryReported, transport.WriteGate,
                    transport.AcceptGate, transport.AcceptEntered, transport.WriteEntered, transport.CloseGate,
                    transport.CloseEntered, transport.CancellationNotified })
                {
                    try { signal.Dispose(); }
                    catch (Exception error) { failures.Add(error); }
                }
            }
            if (failures.Count == 1) ExceptionDispatchInfo.Capture(failures[0]).Throw();
            if (failures.Count > 1) throw new AggregateException(failures);
        }

        private static void RunHeldDispatch(Harness harness, ManualResetEventSlim gate, Action dispatch,
            Action<Thread> check)
        {
            Exception primary = null, caller = null;
            var receiving = new Thread(() =>
            {
                try { dispatch(); }
                catch (Exception error) { caller = error; }
            });
            receiving.Start();
            try { check(receiving); }
            catch (Exception error) { primary = error; }
            gate.Set();
            if (!receiving.Join(ScriptedTransport.Watchdog))
                caller = new InvalidOperationException("the held server dispatch did not join after release");
            else if (caller == null) caller = harness.Run.HoldFailure;
            if (primary != null && caller != null) throw new AggregateException(primary, caller);
            if (caller != null) ExceptionDispatchInfo.Capture(caller).Throw();
            if (primary != null) ExceptionDispatchInfo.Capture(primary).Throw();
        }

        //◆ Scope:
        //◆   Covers:     A substituted connection opening a request and invoking the captured onRequest on the case
        //◆               thread.
        //◆   Excludes:   A native reader or pipe.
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

            internal void Lose(ConnectionLossKind kind = ConnectionLossKind.TransportLost)
            {
                OnLoss(new ConnectionLoss(kind, 9));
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
            internal TimeSpan HoldBound = ScriptedTransport.Watchdog;
            internal Exception HoldFailure;
            internal RunActivationAnswer ActivateAnswer = new RunActivationAnswer(RunActivationStatus.Activated, null, null, RefusalExplanation.None);
            internal LineAnswer LineAnswer = new LineAnswer(LineStatus.Unestablished, "m", ContinuationKind.Stop, null, TerminalPersistence.NotApplicable);
            internal EndAnswer EndAnswer = new EndAnswer(EndStatus.Owed, null, true, ImmutableArray<ReleaseBlocker>.Empty, null);
            internal RunRetireStatus RetireAnswer = RunRetireStatus.Retired;
            internal ReleaseAnswer ReleaseAnswer = new ReleaseAnswer(ReleaseStatus.Released, ImmutableArray<ReleaseBlocker>.Empty, null);
            //◆ Invariant:    Every rendezvous gate starts set, so an ungated case is unaffected. A case that resets
            //◆               one holds that call inside run control, outside this substitute's record lock.
            internal readonly ManualResetEventSlim ExecuteGate = new ManualResetEventSlim(true);
            internal readonly ManualResetEventSlim ExecuteEntered = new ManualResetEventSlim(false);
            internal readonly ManualResetEventSlim ActivateGate = new ManualResetEventSlim(true);
            internal readonly ManualResetEventSlim ActivateEntered = new ManualResetEventSlim(false);
            internal readonly ManualResetEventSlim EndGate = new ManualResetEventSlim(true);
            internal readonly ManualResetEventSlim EndEntered = new ManualResetEventSlim(false);
            internal readonly ManualResetEventSlim ReleaseGate = new ManualResetEventSlim(true);
            internal readonly ManualResetEventSlim ReleaseEntered = new ManualResetEventSlim(false);
            internal readonly ManualResetEventSlim BoundaryGate = new ManualResetEventSlim(true);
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
                }
                ActivateEntered.Set();
                AwaitHold(ActivateGate, "Activate");
                return ActivateAnswer;
            }

            public LineAnswer Execute(ExecuteRequest request, CancellationToken cancellation)
            {
                lock (_gate)
                {
                    Calls++;
                    Lines.Add(request);
                }
                ExecuteEntered.Set();
                AwaitHold(ExecuteGate, "Execute");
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
                AwaitHold(BoundaryGate, "ObserveBoundary");
                if (ThrowOnBoundary) throw new InvalidOperationException("scripted report failure");
                return ObservationAnswer.Recorded;
            }

            public EndAnswer End(EndRequest request, CancellationToken cancellation)
            {
                lock (_gate)
                {
                    Calls++;
                    Ends.Add(request);
                }
                EndEntered.Set();
                AwaitHold(EndGate, "End");
                return EndAnswer;
            }

            public ReleaseAnswer AwaitRelease(AwaitReleaseRequest request, CancellationToken cancellation)
            {
                lock (_gate)
                {
                    Calls++;
                    Releases.Add(request);
                }
                ReleaseEntered.Set();
                AwaitHold(ReleaseGate, "AwaitRelease");
                return ReleaseAnswer;
            }

            private void AwaitHold(ManualResetEventSlim gate, string operation)
            {
                if (gate.Wait(HoldBound)) return;
                HoldFailure = new TimeoutException("the scripted run-control " + operation + " hold was not released");
                throw HoldFailure;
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
