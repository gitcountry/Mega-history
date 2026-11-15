//◆ Scope: Checks fixture startup, acknowledged activation, rows, end/release and retirement.
using System;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestRunnerIntegration.Connects_FitSharpToRuntime;
using Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests;
using Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Launches_PrivateRuntimeHost;
using Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Serves_FitSharpFixture;
using Microsoft.Extensions.Time.Testing;
using Xunit;
using FixtureFactory = Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Serves_FitSharpFixture.UnitFactory;

namespace Mega.Tests.TestRunnerIntegration.Connects_FitSharpToRuntime.Serves_FitSharpFixture
{
    public sealed class FixtureEndpointUnitTest
    {
        private static readonly ProcessRef Host = new ProcessRef(4242, new DateTimeOffset(2026, 10, 26, 8, 0, 0, TimeSpan.Zero), null);
        private static readonly ProcessRef Runner = new ProcessRef(2718, new DateTimeOffset(2026, 10, 26, 7, 0, 0, TimeSpan.FromHours(2)), null);
        private static readonly LaunchBootstrap Bootstrap = new LaunchBootstrap("pipe-d2", "credential-d2", "digest-d2");
        private static readonly ExecutionBinding E1 = new ExecutionBinding(new StorageRoot("root"), "e1", "a1");
        private static readonly TimeSpan Budget = TimeSpan.FromSeconds(30);

        [Fact]
        public void EndExecution_NamesLifecycleFaultWithoutInventingLineFactRefusal_AndAHealthyPeerReleases()
        {
            var c = new Case();
            c.Activated();
            c.Answer(new EndAnswer(EndStatus.Owed, null, true, ImmutableArray.Create(ReleaseBlocker.LifecycleFault), null));
            c.Answer(new ReleaseAnswer(ReleaseStatus.Owed, ImmutableArray.Create(ReleaseBlocker.LifecycleFault), null));
            c.Answer(new ReleaseAnswer(ReleaseStatus.Owed, ImmutableArray.Create(ReleaseBlocker.LifecycleFault), null));
            c.Answer(new ReleaseAnswer(ReleaseStatus.Released, ImmutableArray<ReleaseBlocker>.Empty, null));
            c.Pause.OnPause = () => c.Clock.Advance(TimeSpan.FromSeconds(15));
            ScriptEndAnswer answer = c.Subject.EndExecution(new ScriptEndRequest(Budget), CancellationToken.None);
            Assert.Equal(ScriptEndStatus.Expired, answer.Status);
            Assert.Contains("LifecycleFault", answer.Message);
            Assert.DoesNotContain("LineFactRefused", answer.Message);
            Assert.Equal(PredecessorStanding.Unreleased, c.Gate.Read().Standing);
            Assert.Equal(1, c.Channel.PendingReplies);
            Assert.Equal(ScriptRetireAnswer.Retired, c.Subject.Retire(new ScriptRetireRequest(Budget), CancellationToken.None));

            var healthy = new Case();
            healthy.Activated();
            healthy.ReleasedEnd();
            Assert.Equal(ScriptEndStatus.Released, healthy.Subject.EndExecution(new ScriptEndRequest(Budget), CancellationToken.None).Status);
            Assert.Equal(PredecessorStanding.None, healthy.Gate.Read().Standing);
        }

        private sealed class Case
        {
            internal readonly FakeTimeProvider Clock;
            internal readonly ScriptedChannel Channel = new ScriptedChannel();
            internal readonly ScriptedLaunch Launch = new ScriptedLaunch();
            internal readonly RecordingCodec Codec = new RecordingCodec();
            internal readonly CountingPause Pause = new CountingPause();
            internal readonly NextTestGate Gate;
            internal readonly FixtureEndpoint Subject;

            //◇ JustifyNonobviousChoice:
            //◇   Choice:     A supplied arming clock composes the subject through the production factory.
            //◇   Because:    That factory builds the shipping retry pause on that clock, so a case can drive the
            //◇               real wait. Every other case keeps the counted substitute.
            internal Case(NextTestGate gate = null, TimerSignallingClock paced = null)
            {
                Clock = paced ?? new FakeTimeProvider(new DateTimeOffset(2026, 10, 26, 12, 0, 0, TimeSpan.Zero));
                Gate = gate ?? (NextTestGate)FixtureFactory.CreateGate();
                Launch.StartAnswer = new RuntimeLaunchAnswer(RuntimeLaunchStatus.Started, Host, Runner, new ChannelBinding(Bootstrap, Host));
                Subject = paced == null
                    ? new FixtureEndpoint(Channel, Launch, Codec, Gate, Pause, Clock)
                    : (FixtureEndpoint)FixtureFactory.CreateFixture(Channel, Launch, Codec, Gate, Clock);
            }

            internal StartRuntimeAnswer Start()
            {
                return Subject.StartOwnedRuntime(new StartRuntimeRequest("script-1", Budget, Bootstrap), CancellationToken.None);
            }

            internal ScriptActivateAnswer Activate(string invocation = "inv-1", string duration = null, string soft = null,
                TimeSpan? releaseBudget = null, TimeSpan? loginStepTimeout = null)
            {
                return Subject.Activate(new ScriptActivateRequest(invocation, new ExternalReferences("run", "test", "1"),
                    duration, soft, Budget, releaseBudget ?? Budget, loginStepTimeout), CancellationToken.None);
            }

            internal void Answer(RunActivationAnswer answer)
            {
                Channel.Queue(frame => Reply(frame, Codec.EncodeActivationAnswer(answer)));
            }

            internal void Answer(LineAnswer answer)
            {
                Channel.Queue(frame => Reply(frame, Codec.EncodeLineAnswer(answer)));
            }

            internal void Answer(EndAnswer answer)
            {
                Channel.Queue(frame => Reply(frame, Codec.EncodeEndAnswer(answer)));
            }

            internal void Answer(ReleaseAnswer answer)
            {
                Channel.Queue(frame => Reply(frame, Codec.EncodeReleaseAnswer(answer)));
            }

            internal void Status(ChannelReplyStatus status)
            {
                Channel.Queue(frame => new ChannelReply(status, frame.RequestId, default(ImmutableArray<byte>)));
            }

            internal void Activated(TimeSpan? loginStepTimeout = null)
            {
                Start();
                Answer(new RunActivationAnswer(RunActivationStatus.Activated, E1, FrozenPolicyKind.Unavailable, RefusalExplanation.None));
                Assert.Equal(ScriptActivateStatus.Activated, Activate(loginStepTimeout: loginStepTimeout).Status);
            }

            internal void ReleasedEnd()
            {
                Answer(new EndAnswer(EndStatus.TerminalReported, Terminal(), true, ImmutableArray<ReleaseBlocker>.Empty, null));
                Answer(new ReleaseAnswer(ReleaseStatus.Released, ImmutableArray<ReleaseBlocker>.Empty, null));
            }

            internal ChannelFrameKind[] Kinds()
            {
                return Channel.Sent.Select(frame => frame.Kind).ToArray();
            }
        }

        private static ChannelReply Reply(ChannelFrame frame, ImmutableArray<byte> payload)
        {
            return new ChannelReply(ChannelReplyStatus.Answered, frame.RequestId, payload);
        }

        private static TerminalSnapshot Terminal()
        {
            return new TerminalSnapshot("t-1", TerminalOutcome.Failed, 3, 1, null, new TerminalBasis(BasisKind.Command, "f-1"));
        }

        private static ScriptRowRequest Row(params string[] cells)
        {
            return new ScriptRowRequest(4, ImmutableArray.Create(cells), "g", "p", Budget);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Hold the predecessor's origin writer, then release it inside the activation's own cut,
        //◇               keep it held to expiry, withdraw during one exchange, and answer with a bound shape.
        //◇   Because:    Each arm fixes one duty the status alone does not: the re-ask is paced on the original
        //◇               cut and admits exactly one activation, an expiry keeps the runner's one-shot words, a
        //◇               withdrawal sends nothing further, and a reply carrying a binding, a policy or a
        //◇               refusal is refused rather than waited on.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Drive the two paced arms by advancing the arming clock from this thread.
        //◇   Because:    The asking thread is inside the shipping pause's own clock wait, and no wall-clock
        //◇               wait decides the case.
        [Fact]
        public void Activate_PacesAndReAsksAHeldPredecessorWriterOnItsOwnCut_AdmittingOneActivationOnlyOnAnActualRelease()
        {
            var e2 = new ExecutionBinding(new StorageRoot("root"), "e2", "a2");
            var released = (NextTestGate)FixtureFactory.CreateGate();
            new Case(released).Activated();
            var paced = new TimerSignallingClock();
            var admitted = new Case(released, paced);
            admitted.Start();
            admitted.Answer(WriterBusy());
            admitted.Answer(WriterBusy());
            admitted.Answer(new RunActivationAnswer(RunActivationStatus.Activated, e2, null, RefusalExplanation.None));
            ScriptActivateAnswer answer = null;
            var asking = new Thread(() => answer = admitted.Activate("inv-2"));
            asking.Start();
            Assert.True(paced.TimerCreated.Wait(TimeSpan.FromSeconds(20)));
            Assert.Equal(1, admitted.Channel.Sent.Count);
            paced.TimerCreated.Reset();
            paced.Advance(TimeSpan.FromMilliseconds(100));
            Assert.True(paced.TimerCreated.Wait(TimeSpan.FromSeconds(20)));
            Assert.Equal(2, admitted.Channel.Sent.Count);
            paced.Advance(TimeSpan.FromMilliseconds(100));
            Assert.True(asking.Join(TimeSpan.FromSeconds(20)));
            Assert.Equal(ScriptActivateStatus.Activated, answer.Status);
            Assert.Equal("e2", answer.ExecutionId);
            Assert.Equal(3, admitted.Channel.Sent.Count);
            Assert.All(admitted.Channel.Sent, frame => Assert.Equal(ChannelFrameKind.Activate, frame.Kind));
            Assert.All(admitted.Channel.Sent, frame => Assert.Equal(admitted.Channel.Sent[0].Payload.ToArray(), frame.Payload.ToArray()));
            Assert.Equal(3, admitted.Channel.Sent.Select(frame => frame.RequestId).Distinct().Count());
            RunnerPredecessor held = admitted.Gate.Read();
            Assert.Equal("inv-2", held.InvocationId);
            Assert.Equal("e2", held.Execution.ExecutionId);
            Assert.True(held.ActivationAcknowledged);
            Assert.Null(held.ReportedTerminalIdentity);
            ScriptActivateAnswer again = admitted.Activate("inv-2");
            Assert.Equal(ScriptActivateStatus.Failed, again.Status);
            Assert.Contains("already asked", again.Message);
            Assert.Equal(3, admitted.Channel.Sent.Count);

            var kept = (NextTestGate)FixtureFactory.CreateGate();
            new Case(kept).Activated();
            var slow = new TimerSignallingClock();
            var waiting = new Case(kept, slow);
            waiting.Start();
            waiting.Answer(WriterBusy());
            waiting.Answer(WriterBusy());
            waiting.Answer(WriterBusy());
            ScriptActivateAnswer expired = null;
            var holding = new Thread(() => expired = waiting.Subject.Activate(new ScriptActivateRequest("inv-3",
                new ExternalReferences("run", "test", "1"), null, null, TimeSpan.FromMilliseconds(250), Budget),
                CancellationToken.None));
            holding.Start();
            for (int armed = 0; armed < 2; armed++)
            {
                Assert.True(slow.TimerCreated.Wait(TimeSpan.FromSeconds(20)));
                slow.TimerCreated.Reset();
                slow.Advance(TimeSpan.FromMilliseconds(100));
            }
            Assert.True(slow.TimerCreated.Wait(TimeSpan.FromSeconds(20)));
            slow.Advance(TimeSpan.FromMilliseconds(50));
            Assert.True(holding.Join(TimeSpan.FromSeconds(20)));
            Assert.Equal(ScriptActivateStatus.PredecessorUnsettled, expired.Status);
            Assert.Equal("the runner's earlier execution is not settled", expired.Message);
            Assert.Null(expired.ExecutionId);
            Assert.Equal(3, waiting.Channel.Sent.Where(frame => frame.Kind == ChannelFrameKind.Activate).Count());
            Assert.Equal(0, waiting.Channel.PendingReplies);
            RunnerPredecessor older = kept.Read();
            Assert.Equal("inv-1", older.InvocationId);
            Assert.Equal("e1", older.Execution.ExecutionId);
            Assert.True(older.ActivationAcknowledged);

            using (var withdrawal = new CancellationTokenSource())
            {
                var leaving = new Case();
                leaving.Start();
                leaving.Channel.Queue(frame =>
                {
                    withdrawal.Cancel();
                    return Reply(frame, leaving.Codec.EncodeActivationAnswer(WriterBusy()));
                });
                ScriptActivateAnswer cancelled = leaving.Subject.Activate(new ScriptActivateRequest("inv-4",
                    new ExternalReferences("run", "test", "1"), null, null, Budget, Budget), withdrawal.Token);
                Assert.Equal(ScriptActivateStatus.Cancelled, cancelled.Status);
                Assert.Contains("withdrawn", cancelled.Message);
                Assert.Equal(1, leaving.Channel.Sent.Where(frame => frame.Kind == ChannelFrameKind.Activate).Count());
                Assert.Equal(1, leaving.Pause.Pauses);
            }

            foreach (RunActivationAnswer malformed in new[]
                { new RunActivationAnswer(RunActivationStatus.PredecessorWriterBusy, e2, null, RefusalExplanation.None),
                    new RunActivationAnswer(RunActivationStatus.PredecessorWriterBusy, null, FrozenPolicyKind.Resolved, RefusalExplanation.None),
                    new RunActivationAnswer(RunActivationStatus.PredecessorWriterBusy, null, null, RefusalExplanation.Conflict) })
            {
                var shaped = (NextTestGate)FixtureFactory.CreateGate();
                new Case(shaped).Activated();
                var refusing = new Case(shaped);
                refusing.Start();
                refusing.Answer(malformed);
                ScriptActivateAnswer failed = refusing.Activate("inv-5");
                Assert.Equal(ScriptActivateStatus.Failed, failed.Status);
                Assert.Contains("malformed", failed.Message);
                Assert.Equal(0, refusing.Pause.Pauses);
                RunnerPredecessor unchanged = shaped.Read();
                Assert.Equal("inv-1", unchanged.InvocationId);
                Assert.Equal("e1", unchanged.Execution.ExecutionId);
            }
        }

        private static RunActivationAnswer WriterBusy()
        {
            return new RunActivationAnswer(RunActivationStatus.PredecessorWriterBusy, null, null, RefusalExplanation.None);
        }

        [Fact]
        public void Construction_RefusesAGateThisUnitDidNotMake()
        {
            Assert.Throws<ArgumentException>(() => new FixtureEndpoint(new ScriptedChannel(), new ScriptedLaunch(), new RecordingCodec(), new ForeignGate(), new CountingPause(), new FakeTimeProvider()));
        }

        private sealed class ForeignGate : IRunnerGate
        {
        }

        [Fact]
        public void StartOwnedRuntime_LaunchesThenConnectsTheReturnedBindingWithinOneCut_AndAnswersStartedWithTheHost()
        {
            var c = new Case();
            long before = c.Clock.GetTimestamp();
            StartRuntimeAnswer answer = c.Start();
            Assert.Equal(StartRuntimeStatus.Started, answer.Status);
            Assert.Same(Host, answer.Host);
            Assert.Equal("script-1", c.Launch.StartScript);
            Assert.Same(Bootstrap, c.Launch.StartBootstrap);
            Assert.Same(c.Launch.StartAnswer.Binding, c.Channel.ConnectBinding);
            Assert.Equal(before, c.Launch.StartCut.EntryTimestamp);
            Assert.Equal(Budget, c.Launch.StartCut.Bound);
            Assert.Equal(before, c.Channel.ConnectCut.EntryTimestamp);
            Assert.Equal(0, c.Channel.CloseCalls);
            Assert.Equal(0, c.Launch.RetireCalls);
        }

        [Fact]
        public void StartOwnedRuntime_ThatDidNotLaunch_ConnectsNothing_ClosesAndObservesTheLaunchRetire()
        {
            var c = new Case();
            c.Launch.StartAnswer = new RuntimeLaunchAnswer(RuntimeLaunchStatus.Expired, null, null, null);
            StartRuntimeAnswer answer = c.Start();
            Assert.Equal(StartRuntimeStatus.Expired, answer.Status);
            Assert.Null(answer.Host);
            Assert.Equal(0, c.Channel.ConnectCalls);
            Assert.Equal(1, c.Channel.CloseCalls);
            Assert.Equal(1, c.Launch.RetireCalls);
            Assert.Equal(ScriptActivateStatus.Disconnected, c.Activate().Status);
            Assert.Empty(c.Channel.Sent);
            Assert.Equal(1, c.Channel.CloseCalls);
            Assert.Equal(1, c.Launch.RetireCalls);
            Assert.Equal(PredecessorStanding.None, c.Gate.Read().Standing);
        }

        [Fact]
        public void StartOwnedRuntime_WhoseConnectFails_KeepsTheHost_ClosesAndObservesTheLaunchRetire_WithoutKillingIt()
        {
            foreach (var shape in new[] { Tuple.Create(ChannelConnectAnswer.Refused, StartRuntimeStatus.Failed), Tuple.Create(ChannelConnectAnswer.Expired, StartRuntimeStatus.Expired), Tuple.Create(ChannelConnectAnswer.Unavailable, StartRuntimeStatus.Failed) })
            {
                var c = new Case();
                c.Channel.ConnectAnswer = shape.Item1;
                StartRuntimeAnswer answer = c.Start();
                Assert.Equal(shape.Item2, answer.Status);
                Assert.Same(Host, answer.Host);
                Assert.Equal(1, c.Channel.CloseCalls);
                Assert.Equal(1, c.Launch.RetireCalls);
            }
        }

        [Fact]
        public void Activate_SendsTheLaunchRunnerAndAnOpenGateAsNoPredecessor_AndLatchesTheAcknowledgementOnActivated()
        {
            var c = new Case();
            c.Start();
            c.Answer(new RunActivationAnswer(RunActivationStatus.Activated, E1, null, RefusalExplanation.None));
            ScriptActivateAnswer answer = c.Activate("inv-1", "120", "3");
            Assert.Equal(ScriptActivateStatus.Activated, answer.Status);
            Assert.Equal("e1", answer.ExecutionId);
            ChannelFrame frame = c.Channel.Sent.Single();
            Assert.Equal(ChannelFrameKind.Activate, frame.Kind);
            RunActivationRequest sent = c.Codec.DecodeActivate(frame.Payload, c.Channel.SendCuts[0]);
            Assert.Equal("inv-1", sent.InvocationId);
            Assert.Same(Runner, sent.Runner);
            Assert.Same(c.Launch.StartAnswer.Runner, sent.Runner);
            Assert.Equal(PredecessorStanding.None, sent.Predecessor.Standing);
            Assert.Null(sent.Predecessor.InvocationId);
            Assert.False(sent.Predecessor.ActivationAcknowledged);
            Assert.True(sent.DurationOverridden);
            Assert.Equal(TimeSpan.FromSeconds(120), sent.Duration);
            Assert.True(sent.SoftMaximumOverridden);
            Assert.Equal(3, sent.SoftMaximum);
            Assert.Equal("run", sent.ExternalReferences.Run);
            RunnerPredecessor held = c.Gate.Read();
            Assert.Equal("inv-1", held.InvocationId);
            Assert.Equal("e1", held.Execution.ExecutionId);
            Assert.True(held.ActivationAcknowledged);
            Assert.Same(Host, held.Host);
        }

        [Fact]
        public void Activate_RetriesUncertainUnavailableAndExpiredWithTheSameRequest_ThenLatchesTheSuccessfulRetry()
        {
            var c = new Case();
            c.Start();
            c.Answer(new RunActivationAnswer(RunActivationStatus.Uncertain, null, null, RefusalExplanation.None));
            c.Answer(new RunActivationAnswer(RunActivationStatus.Unavailable, E1, null, RefusalExplanation.None));
            c.Answer(new RunActivationAnswer(RunActivationStatus.Expired, E1, null, RefusalExplanation.None));
            c.Answer(new RunActivationAnswer(RunActivationStatus.Existing, E1, FrozenPolicyKind.Unavailable, RefusalExplanation.None));
            Assert.Equal(ScriptActivateStatus.Activated, c.Activate().Status);
            Assert.Equal(4, c.Channel.Sent.Count);
            Assert.Equal(3, c.Pause.Pauses);
            Assert.All(c.Channel.Sent, frame => Assert.Equal(c.Channel.Sent[0].Payload.ToArray(), frame.Payload.ToArray()));
            Assert.Equal(4, c.Channel.Sent.Select(frame => frame.RequestId).Distinct().Count());
            Assert.True(c.Gate.Read().ActivationAcknowledged);
        }

        [Fact]
        public void Activate_OnAClosedGate_NamesTheEarlierPredecessorWithItsLatch_AndAnswersPredecessorUnsettled()
        {
            var e2 = new ExecutionBinding(new StorageRoot("root"), "e2", "a2");
            foreach (ExecutionBinding carried in new[] { null, e2 })
            {
                var shared = (NextTestGate)FixtureFactory.CreateGate();
                var first = new Case(shared);
                first.Activated();
                var second = new Case(shared);
                second.Start();
                second.Answer(new RunActivationAnswer(RunActivationStatus.PredecessorUnsettled, carried, null, RefusalExplanation.None));
                second.Answer(new EndAnswer(EndStatus.Refused, null, true, ImmutableArray<ReleaseBlocker>.Empty, null));
                second.Answer(new ReleaseAnswer(ReleaseStatus.Refused, ImmutableArray<ReleaseBlocker>.Empty, null));
                ScriptActivateAnswer answer = second.Activate("inv-2");
                Assert.Equal(ScriptActivateStatus.PredecessorUnsettled, answer.Status);
                Assert.Null(answer.ExecutionId);
                Assert.Equal(new[] { ChannelFrameKind.Activate, ChannelFrameKind.Retire }, second.Kinds());
                Assert.Equal(2, second.Channel.PendingReplies);
                Assert.Equal(1, second.Channel.CloseCalls);
                Assert.Equal(1, second.Launch.RetireCalls);
                RunActivationRequest sent = second.Codec.DecodeActivate(second.Channel.Sent[0].Payload, second.Channel.SendCuts[0]);
                Assert.Equal(PredecessorStanding.Unreleased, sent.Predecessor.Standing);
                Assert.Equal("inv-1", sent.Predecessor.InvocationId);
                Assert.Equal("e1", sent.Predecessor.Execution.ExecutionId);
                Assert.True(sent.Predecessor.ActivationAcknowledged);
                RunnerPredecessor held = shared.Read();
                Assert.Equal(PredecessorStanding.Unreleased, held.Standing);
                Assert.Equal("inv-1", held.InvocationId);
                Assert.Equal("e1", held.Execution.ExecutionId);
                Assert.True(held.ActivationAcknowledged);
            }
        }

        [Fact]
        public void Activate_WithAMalformedOverride_FailsNamingTheField_BeforeAnyFrameOrGateChange()
        {
            foreach (var shape in new[] { Tuple.Create("1.5", (string)null, "DurationOverride"), Tuple.Create("-1", (string)null, "DurationOverride"), Tuple.Create("", (string)null, "DurationOverride"), Tuple.Create((string)null, "x", "SoftMaximumOverride"), Tuple.Create((string)null, "99999999999", "SoftMaximumOverride") })
            {
                var c = new Case();
                c.Start();
                ScriptActivateAnswer answer = c.Activate("inv-1", shape.Item1, shape.Item2);
                Assert.Equal(ScriptActivateStatus.Failed, answer.Status);
                Assert.Contains(shape.Item3, answer.Message);
                Assert.Equal(new[] { ChannelFrameKind.Retire }, c.Kinds());
                Assert.Equal(PredecessorStanding.None, c.Gate.Read().Standing);
            }
            var unencodable = new Case();
            unencodable.Start();
            unencodable.Codec.ActivateExceedsTheFrameBound = true;
            ScriptActivateAnswer cannotEncode = unencodable.Activate();
            Assert.Equal(ScriptActivateStatus.Failed, cannotEncode.Status);
            Assert.Contains("cannot be encoded", cannotEncode.Message);
            Assert.Equal(new[] { ChannelFrameKind.Retire }, unencodable.Kinds());
            Assert.Equal(PredecessorStanding.None, unencodable.Gate.Read().Standing);
            var plain = new Case();
            plain.Start();
            plain.Answer(new RunActivationAnswer(RunActivationStatus.Activated, E1, null, RefusalExplanation.None));
            Assert.Equal(ScriptActivateStatus.Activated, plain.Activate("inv-1", "0", "0").Status);
            RunActivationRequest sent = plain.Codec.DecodeActivate(plain.Channel.Sent.Single().Payload, plain.Channel.SendCuts[0]);
            Assert.True(sent.DurationOverridden);
            Assert.Equal(TimeSpan.Zero, sent.Duration);
            Assert.True(sent.SoftMaximumOverridden);
            Assert.Equal(0, sent.SoftMaximum);
        }

        [Fact]
        public void Activate_RefusedLocallyAfterAStartedAnswer_KeepsItsRefusal_SendsNoActivateOrEnd_LeavesTheGate_AndClosesAndObservesTheLaunchRetire()
        {
            TimeSpan release = TimeSpan.FromSeconds(7);
            foreach (var shape in new[] { Tuple.Create("1.5", (string)null, false, "malformed DurationOverride"), Tuple.Create((string)null, "x", false, "malformed SoftMaximumOverride"), Tuple.Create((string)null, (string)null, true, "cannot be encoded") })
            {
                var shared = (NextTestGate)FixtureFactory.CreateGate();
                new Case(shared).Activated();
                var c = new Case(shared);
                c.Start();
                c.Codec.ActivateExceedsTheFrameBound = shape.Item3;
                ScriptActivateAnswer answer = c.Activate("inv-2", shape.Item1, shape.Item2, release);
                Assert.Equal(ScriptActivateStatus.Failed, answer.Status);
                Assert.Contains(shape.Item4, answer.Message);
                Assert.Null(answer.ExecutionId);
                Assert.Equal(new[] { ChannelFrameKind.Retire }, c.Kinds());
                Assert.Equal(release, c.Channel.SendCuts[0].Bound);
                Assert.Equal(1, c.Channel.SentBeforeFirstClose);
                Assert.Equal(1, c.Channel.CloseCalls);
                Assert.Equal(1, c.Launch.RetireCalls);
                Assert.Equal(release, c.Launch.RetireCut.Bound);
                Assert.Equal(0, c.Pause.Pauses);
                RunnerPredecessor held = shared.Read();
                Assert.Equal(PredecessorStanding.Unreleased, held.Standing);
                Assert.Equal("inv-1", held.InvocationId);
                Assert.Equal("e1", held.Execution.ExecutionId);
                Assert.True(held.ActivationAcknowledged);
                Assert.StartsWith("Refused: ", c.Subject.Execute(Row("ActivateTarget", "#save"), CancellationToken.None).Message);
                ScriptEndAnswer end = c.Subject.EndExecution(new ScriptEndRequest(Budget), CancellationToken.None);
                Assert.Equal(ScriptEndStatus.ReleaseOwed, end.Status);
                Assert.False(end.OutcomeKnown);
                Assert.Equal(new[] { ChannelFrameKind.Retire }, c.Kinds());
                Assert.Equal(PredecessorStanding.Unreleased, shared.Read().Standing);
            }
        }

        [Fact]
        public void Activate_RefusedLocally_WithOwedOrLapsedCleanup_KeepsItsRefusal_AndReportsNeitherActivationNorRelease()
        {
            var owed = new Case();
            owed.Start();
            owed.Channel.CloseAnswer = ChannelCloseAnswer.Owed;
            owed.Launch.RetireAnswer = RuntimeLaunchRetireAnswer.Owed;
            ScriptActivateAnswer refusal = owed.Activate("inv-1", "x");
            Assert.Equal(ScriptActivateStatus.Failed, refusal.Status);
            Assert.Contains("DurationOverride", refusal.Message);
            Assert.Equal(new[] { ChannelFrameKind.Retire }, owed.Kinds());
            Assert.Equal(1, owed.Channel.CloseCalls);
            Assert.Equal(1, owed.Launch.RetireCalls);
            Assert.Equal(PredecessorStanding.None, owed.Gate.Read().Standing);
            Assert.Equal(ScriptRetireAnswer.Owed, owed.Subject.Retire(new ScriptRetireRequest(Budget), CancellationToken.None));
            Assert.Equal(new[] { ChannelFrameKind.Retire }, owed.Kinds());
            Assert.Equal(2, owed.Channel.CloseCalls);
            Assert.Equal(2, owed.Launch.RetireCalls);

            var lapsedLocal = new Case();
            lapsedLocal.Start();
            ScriptActivateAnswer lapsedRefusal = lapsedLocal.Activate("inv-1", null, "x", TimeSpan.Zero);
            Assert.Equal(ScriptActivateStatus.Failed, lapsedRefusal.Status);
            Assert.Contains("SoftMaximumOverride", lapsedRefusal.Message);
            Assert.Equal(new[] { ChannelFrameKind.Retire }, lapsedLocal.Kinds());
            Assert.Equal(1, lapsedLocal.Channel.CloseCalls);
            Assert.Equal(1, lapsedLocal.Launch.RetireCalls);

            var lapsedNamed = new Case();
            lapsedNamed.Start();
            lapsedNamed.Answer(new RunActivationAnswer(RunActivationStatus.Refused, E1, null, RefusalExplanation.Conflict));
            ScriptActivateAnswer refused = lapsedNamed.Activate("inv-1", null, null, TimeSpan.Zero);
            Assert.Equal(ScriptActivateStatus.Refused, refused.Status);
            Assert.Equal(new[] { ChannelFrameKind.Activate, ChannelFrameKind.Retire }, lapsedNamed.Kinds());
            Assert.Equal(1, lapsedNamed.Channel.CloseCalls);
            Assert.Equal(1, lapsedNamed.Launch.RetireCalls);
            RunnerPredecessor held = lapsedNamed.Gate.Read();
            Assert.Equal(PredecessorStanding.Unreleased, held.Standing);
            Assert.Equal("e1", held.Execution.ExecutionId);
            Assert.False(held.ActivationAcknowledged);
        }

        [Fact]
        public void Activate_ThatIsLostOrCancelled_RunsTheStartupFailureExit_KeepsItsOwnStatus_AndAnotherActivateDoesNothing()
        {
            foreach (var shape in new[] { Tuple.Create(ChannelReplyStatus.Disconnected, ScriptActivateStatus.Disconnected), Tuple.Create(ChannelReplyStatus.Cancelled, ScriptActivateStatus.Cancelled) })
            {
                var c = new Case();
                c.Start();
                c.Status(shape.Item1);
                Assert.Equal(shape.Item2, c.Activate().Status);
                Assert.Equal(new[] { ChannelFrameKind.Activate, ChannelFrameKind.Retire }, c.Kinds());
                Assert.Equal(1, c.Channel.CloseCalls);
                Assert.Equal(1, c.Launch.RetireCalls);
                RunnerPredecessor held = c.Gate.Read();
                Assert.Equal(PredecessorStanding.Unreleased, held.Standing);
                Assert.Null(held.Execution);
                Assert.False(held.ActivationAcknowledged);
                Assert.Equal(ScriptActivateStatus.Failed, c.Activate("inv-2").Status);
                Assert.Equal(2, c.Channel.Sent.Count);
                Assert.Equal(1, c.Channel.CloseCalls);
                Assert.Equal(1, c.Launch.RetireCalls);
            }
        }

        [Fact]
        public void Activate_AskedAgainAfterASuccessfulActivation_IsRefusedWithoutRetiringTheLiveExecution()
        {
            var c = new Case();
            c.Activated();
            foreach (string duration in new[] { null, "x" })
            {
                ScriptActivateAnswer duplicate = c.Activate("inv-2", duration);
                Assert.Equal(ScriptActivateStatus.Failed, duplicate.Status);
                Assert.Contains("already asked", duplicate.Message);
            }
            Assert.Equal(new[] { ChannelFrameKind.Activate }, c.Kinds());
            Assert.Equal(0, c.Channel.CloseCalls);
            Assert.Equal(0, c.Launch.RetireCalls);
            RunnerPredecessor held = c.Gate.Read();
            Assert.Equal("inv-1", held.InvocationId);
            Assert.Equal("e1", held.Execution.ExecutionId);
            Assert.True(held.ActivationAcknowledged);
            c.Answer(new LineAnswer(LineStatus.Passed, "ok", ContinuationKind.Continue, null, TerminalPersistence.NotApplicable));
            Assert.True(c.Subject.Execute(Row("EnterText", "#name", "Ada"), CancellationToken.None).Passed);
            c.ReleasedEnd();
            Assert.Equal(ScriptEndStatus.Released, c.Subject.EndExecution(new ScriptEndRequest(Budget), CancellationToken.None).Status);
            Assert.Equal(PredecessorStanding.None, c.Gate.Read().Standing);
        }

        [Fact]
        public void Activate_AnswersWithoutABinding_RunOnlyTheRetireCourse_AndTheGateIsRefinedOnlyByAnAnswerThatNamesOne()
        {
            foreach (var shape in new[]
            {
                Tuple.Create(new RunActivationAnswer(RunActivationStatus.Refused, null, null, RefusalExplanation.Conflict), ScriptActivateStatus.Refused),
                Tuple.Create(new RunActivationAnswer(RunActivationStatus.Refused, null, null, RefusalExplanation.Invalid), ScriptActivateStatus.Refused),
                Tuple.Create(new RunActivationAnswer(RunActivationStatus.Cancelled, null, null, RefusalExplanation.None), ScriptActivateStatus.Cancelled)
            })
            {
                var c = new Case();
                c.Start();
                c.Answer(shape.Item1);
                c.Answer(new EndAnswer(EndStatus.Refused, null, true, ImmutableArray<ReleaseBlocker>.Empty, null));
                ScriptActivateAnswer answer = c.Activate();
                Assert.Equal(shape.Item2, answer.Status);
                Assert.Null(answer.ExecutionId);
                Assert.Equal(new[] { ChannelFrameKind.Activate, ChannelFrameKind.Retire }, c.Kinds());
                Assert.Equal(1, c.Channel.PendingReplies);
                RunnerPredecessor held = c.Gate.Read();
                Assert.Equal(PredecessorStanding.Unreleased, held.Standing);
                Assert.Equal("inv-1", held.InvocationId);
                Assert.Null(held.Execution);
                Assert.False(held.ActivationAcknowledged);
            }
            var asking = new Case();
            asking.Start();
            var seen = new System.Collections.Generic.List<string>();
            asking.Pause.OnPause = () => seen.Add(asking.Gate.Read().Execution == null ? "-" : asking.Gate.Read().Execution.ExecutionId);
            asking.Answer(new RunActivationAnswer(RunActivationStatus.Uncertain, null, null, RefusalExplanation.None));
            asking.Answer(new RunActivationAnswer(RunActivationStatus.Uncertain, E1, FrozenPolicyKind.Resolved, RefusalExplanation.None));
            asking.Answer(new RunActivationAnswer(RunActivationStatus.Existing, E1, FrozenPolicyKind.Resolved, RefusalExplanation.None));
            Assert.Equal(ScriptActivateStatus.Activated, asking.Activate().Status);
            Assert.Equal(new[] { "-", "e1" }, seen.ToArray());
        }

        [Fact]
        public void Activate_PredecessorUnsettledNamingAnEarlierBegunAcquisitionsBinding_KeepsThatGateRefinement_AndRunsOnlyTheRetireCourse()
        {
            var c = new Case();
            c.Start();
            c.Answer(new RunActivationAnswer(RunActivationStatus.Uncertain, E1, null, RefusalExplanation.None));
            c.Answer(new RunActivationAnswer(RunActivationStatus.PredecessorUnsettled, E1, null, RefusalExplanation.None));
            c.Answer(new EndAnswer(EndStatus.Refused, null, true, ImmutableArray<ReleaseBlocker>.Empty, null));
            ScriptActivateAnswer answer = c.Activate();
            Assert.Equal(ScriptActivateStatus.PredecessorUnsettled, answer.Status);
            Assert.Null(answer.ExecutionId);
            Assert.Equal(new[] { ChannelFrameKind.Activate, ChannelFrameKind.Activate, ChannelFrameKind.Retire }, c.Kinds());
            Assert.Equal(1, c.Channel.PendingReplies);
            RunnerPredecessor held = c.Gate.Read();
            Assert.Equal(PredecessorStanding.Unreleased, held.Standing);
            Assert.Equal("inv-1", held.InvocationId);
            Assert.Equal("e1", held.Execution.ExecutionId);
            Assert.False(held.ActivationAcknowledged);
        }

        private static readonly ExecutionBinding E2 = new ExecutionBinding(new StorageRoot("root"), "e2", "a2");
        private static readonly ExecutionBinding E3 = new ExecutionBinding(new StorageRoot("root"), "e3", "a3");

        private static Case WithOlderPredecessor(NextTestGate shared)
        {
            var first = new Case(shared);
            first.Activated();
            return first;
        }

        private static bool NextTestStarts(NextTestGate shared, string invocation)
        {
            var next = new Case(shared);
            next.Start();
            next.Answer(new RunActivationAnswer(RunActivationStatus.Activated, E3, null, RefusalExplanation.None));
            ScriptActivateAnswer answer = next.Activate(invocation);
            return answer.Status == ScriptActivateStatus.Activated && next.Kinds()[0] == ChannelFrameKind.Activate;
        }

        [Fact]
        public void Activate_WhoseFirstReplyIsLostWhileAnOlderPredecessorIsHeld_RefusesEveryOtherInvocation_AndKeepsTheOlderPredecessor()
        {
            var shapes = new System.Collections.Generic.List<Action<Case>>
            {
                c => c.Status(ChannelReplyStatus.Disconnected),
                c => c.Status(ChannelReplyStatus.Cancelled),
                c => c.Status(ChannelReplyStatus.Expired),
                c => c.Status(ChannelReplyStatus.Undelivered),
                c => c.Channel.Queue(frame => Reply(frame, c.Codec.Malformed)),
                c => c.Channel.Queue(frame => Reply(frame, c.Codec.EncodeTimeout(new TimeoutNotice(null, StopStanding.Requested, TerminalPersistence.Unconfirmed, null)))),
                c => c.Answer(new RunActivationAnswer(RunActivationStatus.Activated, null, null, RefusalExplanation.None)),
                c =>
                {
                    c.Answer(new RunActivationAnswer(RunActivationStatus.Uncertain, null, null, RefusalExplanation.None));
                    c.Status(ChannelReplyStatus.Disconnected);
                },
                c =>
                {
                    c.Answer(new RunActivationAnswer(RunActivationStatus.Uncertain, null, null, RefusalExplanation.None));
                    c.Channel.Queue(frame => Reply(frame, c.Codec.EncodeTimeout(new TimeoutNotice(null, StopStanding.Requested, TerminalPersistence.Unconfirmed, null))));
                }
            };
            foreach (Action<Case> lose in shapes)
            {
                var shared = (NextTestGate)FixtureFactory.CreateGate();
                Case first = WithOlderPredecessor(shared);
                var second = new Case(shared);
                second.Start();
                lose(second);
                Assert.NotEqual(ScriptActivateStatus.Activated, second.Activate("inv-2").Status);
                Assert.Equal(ChannelFrameKind.Activate, second.Kinds().First());
                Assert.Equal(ChannelFrameKind.Retire, second.Kinds().Last());
                Assert.Equal(1, second.Kinds().Count(kind => kind == ChannelFrameKind.Retire));
                Assert.DoesNotContain(second.Kinds(), kind => kind == ChannelFrameKind.End || kind == ChannelFrameKind.AwaitRelease);
                Assert.Equal("inv-1", shared.Read().InvocationId);
                Assert.Equal("inv-2", shared.ReadLostActivation());

                var third = new Case(shared);
                third.Start();
                third.Answer(new RunActivationAnswer(RunActivationStatus.Activated, E3, null, RefusalExplanation.None));
                ScriptActivateAnswer refused = third.Activate("inv-3");
                Assert.Equal(ScriptActivateStatus.PredecessorUnsettled, refused.Status);
                Assert.Null(refused.ExecutionId);
                Assert.Contains("reply was lost", refused.Message);
                Assert.Equal(new[] { ChannelFrameKind.Retire }, third.Kinds());
                Assert.Equal(1, third.Channel.PendingReplies);
                Assert.Equal(1, third.Channel.CloseCalls);
                Assert.Equal(1, third.Launch.RetireCalls);
                RunnerPredecessor held = shared.Read();
                Assert.Equal("inv-1", held.InvocationId);
                Assert.Equal("e1", held.Execution.ExecutionId);
                Assert.True(held.ActivationAcknowledged);

                first.ReleasedEnd();
                Assert.Equal(ScriptEndStatus.Released, first.Subject.EndExecution(new ScriptEndRequest(Budget), CancellationToken.None).Status);
                Assert.Equal(PredecessorStanding.None, shared.Read().Standing);
                Assert.False(NextTestStarts(shared, "inv-4"));
                Assert.Equal("inv-2", shared.ReadLostActivation());
            }
        }

        [Fact]
        public void Activate_AfterALostFirstReply_IsUnblockedOnlyByTheLostInvocationsOwnAnswerNamingItsBinding()
        {
            var shared = (NextTestGate)FixtureFactory.CreateGate();
            WithOlderPredecessor(shared);
            var lost = new Case(shared);
            lost.Start();
            lost.Status(ChannelReplyStatus.Disconnected);
            Assert.Equal(ScriptActivateStatus.Disconnected, lost.Activate("inv-2").Status);

            var again = new Case(shared);
            again.Start();
            again.Status(ChannelReplyStatus.Disconnected);
            Assert.Equal(ScriptActivateStatus.Disconnected, again.Activate("inv-2").Status);
            Assert.Equal(new[] { ChannelFrameKind.Activate, ChannelFrameKind.Retire }, again.Kinds());
            Assert.Equal("inv-2", shared.ReadLostActivation());
            Assert.False(NextTestStarts(shared, "inv-3"));

            var learned = new Case(shared);
            learned.Start();
            learned.Answer(new RunActivationAnswer(RunActivationStatus.Activated, E2, null, RefusalExplanation.None));
            Assert.Equal(ScriptActivateStatus.Activated, learned.Activate("inv-2").Status);
            Assert.Null(shared.ReadLostActivation());
            RunnerPredecessor held = shared.Read();
            Assert.Equal("inv-2", held.InvocationId);
            Assert.Equal("e2", held.Execution.ExecutionId);
            Assert.True(NextTestStarts(shared, "inv-5"));
        }

        [Fact]
        public void Activate_NeverHoldsTheRunner_ForAKnownAnswer_ANoSendRefusal_AnOpenGate_OrASuccessorThatIsReleased()
        {
            var unsettled = (NextTestGate)FixtureFactory.CreateGate();
            WithOlderPredecessor(unsettled);
            var known = new Case(unsettled);
            known.Start();
            known.Answer(new RunActivationAnswer(RunActivationStatus.PredecessorUnsettled, null, null, RefusalExplanation.None));
            Assert.Equal(ScriptActivateStatus.PredecessorUnsettled, known.Activate("inv-2").Status);
            Assert.Null(unsettled.ReadLostActivation());
            Assert.Equal("inv-1", unsettled.Read().InvocationId);
            Assert.True(NextTestStarts(unsettled, "inv-3"));

            var refusedKnown = (NextTestGate)FixtureFactory.CreateGate();
            WithOlderPredecessor(refusedKnown);
            var conflict = new Case(refusedKnown);
            conflict.Start();
            conflict.Answer(new RunActivationAnswer(RunActivationStatus.Refused, null, null, RefusalExplanation.Conflict));
            Assert.Equal(ScriptActivateStatus.Refused, conflict.Activate("inv-2").Status);
            Assert.Null(refusedKnown.ReadLostActivation());
            Assert.True(NextTestStarts(refusedKnown, "inv-3"));

            var noSend = (NextTestGate)FixtureFactory.CreateGate();
            WithOlderPredecessor(noSend);
            var malformed = new Case(noSend);
            malformed.Start();
            Assert.Equal(ScriptActivateStatus.Failed, malformed.Activate("inv-2", "x").Status);
            var unencodable = new Case(noSend);
            unencodable.Start();
            unencodable.Codec.ActivateExceedsTheFrameBound = true;
            Assert.Equal(ScriptActivateStatus.Failed, unencodable.Activate("inv-3").Status);
            var overBound = new Case(noSend);
            overBound.Start();
            overBound.Status(ChannelReplyStatus.OverBound);
            Assert.Equal(ScriptActivateStatus.Failed, overBound.Activate("inv-4").Status);
            Assert.Null(noSend.ReadLostActivation());
            Assert.True(NextTestStarts(noSend, "inv-5"));

            var open = (NextTestGate)FixtureFactory.CreateGate();
            var lostOnOpen = new Case(open);
            lostOnOpen.Start();
            lostOnOpen.Status(ChannelReplyStatus.Disconnected);
            Assert.Equal(ScriptActivateStatus.Disconnected, lostOnOpen.Activate("inv-2").Status);
            Assert.Null(open.ReadLostActivation());
            var afterOpen = new Case(open);
            afterOpen.Start();
            afterOpen.Answer(new RunActivationAnswer(RunActivationStatus.Activated, E3, null, RefusalExplanation.None));
            Assert.Equal(ScriptActivateStatus.Activated, afterOpen.Activate("inv-3").Status);
            RunActivationRequest named = afterOpen.Codec.DecodeActivate(afterOpen.Channel.Sent[0].Payload, afterOpen.Channel.SendCuts[0]);
            Assert.Equal("inv-2", named.Predecessor.InvocationId);
            Assert.Null(named.Predecessor.Execution);

            var released = (NextTestGate)FixtureFactory.CreateGate();
            WithOlderPredecessor(released);
            var successor = new Case(released);
            successor.Start();
            successor.Answer(new RunActivationAnswer(RunActivationStatus.Activated, E2, null, RefusalExplanation.None));
            Assert.Equal(ScriptActivateStatus.Activated, successor.Activate("inv-2").Status);
            successor.ReleasedEnd();
            Assert.Equal(ScriptEndStatus.Released, successor.Subject.EndExecution(new ScriptEndRequest(Budget), CancellationToken.None).Status);
            Assert.Equal(PredecessorStanding.None, released.Read().Standing);
            Assert.Null(released.ReadLostActivation());
            Assert.True(NextTestStarts(released, "inv-3"));

            foreach (RunActivationStatus retried in new[] { RunActivationStatus.Uncertain, RunActivationStatus.Unavailable, RunActivationStatus.Expired })
            {
                var budgeted = (NextTestGate)FixtureFactory.CreateGate();
                Case older = WithOlderPredecessor(budgeted);
                var asking = new Case(budgeted);
                asking.Start();
                asking.Pause.OnPause = () => asking.Clock.Advance(Budget + Budget);
                asking.Answer(new RunActivationAnswer(retried, null, null, RefusalExplanation.None));
                Assert.Equal(ScriptActivateStatus.Expired, asking.Activate("inv-2").Status);
                Assert.Equal(new[] { ChannelFrameKind.Activate, ChannelFrameKind.Retire }, asking.Kinds());
                Assert.Null(budgeted.ReadLostActivation());
                older.ReleasedEnd();
                Assert.Equal(ScriptEndStatus.Released, older.Subject.EndExecution(new ScriptEndRequest(Budget), CancellationToken.None).Status);
                Assert.True(NextTestStarts(budgeted, "inv-3"));
            }

            var withdrawn = (NextTestGate)FixtureFactory.CreateGate();
            WithOlderPredecessor(withdrawn);
            var withdrawing = new Case(withdrawn);
            withdrawing.Start();
            withdrawing.Answer(new RunActivationAnswer(RunActivationStatus.Uncertain, null, null, RefusalExplanation.None));
            using (var withdrawal = new CancellationTokenSource())
            {
                withdrawing.Pause.OnPause = withdrawal.Cancel;
                Assert.Equal(ScriptActivateStatus.Cancelled, withdrawing.Subject.Activate(new ScriptActivateRequest("inv-2", null, null, null, Budget, Budget), withdrawal.Token).Status);
            }
            Assert.Null(withdrawn.ReadLostActivation());
            Assert.True(NextTestStarts(withdrawn, "inv-3"));

            var boundGate = (NextTestGate)FixtureFactory.CreateGate();
            WithOlderPredecessor(boundGate);
            var namedThenLost = new Case(boundGate);
            namedThenLost.Start();
            namedThenLost.Answer(new RunActivationAnswer(RunActivationStatus.Uncertain, E2, null, RefusalExplanation.None));
            namedThenLost.Status(ChannelReplyStatus.Disconnected);
            namedThenLost.Status(ChannelReplyStatus.Disconnected);
            Assert.Equal(ScriptActivateStatus.Disconnected, namedThenLost.Activate("inv-2").Status);
            Assert.Null(boundGate.ReadLostActivation());
            Assert.Equal("e2", boundGate.Read().Execution.ExecutionId);
            Assert.True(NextTestStarts(boundGate, "inv-3"));

            var overBoundGate = (NextTestGate)FixtureFactory.CreateGate();
            WithOlderPredecessor(overBoundGate);
            var reasked = new Case(overBoundGate);
            reasked.Start();
            reasked.Answer(new RunActivationAnswer(RunActivationStatus.Uncertain, null, null, RefusalExplanation.None));
            reasked.Status(ChannelReplyStatus.OverBound);
            Assert.Equal(ScriptActivateStatus.Failed, reasked.Activate("inv-2").Status);
            Assert.Equal(new[] { ChannelFrameKind.Activate, ChannelFrameKind.Activate, ChannelFrameKind.Retire }, reasked.Kinds());
            Assert.Null(overBoundGate.ReadLostActivation());
            Assert.True(NextTestStarts(overBoundGate, "inv-3"));
        }

        [Fact]
        public void Activate_RefusedByTheRuntime_NamesTheRefusalExplanation_InTheVisibleMessage_AndNoneAddsNothing()
        {
            foreach (var shape in new[]
            {
                Tuple.Create(RefusalExplanation.Invalid, "the runtime refused the activation (Invalid)"),
                Tuple.Create(RefusalExplanation.Conflict, "the runtime refused the activation (Conflict)"),
                Tuple.Create(RefusalExplanation.None, "the runtime refused the activation")
            })
            {
                var c = new Case();
                c.Start();
                c.Answer(new RunActivationAnswer(RunActivationStatus.Refused, null, null, shape.Item1));
                ScriptActivateAnswer answer = c.Activate("inv-1", "99999");
                Assert.Equal(ScriptActivateStatus.Refused, answer.Status);
                Assert.Equal(shape.Item2, answer.Message);
                Assert.Equal(new[] { ChannelFrameKind.Activate, ChannelFrameKind.Retire }, c.Kinds());
            }
        }

        [Fact]
        public void Activate_AnsweredUndelivered_StaysUnknown_NeverRetriedOrAcknowledged_AndOnlyTheRetireFrameFollows()
        {
            var c = new Case();
            c.Start();
            c.Status(ChannelReplyStatus.Undelivered);
            c.Answer(new RunActivationAnswer(RunActivationStatus.Activated, E1, null, RefusalExplanation.None));
            ScriptActivateAnswer answer = c.Activate();
            Assert.Equal(ScriptActivateStatus.Failed, answer.Status);
            Assert.Contains("Undelivered", answer.Message);
            Assert.Equal(new[] { ChannelFrameKind.Activate, ChannelFrameKind.Retire }, c.Kinds());
            RunnerPredecessor held = c.Gate.Read();
            Assert.Equal(PredecessorStanding.Unreleased, held.Standing);
            Assert.Equal("inv-1", held.InvocationId);
            Assert.Null(held.Execution);
            Assert.False(held.ActivationAcknowledged);
            Assert.Equal(1, c.Channel.CloseCalls);
            Assert.Equal(2, c.Channel.SentBeforeFirstClose);
            Assert.Equal(1, c.Channel.PendingReplies);
            Assert.Equal(1, c.Launch.RetireCalls);
        }

        [Fact]
        public void Activate_RefusedNamingABinding_RunsTheStartupFailureExit_AndAReleaseOpensTheGateThoughTheTestFails()
        {
            var c = new Case();
            c.Start();
            c.Answer(new RunActivationAnswer(RunActivationStatus.Refused, E1, null, RefusalExplanation.Conflict));
            c.Answer(new EndAnswer(EndStatus.Refused, null, true, ImmutableArray<ReleaseBlocker>.Empty, null));
            c.Answer(new ReleaseAnswer(ReleaseStatus.Released, ImmutableArray<ReleaseBlocker>.Empty, null));
            ScriptActivateAnswer answer = c.Activate();
            Assert.Equal(ScriptActivateStatus.Refused, answer.Status);
            Assert.Equal(new[] { ChannelFrameKind.Activate, ChannelFrameKind.End, ChannelFrameKind.AwaitRelease }, c.Kinds());
            AwaitReleaseRequest release = c.Codec.DecodeAwaitRelease(c.Channel.Sent[2].Payload, c.Channel.SendCuts[2]);
            Assert.Null(release.TerminalIdentity);
            Assert.Equal("e1", release.Binding.ExecutionId);
            Assert.Equal(PredecessorStanding.None, c.Gate.Read().Standing);
            Assert.Equal(1, c.Channel.CloseCalls);
            Assert.Equal(1, c.Launch.RetireCalls);
        }

        [Fact]
        public void Activate_FailedNamingABinding_WhoseReleaseStaysOwed_SendsTheRetireFrame_AndKeepsTheGateClosedUnacknowledged()
        {
            var c = new Case();
            c.Start();
            c.Answer(new RunActivationAnswer(RunActivationStatus.Failed, E1, null, RefusalExplanation.None));
            c.Answer(new EndAnswer(EndStatus.Owed, null, true, ImmutableArray.Create(ReleaseBlocker.TerminalOwed), null));
            c.Answer(new ReleaseAnswer(ReleaseStatus.Owed, ImmutableArray.Create(ReleaseBlocker.TerminalOwed), null));
            c.Pause.OnPause = () => c.Clock.Advance(Budget);
            Assert.Equal(ScriptActivateStatus.Failed, c.Activate().Status);
            Assert.Equal(new[] { ChannelFrameKind.Activate, ChannelFrameKind.End, ChannelFrameKind.AwaitRelease, ChannelFrameKind.Retire }, c.Kinds());
            Assert.Null(c.Codec.DecodeAwaitRelease(c.Channel.Sent[2].Payload, c.Channel.SendCuts[2]).TerminalIdentity);
            Assert.Equal(1, c.Pause.Pauses);
            RunnerPredecessor held = c.Gate.Read();
            Assert.Equal("e1", held.Execution.ExecutionId);
            Assert.False(held.ActivationAcknowledged);
            Assert.Equal(PredecessorStanding.Unreleased, held.Standing);
        }

        [Fact]
        public void Execute_SendsTheTypedLineForTheActivatedExecution_AndAnswersFromTheLineAnswer()
        {
            var c = new Case();
            c.Activated();
            c.Answer(new LineAnswer(LineStatus.Passed, "ok", ContinuationKind.Continue, null, TerminalPersistence.NotApplicable));
            ScriptRowAnswer answer = c.Subject.Execute(Row("EnterText", "#name", "Ada"), CancellationToken.None);
            Assert.True(answer.Passed);
            Assert.True(answer.ContinueScript);
            Assert.Equal("Passed: ok", answer.Message);
            ChannelFrame frame = c.Channel.Sent.Last();
            ExecuteRequest sent = c.Codec.DecodeExecute(frame.Payload, frame.RequestId);
            Assert.Equal("e1", sent.Binding.ExecutionId);
            Assert.Equal(CommandIntent.EnterText, sent.Line.Intent);
            Assert.Equal("#name", sent.Line.Target);
            Assert.Equal("Ada", sent.Line.ProtectedValue);
            Assert.Equal(new[] { "EnterText", "#name", "Ada" }, sent.Line.OriginalFields.ToArray());
            c.Answer(new LineAnswer(LineStatus.FailedContinue, "mismatch", ContinuationKind.Continue, null, TerminalPersistence.NotApplicable));
            ScriptRowAnswer second = c.Subject.Execute(Row("VerifyProperty", "#total", "text", "42"), CancellationToken.None);
            Assert.False(second.Passed);
            Assert.True(second.ContinueScript);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Compare failed completion, vocabulary refusal and a later passed row using the exact
        //◇               constructed End.
        //◇   Because:    The supported-completion witness follows the failed completion, not merely stopping or an
        //◇               authored row count, and a passing row must not clear it.
        [Fact]
        public void EndExecution_ReportsASupportedCompletionFailure_FromADispatchedRowsFailedAnswer()
        {
            var healthy = new Case();
            healthy.Activated();
            healthy.Answer(new LineAnswer(LineStatus.Passed, "ok", ContinuationKind.Continue, null, TerminalPersistence.NotApplicable));
            Assert.True(healthy.Subject.Execute(Row("EnterText", "#name", "Ada"), CancellationToken.None).Passed);
            healthy.ReleasedEnd();
            Assert.Equal(ScriptEndStatus.Released,
                healthy.Subject.EndExecution(new ScriptEndRequest(Budget), CancellationToken.None).Status);
            Assert.False(ReportedCompletionFailure(healthy));

            var malformed = new Case();
            malformed.Activated();
            Assert.Equal(ScriptRowStatus.Refused,
                malformed.Subject.Execute(Row("NotACommand", "#x"), CancellationToken.None).Status);
            Assert.DoesNotContain(malformed.Kinds(), kind => kind == ChannelFrameKind.Execute);
            malformed.ReleasedEnd();
            malformed.Subject.EndExecution(new ScriptEndRequest(Budget), CancellationToken.None);
            Assert.False(ReportedCompletionFailure(malformed));

            var failed = new Case();
            failed.Activated();
            failed.Answer(new LineAnswer(LineStatus.FailedContinue, "mismatch", ContinuationKind.Continue, null, TerminalPersistence.NotApplicable));
            Assert.False(failed.Subject.Execute(Row("VerifyProperty", "#total", "text", "42"),
                CancellationToken.None).Passed);
            failed.Answer(new LineAnswer(LineStatus.Passed, "ok", ContinuationKind.Continue, null, TerminalPersistence.NotApplicable));
            Assert.True(failed.Subject.Execute(Row("EnterText", "#name", "Ada"), CancellationToken.None).Passed);
            failed.ReleasedEnd();
            Assert.Equal(ScriptEndStatus.Released,
                failed.Subject.EndExecution(new ScriptEndRequest(Budget), CancellationToken.None).Status);
            Assert.True(ReportedCompletionFailure(failed));
        }

        //◆ Scope:
        //◆   Covers:     One accepted vocabulary row across five unestablished completions and one typed deadline twin.
        //◆               The completions cover encoding refusal, Undelivered, transport OverBound, disconnect and
        //◆               undecodable bytes.
        //◆   Excludes:   Proof that the operation ran or that the runtime recorded nothing after an unknown send.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Keep the supported row identical and read the exact End witness.
        //◇   Because:    The five unestablished completions mark it. The typed deadline carries its own cause and
        //◇               leaves it clear.
        [Fact]
        public void EndExecution_ReportsASupportedCompletionFailure_WhenAnAnswerDidNotArriveOrDidNotDecode()
        {
            var unencodable = new Case();
            unencodable.Activated();
            unencodable.Codec.ExecuteExceedsTheFrameBound = true;
            ScriptRowAnswer overFrame = unencodable.Subject.Execute(Supported(), CancellationToken.None);
            Assert.Equal(ScriptRowStatus.Refused, overFrame.Status);
            Assert.StartsWith("Refused: the line cannot be encoded within the frame bound", overFrame.Message);
            Assert.DoesNotContain(unencodable.Kinds(), kind => kind == ChannelFrameKind.Execute);
            Assert.True(EndReports(unencodable), "an unencodable supported line reported no completion failure");

            var undelivered = new Case();
            undelivered.Activated();
            undelivered.Status(ChannelReplyStatus.Undelivered);
            Assert.Equal(ScriptRowStatus.Unestablished,
                undelivered.Subject.Execute(Supported(), CancellationToken.None).Status);
            Assert.True(EndReports(undelivered), "an undelivered supported line reported no completion failure");

            var overBound = new Case();
            overBound.Activated();
            overBound.Status(ChannelReplyStatus.OverBound);
            Assert.Equal(ScriptRowStatus.Refused,
                overBound.Subject.Execute(Supported(), CancellationToken.None).Status);
            Assert.True(EndReports(overBound), "an over-bound supported line reported no completion failure");

            var disconnected = new Case();
            disconnected.Activated();
            disconnected.Status(ChannelReplyStatus.Disconnected);
            Assert.Equal(ScriptRowStatus.Unestablished,
                disconnected.Subject.Execute(Supported(), CancellationToken.None).Status);
            Assert.True(EndReports(disconnected), "a disconnected supported line reported no completion failure");

            var undecodable = new Case();
            undecodable.Activated();
            undecodable.Channel.Queue(frame => Reply(frame, undecodable.Codec.Malformed));
            Assert.Equal(ScriptRowStatus.Unestablished,
                undecodable.Subject.Execute(Supported(), CancellationToken.None).Status);
            Assert.True(EndReports(undecodable), "an undecodable answer reported no completion failure");

            var expired = new Case();
            expired.Activated();
            expired.Channel.Queue(frame => Reply(frame, expired.Codec.EncodeTimeout(
                new TimeoutNotice(null, StopStanding.Requested, TerminalPersistence.Unconfirmed, null))));
            Assert.Equal(ScriptRowStatus.Expired,
                expired.Subject.Execute(Supported(), CancellationToken.None).Status);
            Assert.False(EndReports(expired), "the runtime's own deadline answer was reported as a second failure");
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Keep one accepted row and compare decoded Unestablished, Expired and Cancelled.
        //◇   Because:    The positive witness comes from the unestablished supported completion even though the reply
        //◇               decodes. Expired and Cancelled carry their own causes and leave the witness clear.
        [Fact]
        public void EndExecution_ReportsASupportedCompletionFailure_WhenADecodedAnswerLeavesTheCompletionUnestablished()
        {
            var unestablished = new Case();
            unestablished.Activated();
            unestablished.Answer(new LineAnswer(LineStatus.Unestablished, "the fact owner gave no answer",
                ContinuationKind.Continue, null, TerminalPersistence.NotApplicable));
            ScriptRowAnswer row = unestablished.Subject.Execute(Supported(), CancellationToken.None);
            Assert.Equal(ScriptRowStatus.Unestablished, row.Status);
            Assert.False(row.ContinueScript);
            Assert.Equal(1, unestablished.Channel.Sent.Count(frame => frame.Kind == ChannelFrameKind.Execute));
            Assert.True(EndReports(unestablished),
                "a decoded unestablished completion reported no completion failure");

            var expired = new Case();
            expired.Activated();
            expired.Answer(new LineAnswer(LineStatus.Expired, "the execution deadline ended this line",
                ContinuationKind.Stop, null, TerminalPersistence.NotApplicable));
            Assert.Equal(ScriptRowStatus.Expired,
                expired.Subject.Execute(Supported(), CancellationToken.None).Status);
            Assert.False(EndReports(expired), "a decoded deadline answer was reported as a second failure");

            var cancelled = new Case();
            cancelled.Activated();
            cancelled.Answer(new LineAnswer(LineStatus.Cancelled, "the caller withdrew this line",
                ContinuationKind.Stop, null, TerminalPersistence.NotApplicable));
            Assert.Equal(ScriptRowStatus.Cancelled,
                cancelled.Subject.Execute(Supported(), CancellationToken.None).Status);
            Assert.False(EndReports(cancelled), "a decoded withdrawal answer was reported as a second failure");
        }

        private static ScriptRowRequest Supported()
        {
            return Row("EnterText", "#name", "Ada");
        }

        private static bool EndReports(Case c)
        {
            c.ReleasedEnd();
            c.Subject.EndExecution(new ScriptEndRequest(Budget), CancellationToken.None);
            return ReportedCompletionFailure(c);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Read the exact End frame sent by the fixture.
        //◇   Because:    This observes the witness producer instead of setting the flag at the receiver.
        private static bool ReportedCompletionFailure(Case c)
        {
            ChannelFrame end = c.Channel.Sent.Single(frame => frame.Kind == ChannelFrameKind.End);
            return c.Codec.DecodeEnd(end.Payload, end.RequestId, default(MonotonicCut)).SupportedCompletionFailed;
        }

        [Fact]
        public void Execute_StopsAnExplicitUnestablishedAnswer_EvenWhenItsContinuationClaimsContinue()
        {
            var c = new Case();
            c.Activated();
            c.Answer(new LineAnswer(LineStatus.Unestablished, "unresolved", ContinuationKind.Continue, null, TerminalPersistence.NotApplicable));
            ScriptRowAnswer answer = c.Subject.Execute(Row("ActivateTarget", "#save"), CancellationToken.None);
            Assert.Equal(ScriptRowStatus.Unestablished, answer.Status);
            Assert.False(answer.Passed);
            Assert.False(answer.ContinueScript);
            Assert.Equal("Unestablished: unresolved; call #1; source row 4", answer.Message);
            ScriptRowAnswer later = c.Subject.Execute(Row("ActivateTarget", "#later"), CancellationToken.None);
            Assert.Equal(ScriptRowStatus.Refused, later.Status);
            Assert.False(later.Passed);
            Assert.False(later.ContinueScript);
            Assert.Equal("Refused: an earlier row stopped the script; nothing was sent; call #2 stopped by call #1 (Unestablished); source row 4", later.Message);
            Assert.Equal(1, c.Channel.Sent.Count(frame => frame.Kind == ChannelFrameKind.Execute));
            Assert.Equal(PredecessorStanding.Unreleased, c.Gate.Read().Standing);
            c.ReleasedEnd();
            Assert.Equal(ScriptEndStatus.Released, c.Subject.EndExecution(new ScriptEndRequest(Budget), CancellationToken.None).Status);
            Assert.Equal(PredecessorStanding.None, c.Gate.Read().Standing);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Give RequireVisibleWithin an ordinarily continuing verification failure (REQ-023).
        //◇   Because:    The prerequisite latch must stop later dispatch while retaining the runtime status and
        //◇               message.
        [Fact]
        public void Execute_RequireVisibleWithin_ForcesStopOnItsOwnNonPassedReply_ButLeavesAnOrdinaryVerificationContinuing()
        {
            var c = new Case();
            c.Activated();
            c.Answer(new LineAnswer(LineStatus.FailedContinue, "the wait condition did not settle", ContinuationKind.Continue, null, TerminalPersistence.NotApplicable));
            ScriptRowAnswer answer = c.Subject.Execute(Row("RequireVisibleWithin", "#toolbar", "1500"), CancellationToken.None);
            Assert.Equal(ScriptRowStatus.FailedContinue, answer.Status);
            Assert.False(answer.Passed);
            Assert.False(answer.ContinueScript);
            Assert.Equal("FailedContinue: the wait condition did not settle; call #1; source row 4", answer.Message);
            ScriptRowAnswer later = c.Subject.Execute(Row("ActivateTarget", "#next"), CancellationToken.None);
            Assert.Equal(ScriptRowStatus.Refused, later.Status);
            Assert.False(later.ContinueScript);
            Assert.Equal("Refused: an earlier row stopped the script; nothing was sent; call #2 stopped by call #1 (FailedContinue); source row 4", later.Message);
            Assert.Equal(1, c.Channel.Sent.Count(frame => frame.Kind == ChannelFrameKind.Execute));

            var ordinary = new Case();
            ordinary.Activated();
            ordinary.Answer(new LineAnswer(LineStatus.FailedContinue, "mismatch", ContinuationKind.Continue, null, TerminalPersistence.NotApplicable));
            ScriptRowAnswer ordinaryAnswer = ordinary.Subject.Execute(Row("VerifyProperty", "#total", "text", "42"), CancellationToken.None);
            Assert.False(ordinaryAnswer.Passed);
            Assert.True(ordinaryAnswer.ContinueScript);
            ordinary.Answer(new LineAnswer(LineStatus.Passed, "ok", ContinuationKind.Continue, null, TerminalPersistence.NotApplicable));
            Assert.True(ordinary.Subject.Execute(Row("EnterText", "#name", "Ada"), CancellationToken.None).Passed);
        }

        [Fact]
        public void Execute_RequireVisibleWithin_PassedReply_DoesNotLatch_AndTheNextRowIsSentNormally()
        {
            var c = new Case();
            c.Activated();
            c.Answer(new LineAnswer(LineStatus.Passed, "visible", ContinuationKind.Continue, null, TerminalPersistence.NotApplicable));
            ScriptRowAnswer answer = c.Subject.Execute(Row("RequireVisibleWithin", "#toolbar", "1500"), CancellationToken.None);
            Assert.True(answer.Passed);
            Assert.True(answer.ContinueScript);
            c.Answer(new LineAnswer(LineStatus.Passed, "ok", ContinuationKind.Continue, null, TerminalPersistence.NotApplicable));
            ScriptRowAnswer next = c.Subject.Execute(Row("ActivateTarget", "#next"), CancellationToken.None);
            Assert.True(next.Passed);
            Assert.Equal(2, c.Channel.Sent.Count(frame => frame.Kind == ChannelFrameKind.Execute));
        }

        [Fact]
        public void RejectEntryRow_ReportsTheActualStopCallAndKeepsUnnumberedRowsDistinctFromSourceZero()
        {
            var c = new Case();
            c.Activated();
            PassLines(c, 1);
            var unnumbered = new ScriptRowRequest(0, ImmutableArray.Create("HResetPollingTimeout"), null, null,
                Budget, hasSourceRow: false);
            Assert.True(c.Subject.Execute(unnumbered, CancellationToken.None).Passed);

            const string entryRefusal = "Mega row refused: sourceRow is not a decimal row number";
            const string stopped = "Mega row refused: an earlier row was refused, so the script stopped; nothing was sent.";
            Assert.Equal(entryRefusal + "; call #2", c.Subject.RejectEntryRow(entryRefusal, null));
            Assert.Equal(stopped, c.Subject.EntryRowStopMessage);
            ScriptRowAnswer pfbn = c.Subject.Execute(unnumbered, CancellationToken.None);
            Assert.Equal(ScriptRowStatus.Refused, pfbn.Status);
            Assert.Equal(stopped + "; call #3 stopped by call #2 (Refused)", pfbn.Message);

            var sourceZero = new ScriptRowRequest(0, ImmutableArray.Create("EndSession", ""), "g", "p", Budget);
            ScriptRowAnswer packed = c.Subject.Execute(sourceZero, CancellationToken.None);
            Assert.Equal(stopped + "; call #4 stopped by call #2 (Refused); source row 0", packed.Message);
            Assert.Single(c.Channel.Sent.Where(frame => frame.Kind == ChannelFrameKind.Execute));

            c.ReleasedEnd();
            Assert.Equal(ScriptEndStatus.Released, c.Subject.EndExecution(new ScriptEndRequest(Budget), CancellationToken.None).Status);
            Assert.False(ReportedCompletionFailure(c));
            Assert.Equal(PredecessorStanding.None, c.Gate.Read().Standing);
            Assert.Equal(stopped, c.Subject.Execute(unnumbered, CancellationToken.None).Message);
        }

        [Fact]
        public void RejectEntryRow_AfterAnEndpointStop_KeepsTheLocalErrorAndTheFirstStop()
        {
            var c = new Case();
            c.Activated();
            ScriptRowAnswer first = c.Subject.Execute(Row("NotACommand", "#save"), CancellationToken.None);
            Assert.Equal(ScriptRowStatus.Refused, first.Status);
            Assert.Contains("call #1", first.Message);

            const string argument = "Mega PFBN row refused: seconds is not a decimal number of whole seconds";
            Assert.Equal(argument + "; call #2 stopped by call #1 (Refused)", c.Subject.RejectEntryRow(argument, null));
            Assert.Null(c.Subject.EntryRowStopMessage);
            ScriptRowAnswer later = c.Subject.Execute(Row("ActivateTarget", "#later"), CancellationToken.None);
            Assert.StartsWith("Refused: an earlier row stopped the script; nothing was sent", later.Message);
            Assert.Contains("call #3 stopped by call #1 (Refused)", later.Message);
            Assert.DoesNotContain(c.Channel.Sent, frame => frame.Kind == ChannelFrameKind.Execute);
        }

        [Fact]
        public void Execute_AnsweredUndelivered_IsUnestablishedStop_AndNeitherItNorALaterRowIsSentAgain()
        {
            var c = new Case();
            c.Activated();
            c.Status(ChannelReplyStatus.Undelivered);
            c.Answer(new LineAnswer(LineStatus.Passed, "a replayed effect", ContinuationKind.Continue, null, TerminalPersistence.NotApplicable));
            ScriptRowAnswer answer = c.Subject.Execute(Row("ActivateTarget", "#save"), CancellationToken.None);
            Assert.False(answer.Passed);
            Assert.False(answer.ContinueScript);
            Assert.StartsWith("Unestablished: ", answer.Message);
            ScriptRowAnswer later = c.Subject.Execute(Row("ActivateTarget", "#save"), CancellationToken.None);
            Assert.False(later.Passed);
            Assert.False(later.ContinueScript);
            Assert.StartsWith("Refused: ", later.Message);
            Assert.Equal(1, c.Channel.Sent.Count(frame => frame.Kind == ChannelFrameKind.Execute));
            Assert.Equal(1, c.Channel.PendingReplies);
            Assert.Equal(PredecessorStanding.Unreleased, c.Gate.Read().Standing);
        }

        [Fact]
        public void Execute_WhoseReplyIsLostAfterTheWrite_IsUnestablishedStop_AndTheRowIsNeverSentAgain()
        {
            var c = new Case();
            c.Activated();
            c.Status(ChannelReplyStatus.Disconnected);
            c.Answer(new LineAnswer(LineStatus.Passed, "a replayed effect", ContinuationKind.Continue, null, TerminalPersistence.NotApplicable));
            ScriptRowAnswer answer = c.Subject.Execute(Row("EnterText", "#name", "Ada"), CancellationToken.None);
            Assert.False(answer.Passed);
            Assert.False(answer.ContinueScript);
            Assert.StartsWith("Unestablished: ", answer.Message);
            ScriptRowAnswer later = c.Subject.Execute(Row("EnterText", "#name", "Ada"), CancellationToken.None);
            Assert.False(later.ContinueScript);
            Assert.StartsWith("Refused: ", later.Message);
            Assert.Equal(1, c.Channel.Sent.Count(frame => frame.Kind == ChannelFrameKind.Execute));
            Assert.Equal(1, c.Channel.PendingReplies);
        }

        [Fact]
        public void AfterAnUndeliveredExecute_TheEndAndReleaseExitStillRuns_AndOnlyItsReleaseOpensTheNextTest()
        {
            var c = new Case();
            c.Activated();
            c.Status(ChannelReplyStatus.Undelivered);
            Assert.False(c.Subject.Execute(Row("ActivateTarget", "#save"), CancellationToken.None).ContinueScript);
            Assert.Equal(PredecessorStanding.Unreleased, c.Gate.Read().Standing);
            c.ReleasedEnd();
            ScriptEndAnswer end = c.Subject.EndExecution(new ScriptEndRequest(Budget), CancellationToken.None);
            Assert.Equal(ScriptEndStatus.Released, end.Status);
            Assert.Equal(PredecessorStanding.None, c.Gate.Read().Standing);
        }

        [Fact]
        public void Execute_RefusesAnUnsupportedRowAndARowBeforeActivation_SendingNothing()
        {
            var idle = new Case();
            idle.Start();
            ScriptRowAnswer before = idle.Subject.Execute(Row("Navigate", "https://x/"), CancellationToken.None);
            Assert.False(before.ContinueScript);
            Assert.StartsWith("Refused: ", before.Message);
            Assert.Empty(idle.Channel.Sent);
            var c = new Case();
            c.Activated();
            ScriptRowAnswer refused = c.Subject.Execute(Row("navigate", "https://x/"), CancellationToken.None);
            Assert.False(refused.Passed);
            Assert.False(refused.ContinueScript);
            Assert.StartsWith("Refused: ", refused.Message);
            Assert.Single(c.Channel.Sent);
        }


        [Fact]
        public void EndExecution_SendsEndOnce_ReAsksOnlyAnOwedReleaseAfterEachPause_UntilReleased_OpeningTheGateInOneCut()
        {
            var c = new Case();
            c.Activated();
            c.Answer(new EndAnswer(EndStatus.TerminalReported, Terminal(), true, ImmutableArray<ReleaseBlocker>.Empty, null));
            c.Answer(new ReleaseAnswer(ReleaseStatus.Owed, ImmutableArray.Create(ReleaseBlocker.CleanupNotObserved), null));
            c.Answer(new ReleaseAnswer(ReleaseStatus.Owed, ImmutableArray.Create(ReleaseBlocker.HandoffOwed), null));
            c.Answer(new ReleaseAnswer(ReleaseStatus.Released, ImmutableArray<ReleaseBlocker>.Empty, null));
            c.Pause.OnPause = () => c.Clock.Advance(TimeSpan.FromSeconds(1));
            long entry = c.Clock.GetTimestamp();
            ScriptEndAnswer answer = c.Subject.EndExecution(new ScriptEndRequest(Budget), CancellationToken.None);
            Assert.Equal(ScriptEndStatus.Released, answer.Status);
            Assert.True(answer.OutcomeKnown);
            Assert.Equal(TerminalOutcome.Failed, answer.Outcome);
            Assert.Equal(new[] { ChannelFrameKind.Activate, ChannelFrameKind.End, ChannelFrameKind.AwaitRelease, ChannelFrameKind.AwaitRelease, ChannelFrameKind.AwaitRelease }, c.Kinds());
            Assert.Equal(2, c.Pause.Pauses);
            for (int at = 1; at < 5; at++)
            {
                Assert.Equal(entry, c.Channel.SendCuts[at].EntryTimestamp);
                Assert.Equal(Budget, c.Channel.SendCuts[at].Bound);
            }
            for (int at = 2; at < 5; at++) Assert.Equal("t-1", c.Codec.DecodeAwaitRelease(c.Channel.Sent[at].Payload, c.Channel.SendCuts[at]).TerminalIdentity);
            Assert.Equal(PredecessorStanding.None, c.Gate.Read().Standing);
            Assert.Equal(5, c.Channel.SentBeforeFirstClose);
            Assert.Equal(0, c.Launch.RetireCalls);
            Assert.Equal(ScriptRetireAnswer.Released, c.Subject.Retire(new ScriptRetireRequest(Budget), CancellationToken.None));
            Assert.Equal(0, c.Launch.RetireCalls);
            Assert.DoesNotContain(ChannelFrameKind.Retire, c.Kinds());
        }

        [Fact]
        public void EndExecution_WhenAnOwedEndCarriesTheAcceptedTerminal_PreservesItsOutcomeAndIdentityThroughRelease()
        {
            var c = new Case();
            c.Activated();
            c.Answer(new EndAnswer(EndStatus.Owed, Terminal(), true, ImmutableArray<ReleaseBlocker>.Empty, null));
            c.Answer(new ReleaseAnswer(ReleaseStatus.Released, ImmutableArray<ReleaseBlocker>.Empty, null));
            long entry = c.Clock.GetTimestamp();
            ScriptEndAnswer answer = c.Subject.EndExecution(new ScriptEndRequest(Budget), CancellationToken.None);
            Assert.Equal(ScriptEndStatus.Released, answer.Status);
            Assert.True(answer.OutcomeKnown);
            Assert.Equal(TerminalOutcome.Failed, answer.Outcome);
            Assert.Equal(new[] { ChannelFrameKind.Activate, ChannelFrameKind.End, ChannelFrameKind.AwaitRelease }, c.Kinds());
            Assert.Equal("t-1", c.Codec.DecodeAwaitRelease(c.Channel.Sent[2].Payload, c.Channel.SendCuts[2]).TerminalIdentity);
            Assert.Equal(entry, c.Channel.SendCuts[1].EntryTimestamp);
            Assert.Equal(entry, c.Channel.SendCuts[2].EntryTimestamp);
            Assert.Equal(PredecessorStanding.None, c.Gate.Read().Standing);
            Assert.Equal(c.Channel.Sent.Count, c.Channel.SentBeforeFirstClose);
            Assert.Equal(0, c.Launch.RetireCalls);
        }

        [Fact]
        public void EndExecution_WhenReleaseFinishesAfterAnEndWithoutATerminal_OpensTheGateWithoutInventingAnOutcome()
        {
            var c = new Case();
            c.Activated();
            c.Answer(new EndAnswer(EndStatus.Owed, null, true, ImmutableArray<ReleaseBlocker>.Empty, null));
            c.Answer(new ReleaseAnswer(ReleaseStatus.Released, ImmutableArray<ReleaseBlocker>.Empty, null));
            ScriptEndAnswer answer = c.Subject.EndExecution(new ScriptEndRequest(Budget), CancellationToken.None);
            Assert.Equal(ScriptEndStatus.Released, answer.Status);
            Assert.False(answer.OutcomeKnown);
            Assert.Equal(new[] { ChannelFrameKind.Activate, ChannelFrameKind.End, ChannelFrameKind.AwaitRelease }, c.Kinds());
            Assert.Null(c.Codec.DecodeAwaitRelease(c.Channel.Sent[2].Payload, c.Channel.SendCuts[2]).TerminalIdentity);
            Assert.Equal(PredecessorStanding.None, c.Gate.Read().Standing);
            Assert.Equal(c.Channel.Sent.Count, c.Channel.SentBeforeFirstClose);
            Assert.Equal(0, c.Launch.RetireCalls);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Hold the scripted host exit across End, the successor's activation and one explicit
        //◇               Retire, and never let it exit here.
        //◇   Because:    A join of the held exit would show as a held Retire and an Owed answer. Its drain is
        //◇               asserted at the launch owner.
        [Fact]
        public void EndExecution_ReturnsReleasedWithoutJoiningAHeldHostExit_TheNextTestActivates_AndRetireAnswersReleased()
        {
            var shared = (NextTestGate)FixtureFactory.CreateGate();
            var c = new Case(shared);
            c.Activated();
            c.ReleasedEnd();
            using (var exit = new ManualResetEventSlim(false))
            {
                c.Launch.ExitHold = exit;
                ScriptEndAnswer answer = c.Subject.EndExecution(new ScriptEndRequest(Budget), CancellationToken.None);
                Assert.Equal(ScriptEndStatus.Released, answer.Status);
                Assert.Equal(0, c.Launch.HeldRetires);
                Assert.Equal(0, c.Launch.RetireCalls);
                Assert.Equal(1, c.Channel.CloseCalls);
                Assert.Equal(PredecessorStanding.None, shared.Read().Standing);

                var next = new Case(shared);
                next.Start();
                next.Answer(new RunActivationAnswer(RunActivationStatus.Activated, E2, null, RefusalExplanation.None));
                Assert.Equal(ScriptActivateStatus.Activated, next.Activate("inv-2").Status);
                RunActivationRequest named = next.Codec.DecodeActivate(next.Channel.Sent[0].Payload,
                    next.Channel.SendCuts[0]);
                Assert.Equal(PredecessorStanding.None, named.Predecessor.Standing);
                Assert.Equal(0, c.Launch.RetireCalls);

                Assert.Equal(ScriptRetireAnswer.Released,
                    c.Subject.Retire(new ScriptRetireRequest(Budget), CancellationToken.None));
                Assert.Equal(0, c.Launch.HeldRetires);
                Assert.Equal(0, c.Launch.RetireCalls);
                Assert.Equal(2, c.Channel.CloseCalls);
                Assert.DoesNotContain(ChannelFrameKind.Retire, c.Kinds());
            }
        }

        [Fact]
        public void Retire_AfterConfirmedRelease_WhoseOwnChannelCloseIsOwed_AnswersOwed_WithoutJoiningTheHeldHostExit()
        {
            var c = new Case();
            c.Activated();
            c.ReleasedEnd();
            Assert.Equal(ScriptEndStatus.Released, c.Subject.EndExecution(new ScriptEndRequest(Budget), CancellationToken.None).Status);
            using (var exit = new ManualResetEventSlim(false))
            {
                c.Launch.ExitHold = exit;
                c.Channel.CloseAnswer = ChannelCloseAnswer.Owed;
                Assert.Equal(ScriptRetireAnswer.Owed, c.Subject.Retire(new ScriptRetireRequest(Budget), CancellationToken.None));
                Assert.Equal(0, c.Launch.RetireCalls);
                Assert.Equal(2, c.Channel.CloseCalls);
                Assert.DoesNotContain(ChannelFrameKind.Retire, c.Kinds());
            }
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Hold the host exit only after each unreleased End, then Retire.
        //◇   Because:    HeldRetires then counts Retire's own join and not End's.
        [Fact]
        public void Retire_AfterAnUnconfirmedLostOrMalformedRelease_StillJoinsTheHeldHostExit_AndAnswersOwed()
        {
            var shapes = new Action<Case>[]
            {
                c =>
                {
                    c.Answer(new EndAnswer(EndStatus.Owed, Terminal(), true, ImmutableArray<ReleaseBlocker>.Empty, null));
                    c.Answer(new ReleaseAnswer(ReleaseStatus.Owed, ImmutableArray.Create(ReleaseBlocker.TerminalOwed), null));
                    c.Pause.OnPause = () => c.Clock.Advance(Budget);
                },
                c =>
                {
                    c.Answer(new EndAnswer(EndStatus.Owed, Terminal(), true, ImmutableArray<ReleaseBlocker>.Empty, null));
                    c.Status(ChannelReplyStatus.Disconnected);
                },
                c =>
                {
                    c.Answer(new EndAnswer(EndStatus.Owed, Terminal(), true, ImmutableArray<ReleaseBlocker>.Empty, null));
                    c.Channel.Queue(frame => Reply(frame, c.Codec.Malformed));
                },
            };
            foreach (Action<Case> shape in shapes)
            {
                var c = new Case();
                c.Activated();
                shape(c);
                Assert.NotEqual(ScriptEndStatus.Released, c.Subject.EndExecution(new ScriptEndRequest(Budget), CancellationToken.None).Status);
                Assert.Equal(PredecessorStanding.Unreleased, c.Gate.Read().Standing);
                Assert.Equal(1, c.Launch.RetireCalls);
                using (var exit = new ManualResetEventSlim(false))
                {
                    c.Launch.ExitHold = exit;
                    Assert.Equal(ScriptRetireAnswer.Owed, c.Subject.Retire(new ScriptRetireRequest(Budget), CancellationToken.None));
                    Assert.Equal(1, c.Launch.HeldRetires);
                    Assert.Equal(2, c.Launch.RetireCalls);
                }
            }
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Hold the host exit after a refused named activation whose startup cleanup was Released.
        //◇   Because:    That release opens the gate without an acknowledged activation, so a Retire that
        //◇               answered from release alone would skip the held join.
        [Fact]
        public void Retire_AfterAFailedNamedActivationWhoseCleanupWasReleased_StillJoinsTheHeldHostExit()
        {
            var c = new Case();
            c.Start();
            c.Answer(new RunActivationAnswer(RunActivationStatus.Refused, E1, null, RefusalExplanation.Conflict));
            c.Answer(new EndAnswer(EndStatus.Refused, null, true, ImmutableArray<ReleaseBlocker>.Empty, null));
            c.Answer(new ReleaseAnswer(ReleaseStatus.Released, ImmutableArray<ReleaseBlocker>.Empty, null));
            Assert.Equal(ScriptActivateStatus.Refused, c.Activate().Status);
            Assert.Equal(PredecessorStanding.None, c.Gate.Read().Standing);
            Assert.Equal(1, c.Launch.RetireCalls);
            using (var exit = new ManualResetEventSlim(false))
            {
                c.Launch.ExitHold = exit;
                Assert.Equal(ScriptRetireAnswer.Owed, c.Subject.Retire(new ScriptRetireRequest(Budget), CancellationToken.None));
                Assert.Equal(1, c.Launch.HeldRetires);
                Assert.Equal(2, c.Launch.RetireCalls);
                Assert.DoesNotContain(ChannelFrameKind.Retire, c.Kinds());
            }
        }

        [Fact]
        public void EndExecution_WhoseRuntimeEndAnswersExpiredOrCancelled_PreservesAnAlreadyReportedTerminal_WithoutAwaitReleaseOrOpeningTheGate()
        {
            foreach (var shape in new[] { Tuple.Create(EndStatus.Expired, ScriptEndStatus.Expired), Tuple.Create(EndStatus.Cancelled, ScriptEndStatus.Cancelled) })
            {
                var c = new Case();
                c.Activated();
                c.Answer(new EndAnswer(shape.Item1, Terminal(), true, ImmutableArray<ReleaseBlocker>.Empty, null));
                ScriptEndAnswer answer = c.Subject.EndExecution(new ScriptEndRequest(Budget), CancellationToken.None);
                Assert.Equal(shape.Item2, answer.Status);
                Assert.True(answer.OutcomeKnown);
                Assert.Equal(TerminalOutcome.Failed, answer.Outcome);
                Assert.Equal(new[] { ChannelFrameKind.Activate, ChannelFrameKind.End, ChannelFrameKind.Retire }, c.Kinds());
                Assert.Equal(PredecessorStanding.Unreleased, c.Gate.Read().Standing);
                Assert.Equal("t-1", c.Gate.Read().ReportedTerminalIdentity);
            }
        }

        [Fact]
        public void EndExecution_KeepsAKnownVerdictAndAnUnreleasedPredecessor_WhenAwaitReleaseExpires()
        {
            foreach (TerminalOutcome outcome in new[] { TerminalOutcome.Succeeded, TerminalOutcome.Failed,
                TerminalOutcome.Interrupted })
            {
                var origin = new Case();
                origin.Activated();
                var terminal = new TerminalSnapshot("t-1", outcome, 3, 1, null,
                    new TerminalBasis(BasisKind.Lifecycle, "f-1"));
                origin.Answer(new EndAnswer(EndStatus.TerminalReported, terminal, true,
                    ImmutableArray<ReleaseBlocker>.Empty, null));
                origin.Answer(new ReleaseAnswer(ReleaseStatus.Expired,
                    ImmutableArray.Create(ReleaseBlocker.CleanupNotObserved), null));

                ScriptEndAnswer ended = origin.Subject.EndExecution(new ScriptEndRequest(Budget), CancellationToken.None);
                Assert.Equal(ScriptEndStatus.Expired, ended.Status);
                Assert.True(ended.OutcomeKnown);
                Assert.Equal(outcome, ended.Outcome);
                Assert.Contains("CleanupNotObserved", ended.Message);
                Assert.Equal(PredecessorStanding.Unreleased, origin.Gate.Read().Standing);
                Assert.Equal("t-1", origin.Gate.Read().ReportedTerminalIdentity);
                Assert.Equal(new[] { ChannelFrameKind.Activate, ChannelFrameKind.End, ChannelFrameKind.AwaitRelease,
                    ChannelFrameKind.Retire }, origin.Kinds());

                var successor = new Case(origin.Gate);
                successor.Start();
                successor.Answer(new RunActivationAnswer(RunActivationStatus.PredecessorUnsettled, null, null,
                    RefusalExplanation.None));
                ScriptActivateAnswer refused = successor.Activate("inv-2");
                Assert.Equal(ScriptActivateStatus.PredecessorUnsettled, refused.Status);
                RunActivationRequest request = successor.Codec.DecodeActivate(successor.Channel.Sent[0].Payload,
                    successor.Channel.SendCuts[0]);
                Assert.Equal(PredecessorStanding.Unreleased, request.Predecessor.Standing);
                Assert.Equal("t-1", request.Predecessor.ReportedTerminalIdentity);
            }
        }
        [Fact]
        public void EndExecution_WhoseReleaseStaysOwed_StopsAskingAtTheBudgetsEnd_SendsOneRetireFrame_AndNamesTheBlockers()
        {
            var c = new Case();
            c.Activated();
            c.Answer(new EndAnswer(EndStatus.Owed, null, true, ImmutableArray.Create(ReleaseBlocker.LineFactRefused), null));
            c.Answer(new ReleaseAnswer(ReleaseStatus.Owed, ImmutableArray.Create(ReleaseBlocker.TerminalOwed, ReleaseBlocker.LineFactRefused), null));
            c.Answer(new ReleaseAnswer(ReleaseStatus.Owed, ImmutableArray.Create(ReleaseBlocker.TerminalOwed, ReleaseBlocker.LineFactRefused), null));
            c.Answer(new ReleaseAnswer(ReleaseStatus.Released, ImmutableArray<ReleaseBlocker>.Empty, null));
            c.Pause.OnPause = () => c.Clock.Advance(TimeSpan.FromSeconds(15));
            ScriptEndAnswer answer = c.Subject.EndExecution(new ScriptEndRequest(Budget), CancellationToken.None);
            Assert.Equal(ScriptEndStatus.Expired, answer.Status);
            Assert.False(answer.OutcomeKnown);
            Assert.Contains("TerminalOwed, LineFactRefused", answer.Message);
            Assert.Equal(new[] { ChannelFrameKind.Activate, ChannelFrameKind.End, ChannelFrameKind.AwaitRelease, ChannelFrameKind.AwaitRelease, ChannelFrameKind.Retire }, c.Kinds());
            Assert.Equal(1, c.Channel.PendingReplies);
            Assert.Equal(PredecessorStanding.Unreleased, c.Gate.Read().Standing);
            Assert.Equal(c.Channel.Sent.Count, c.Channel.SentBeforeFirstClose);
            Assert.Equal(ScriptRetireAnswer.Retired, c.Subject.Retire(new ScriptRetireRequest(Budget), CancellationToken.None));
            Assert.Equal(1, c.Channel.Sent.Count(frame => frame.Kind == ChannelFrameKind.Retire));
        }

        [Fact]
        public void AWithdrawalDuringAPause_SendsNothingMore_AnsweringCancelled_ForActivationAndForTheReleasePoll()
        {
            var activating = new Case();
            activating.Start();
            activating.Answer(new RunActivationAnswer(RunActivationStatus.Uncertain, null, null, RefusalExplanation.None));
            activating.Answer(new RunActivationAnswer(RunActivationStatus.Activated, E1, null, RefusalExplanation.None));
            using (var withdrawal = new CancellationTokenSource())
            {
                activating.Pause.OnPause = withdrawal.Cancel;
                ScriptActivateAnswer answer = activating.Subject.Activate(new ScriptActivateRequest("inv-1", null, null, null, Budget, Budget), withdrawal.Token);
                Assert.Equal(ScriptActivateStatus.Cancelled, answer.Status);
            }
            Assert.Equal(new[] { ChannelFrameKind.Activate, ChannelFrameKind.Retire }, activating.Kinds());
            Assert.Equal(1, activating.Channel.PendingReplies);
            Assert.False(activating.Gate.Read().ActivationAcknowledged);
            var ending = new Case();
            ending.Activated();
            ending.Answer(new EndAnswer(EndStatus.TerminalReported, Terminal(), true, ImmutableArray<ReleaseBlocker>.Empty, null));
            ending.Answer(new ReleaseAnswer(ReleaseStatus.Owed, ImmutableArray.Create(ReleaseBlocker.CleanupNotObserved), null));
            ending.Answer(new ReleaseAnswer(ReleaseStatus.Released, ImmutableArray<ReleaseBlocker>.Empty, null));
            using (var withdrawal = new CancellationTokenSource())
            {
                ending.Pause.OnPause = withdrawal.Cancel;
                ScriptEndAnswer answer = ending.Subject.EndExecution(new ScriptEndRequest(Budget), withdrawal.Token);
                Assert.Equal(ScriptEndStatus.Cancelled, answer.Status);
                Assert.Contains("CleanupNotObserved", answer.Message);
            }
            Assert.Equal(new[] { ChannelFrameKind.Activate, ChannelFrameKind.End, ChannelFrameKind.AwaitRelease, ChannelFrameKind.Retire }, ending.Kinds());
            Assert.Equal(1, ending.Channel.PendingReplies);
            Assert.Equal(PredecessorStanding.Unreleased, ending.Gate.Read().Standing);
        }

        [Fact]
        public void EndExecution_NeverRepeatsEnd_NorReAsksAReleaseThatDidNotAnswerOwed()
        {
            var busy = new Case();
            busy.Activated();
            busy.Status(ChannelReplyStatus.OverBound);
            busy.ReleasedEnd();
            ScriptEndAnswer refused = busy.Subject.EndExecution(new ScriptEndRequest(Budget), CancellationToken.None);
            Assert.Equal(ScriptEndStatus.ReleaseOwed, refused.Status);
            Assert.Equal(new[] { ChannelFrameKind.Activate, ChannelFrameKind.End, ChannelFrameKind.Retire }, busy.Kinds());
            Assert.Equal(2, busy.Channel.PendingReplies);
            var owedEnd = new Case();
            owedEnd.Activated();
            owedEnd.Answer(new EndAnswer(EndStatus.Owed, null, true, ImmutableArray.Create(ReleaseBlocker.TerminalOwed), null));
            owedEnd.Channel.Queue(frame => Reply(frame, owedEnd.Codec.Malformed));
            owedEnd.Answer(new ReleaseAnswer(ReleaseStatus.Released, ImmutableArray<ReleaseBlocker>.Empty, null));
            ScriptEndAnswer malformed = owedEnd.Subject.EndExecution(new ScriptEndRequest(Budget), CancellationToken.None);
            Assert.Equal(ScriptEndStatus.ReleaseOwed, malformed.Status);
            Assert.Equal(new[] { ChannelFrameKind.Activate, ChannelFrameKind.End, ChannelFrameKind.AwaitRelease, ChannelFrameKind.Retire }, owedEnd.Kinds());
            Assert.Equal(1, owedEnd.Channel.PendingReplies);
            Assert.Equal(0, owedEnd.Pause.Pauses);
            Assert.Equal(PredecessorStanding.Unreleased, owedEnd.Gate.Read().Standing);
        }


        [Fact]
        public void EndExecution_EndOrReleaseAnsweredUndelivered_KeepsTheReleaseUnknown_NeverAsksAgain_AndKeepsTheGateClosed()
        {
            var endUndelivered = new Case();
            endUndelivered.Activated();
            endUndelivered.Status(ChannelReplyStatus.Undelivered);
            ScriptEndAnswer first = endUndelivered.Subject.EndExecution(new ScriptEndRequest(Budget), CancellationToken.None);
            Assert.Equal(ScriptEndStatus.ReleaseOwed, first.Status);
            Assert.False(first.OutcomeKnown);
            Assert.Equal(new[] { ChannelFrameKind.Activate, ChannelFrameKind.End, ChannelFrameKind.Retire }, endUndelivered.Kinds());
            Assert.Equal(PredecessorStanding.Unreleased, endUndelivered.Gate.Read().Standing);
            var releaseUndelivered = new Case();
            releaseUndelivered.Activated();
            releaseUndelivered.Answer(new EndAnswer(EndStatus.TerminalReported, Terminal(), true, ImmutableArray<ReleaseBlocker>.Empty, null));
            releaseUndelivered.Status(ChannelReplyStatus.Undelivered);
            ScriptEndAnswer second = releaseUndelivered.Subject.EndExecution(new ScriptEndRequest(Budget), CancellationToken.None);
            Assert.Equal(ScriptEndStatus.ReleaseOwed, second.Status);
            Assert.Equal(new[] { ChannelFrameKind.Activate, ChannelFrameKind.End, ChannelFrameKind.AwaitRelease, ChannelFrameKind.Retire }, releaseUndelivered.Kinds());
            RunnerPredecessor held = releaseUndelivered.Gate.Read();
            Assert.Equal(PredecessorStanding.Unreleased, held.Standing);
            Assert.Equal("t-1", held.ReportedTerminalIdentity);
        }

        //◆ BoundInference:
        //◆   From:       A typed timeout answering End, and a typed timeout answering AwaitRelease after an Owed End
        //◆               with a terminal.
        //◆   Warrants:   Both return ReleaseOwed in the runtime deadline’s own words and ask nothing again. End
        //◆               produces no terminal; the AwaitRelease branch retains the one End already reported.
        [Fact]
        public void EndExecution_WhoseEndOrReleaseATypedDeadlineAnswers_KeepsTheReleaseUnknown_AndPreservesOnlyAnAlreadyReportedTerminal()
        {
            var endTimedOut = new Case();
            endTimedOut.Activated();
            endTimedOut.Channel.Queue(frame => Reply(frame, endTimedOut.Codec.EncodeTimeout(
                new TimeoutNotice(null, StopStanding.Requested, TerminalPersistence.Unconfirmed, null))));
            ScriptEndAnswer first = endTimedOut.Subject.EndExecution(new ScriptEndRequest(Budget), CancellationToken.None);
            Assert.Equal(ScriptEndStatus.ReleaseOwed, first.Status);
            Assert.False(first.OutcomeKnown);
            Assert.Equal("the execution deadline answered End; the release is unknown", first.Message);
            Assert.Equal(new[] { ChannelFrameKind.Activate, ChannelFrameKind.End, ChannelFrameKind.Retire }, endTimedOut.Kinds());
            Assert.Equal(PredecessorStanding.Unreleased, endTimedOut.Gate.Read().Standing);

            var releaseTimedOut = new Case();
            releaseTimedOut.Activated();
            releaseTimedOut.Answer(new EndAnswer(EndStatus.Owed, Terminal(), true, ImmutableArray<ReleaseBlocker>.Empty, null));
            releaseTimedOut.Channel.Queue(frame => Reply(frame, releaseTimedOut.Codec.EncodeTimeout(
                new TimeoutNotice(null, StopStanding.Requested, TerminalPersistence.Unconfirmed, null))));
            ScriptEndAnswer second = releaseTimedOut.Subject.EndExecution(new ScriptEndRequest(Budget), CancellationToken.None);
            Assert.Equal(ScriptEndStatus.ReleaseOwed, second.Status);
            Assert.True(second.OutcomeKnown);
            Assert.Equal(TerminalOutcome.Failed, second.Outcome);
            Assert.Equal("the execution deadline answered AwaitRelease; the release is unknown", second.Message);
            Assert.Equal(new[] { ChannelFrameKind.Activate, ChannelFrameKind.End, ChannelFrameKind.AwaitRelease, ChannelFrameKind.Retire }, releaseTimedOut.Kinds());
            Assert.Equal(0, releaseTimedOut.Pause.Pauses);
            RunnerPredecessor timedOutHeld = releaseTimedOut.Gate.Read();
            Assert.Equal(PredecessorStanding.Unreleased, timedOutHeld.Standing);
            Assert.Equal("t-1", timedOutHeld.ReportedTerminalIdentity);
        }

        //◆ BoundInference:
        //◆   From:       A Timeout-tagged End or AwaitRelease whose own body does not decode.
        //◆   Warrants:   Both take the malformed-answer exit in its own words and name no deadline. Release stays owed;
        //◆               End produces no terminal, and AwaitRelease keeps the one End already reported.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Record a real notice and declare only its body undecodable.
        //◇   Because:    The stimulus is a Timeout header whose strict read refuses, which is exactly what the real
        //◇               codec answers for a header-only or truncated notice. Only the body may vary; a payload
        //◇               that also loses its kind would meet an earlier branch and prove nothing.
        [Fact]
        public void EndExecution_WhoseEndOrReleaseCarriesAnUndecodableTimeoutBody_TakesTheMalformedAnswerExit_AndNamesNoDeadline()
        {
            var endHeaderOnly = new Case();
            endHeaderOnly.Activated();
            endHeaderOnly.Channel.Queue(frame => Reply(frame, endHeaderOnly.Codec.EncodeTimeout(
                new TimeoutNotice(null, StopStanding.Requested, TerminalPersistence.Unconfirmed, null))));
            endHeaderOnly.Codec.TimeoutBodyUndecodable = true;
            ScriptEndAnswer first = endHeaderOnly.Subject.EndExecution(new ScriptEndRequest(Budget), CancellationToken.None);
            Assert.Equal(ScriptEndStatus.ReleaseOwed, first.Status);
            Assert.False(first.OutcomeKnown);
            Assert.Equal("malformed End answer; the release is unknown", first.Message);
            Assert.Equal(new[] { ChannelFrameKind.Activate, ChannelFrameKind.End, ChannelFrameKind.Retire }, endHeaderOnly.Kinds());
            Assert.Equal(PredecessorStanding.Unreleased, endHeaderOnly.Gate.Read().Standing);

            var releaseHeaderOnly = new Case();
            releaseHeaderOnly.Activated();
            releaseHeaderOnly.Answer(new EndAnswer(EndStatus.Owed, Terminal(), true, ImmutableArray<ReleaseBlocker>.Empty, null));
            releaseHeaderOnly.Channel.Queue(frame => Reply(frame, releaseHeaderOnly.Codec.EncodeTimeout(
                new TimeoutNotice(null, StopStanding.Requested, TerminalPersistence.Unconfirmed, null))));
            releaseHeaderOnly.Codec.TimeoutBodyUndecodable = true;
            ScriptEndAnswer second = releaseHeaderOnly.Subject.EndExecution(new ScriptEndRequest(Budget), CancellationToken.None);
            Assert.Equal(ScriptEndStatus.ReleaseOwed, second.Status);
            Assert.True(second.OutcomeKnown);
            Assert.Equal(TerminalOutcome.Failed, second.Outcome);
            Assert.Equal("malformed AwaitRelease answer; the release is unknown", second.Message);
            Assert.Equal(new[] { ChannelFrameKind.Activate, ChannelFrameKind.End, ChannelFrameKind.AwaitRelease, ChannelFrameKind.Retire }, releaseHeaderOnly.Kinds());
            Assert.Equal(0, releaseHeaderOnly.Pause.Pauses);
            RunnerPredecessor stillHeld = releaseHeaderOnly.Gate.Read();
            Assert.Equal(PredecessorStanding.Unreleased, stillHeld.Standing);
            Assert.Equal("t-1", stillHeld.ReportedTerminalIdentity);
        }

        [Fact]
        public void EndExecution_OnALostTransport_AnswersRuntimeGone_AndTheGateStaysClosed()
        {
            var c = new Case();
            c.Activated();
            c.Status(ChannelReplyStatus.Disconnected);
            ScriptEndAnswer answer = c.Subject.EndExecution(new ScriptEndRequest(Budget), CancellationToken.None);
            Assert.Equal(ScriptEndStatus.RuntimeGone, answer.Status);
            Assert.Equal(PredecessorStanding.Unreleased, c.Gate.Read().Standing);
            Assert.Equal(1, c.Channel.CloseCalls);
        }

        [Fact]
        public void Activate_WithAMalformedAnswer_StaysUnknown_IsNeverAskedAgain_AndOnlyTheRetireFrameFollows()
        {
            var c = new Case();
            c.Start();
            c.Channel.Queue(frame => Reply(frame, c.Codec.Malformed));
            c.Answer(new RunActivationAnswer(RunActivationStatus.Activated, E1, null, RefusalExplanation.None));
            ScriptActivateAnswer answer = c.Activate();
            Assert.Equal(ScriptActivateStatus.Failed, answer.Status);
            Assert.Contains("unknown", answer.Message);
            Assert.Equal(new[] { ChannelFrameKind.Activate, ChannelFrameKind.Retire }, c.Kinds());
            Assert.Equal(1, c.Channel.PendingReplies);
            Assert.Equal(0, c.Pause.Pauses);
            RunnerPredecessor held = c.Gate.Read();
            Assert.Equal(PredecessorStanding.Unreleased, held.Standing);
            Assert.Null(held.Execution);
            Assert.False(held.ActivationAcknowledged);
        }

        [Fact]
        public void Activate_WhoseBudgetLapsesDuringAPauseBetweenRetries_AnswersExpired_AndRunsTheExitForTheNamedBindingOnly()
        {
            var named = new Case();
            named.Start();
            named.Answer(new RunActivationAnswer(RunActivationStatus.Unavailable, E1, null, RefusalExplanation.None));
            named.Pause.OnPause = () => named.Clock.Advance(Budget);
            named.Answer(new EndAnswer(EndStatus.TerminalReported, Terminal(), true, ImmutableArray<ReleaseBlocker>.Empty, null));
            named.Answer(new ReleaseAnswer(ReleaseStatus.Owed, ImmutableArray.Create(ReleaseBlocker.HandoffOwed), null));
            ScriptActivateAnswer expired = named.Activate();
            Assert.Equal(ScriptActivateStatus.Expired, expired.Status);
            Assert.Equal("e1", expired.ExecutionId);
            Assert.Equal(2, named.Pause.Pauses);
            Assert.Equal(new[] { ChannelFrameKind.Activate, ChannelFrameKind.End, ChannelFrameKind.AwaitRelease, ChannelFrameKind.Retire }, named.Kinds());
            RunnerPredecessor held = named.Gate.Read();
            Assert.Equal(PredecessorStanding.Unreleased, held.Standing);
            Assert.Equal("e1", held.Execution.ExecutionId);
            Assert.False(held.ActivationAcknowledged);
            var unnamed = new Case();
            unnamed.Start();
            unnamed.Answer(new RunActivationAnswer(RunActivationStatus.Uncertain, null, null, RefusalExplanation.None));
            unnamed.Pause.OnPause = () => unnamed.Clock.Advance(Budget);
            Assert.Equal(ScriptActivateStatus.Expired, unnamed.Activate().Status);
            Assert.Equal(new[] { ChannelFrameKind.Activate, ChannelFrameKind.Retire }, unnamed.Kinds());
            Assert.Equal("inv-1", unnamed.Gate.Read().InvocationId);
            Assert.Null(unnamed.Gate.Read().Execution);
        }

        [Fact]
        public void TheRetryPause_HoldsEachReAskUntilTheClockAdvances_AndALapseDuringItEndsWithTheBudgetExit()
        {
            var clock = new TimerSignallingClock();
            var channel = new ScriptedChannel();
            var launch = new ScriptedLaunch { StartAnswer = new RuntimeLaunchAnswer(RuntimeLaunchStatus.Started, Host, Runner, new ChannelBinding(Bootstrap, Host)) };
            var codec = new RecordingCodec();
            var gate = (NextTestGate)FixtureFactory.CreateGate();
            var subject = (FixtureEndpoint)FixtureFactory.CreateFixture(channel, launch, codec, gate, clock);
            subject.StartOwnedRuntime(new StartRuntimeRequest("script-1", Budget, Bootstrap), CancellationToken.None);
            channel.Queue(frame => Reply(frame, codec.EncodeActivationAnswer(new RunActivationAnswer(RunActivationStatus.Activated, E1, null, RefusalExplanation.None))));
            Assert.Equal(ScriptActivateStatus.Activated, subject.Activate(new ScriptActivateRequest("inv-1", null, null, null, Budget, Budget), CancellationToken.None).Status);
            var owed = new ReleaseAnswer(ReleaseStatus.Owed, ImmutableArray.Create(ReleaseBlocker.TerminalOwed), null);
            channel.Queue(frame => Reply(frame, codec.EncodeEndAnswer(new EndAnswer(EndStatus.Owed, null, true, ImmutableArray.Create(ReleaseBlocker.TerminalOwed), null))));
            channel.Queue(frame => Reply(frame, codec.EncodeReleaseAnswer(owed)));
            channel.Queue(frame => Reply(frame, codec.EncodeReleaseAnswer(owed)));
            ScriptEndAnswer ended = null;
            var ending = new Thread(() => ended = subject.EndExecution(new ScriptEndRequest(TimeSpan.FromMilliseconds(150)), CancellationToken.None));
            ending.Start();
            Assert.True(clock.TimerCreated.Wait(TimeSpan.FromSeconds(20)));
            Assert.Equal(3, channel.Sent.Count);
            clock.TimerCreated.Reset();
            clock.Advance(TimeSpan.FromMilliseconds(100));
            Assert.True(clock.TimerCreated.Wait(TimeSpan.FromSeconds(20)));
            Assert.Equal(4, channel.Sent.Count);
            clock.Advance(TimeSpan.FromMilliseconds(50));
            Assert.True(ending.Join(TimeSpan.FromSeconds(20)));
            Assert.Equal(ScriptEndStatus.Expired, ended.Status);
            Assert.Equal(new[] { ChannelFrameKind.Activate, ChannelFrameKind.End, ChannelFrameKind.AwaitRelease, ChannelFrameKind.AwaitRelease, ChannelFrameKind.Retire }, channel.Sent.Select(frame => frame.Kind).ToArray());
            Assert.Equal(PredecessorStanding.Unreleased, gate.Read().Standing);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Signal timer creation on FakeTimeProvider.
        //◇   Because:    The case can witness a Delay being armed before advancing time.
        private sealed class TimerSignallingClock : FakeTimeProvider
        {
            internal readonly ManualResetEventSlim TimerCreated = new ManualResetEventSlim(false);

            internal TimerSignallingClock() : base(new DateTimeOffset(2026, 10, 26, 12, 0, 0, TimeSpan.Zero)) { }

            public override ITimer CreateTimer(TimerCallback callback, object state, TimeSpan dueTime, TimeSpan period)
            {
                ITimer timer = base.CreateTimer(callback, state, dueTime, period);
                TimerCreated.Set();
                return timer;
            }
        }

        [Fact]
        public void Retire_WithoutEnd_SendsOneRetireFrameThenCloses_NeverOpensTheGate_AndIsOwedWhileTheCloseIsOwed()
        {
            var c = new Case();
            c.Activated();
            c.Channel.CloseAnswer = ChannelCloseAnswer.Owed;
            Assert.Equal(ScriptRetireAnswer.Owed, c.Subject.Retire(new ScriptRetireRequest(Budget), CancellationToken.None));
            Assert.Equal(new[] { ChannelFrameKind.Activate, ChannelFrameKind.Retire }, c.Kinds());
            Assert.Equal(2, c.Channel.SentBeforeFirstClose);
            c.Channel.CloseAnswer = ChannelCloseAnswer.Closed;
            Assert.Equal(ScriptRetireAnswer.Retired, c.Subject.Retire(new ScriptRetireRequest(Budget), CancellationToken.None));
            Assert.Single(c.Channel.Sent.Where(frame => frame.Kind == ChannelFrameKind.Retire));
            Assert.Equal(PredecessorStanding.Unreleased, c.Gate.Read().Standing);
            c.Launch.RetireAnswer = RuntimeLaunchRetireAnswer.Owed;
            Assert.Equal(ScriptRetireAnswer.Owed, c.Subject.Retire(new ScriptRetireRequest(Budget), CancellationToken.None));
        }

        private static ScriptRowRequest LoginRow(string password = "s3cr3t")
        {
            return Row("LoginWithWebAddressClientNameUserNamePassword", "https://login.example/", "acme", "ada", password);
        }

        private static void PassLines(Case c, int count)
        {
            for (int at = 0; at < count; at++)
                c.Answer(new LineAnswer(LineStatus.Passed, "ok", ContinuationKind.Continue, null, TerminalPersistence.NotApplicable));
        }

        [Fact]
        public void ExecuteLoginCourse_SendsTheEightFixedSubsteps_WithThe60sBudgetOnlyOnTheWaitFrame()
        {
            var c = new Case();
            c.Activated();
            PassLines(c, 8);
            ScriptRowAnswer answer = c.Subject.Execute(LoginRow(), CancellationToken.None);
            Assert.True(answer.Passed);
            Assert.True(answer.ContinueScript);
            Assert.Equal("Passed: ok", answer.Message);
            ChannelFrame[] sent = c.Channel.Sent.Where(frame => frame.Kind == ChannelFrameKind.Execute).ToArray();
            Assert.Equal(8, sent.Length);
            AuthoredLine[] lines = sent.Select(frame => c.Codec.DecodeExecute(frame.Payload, frame.RequestId).Line).ToArray();
            Assert.Equal(new[]
            {
                CommandIntent.EstablishSession, CommandIntent.ReplaceText, CommandIntent.ActivateTarget,
                CommandIntent.ReplaceText, CommandIntent.ActivateTarget, CommandIntent.ReplaceText,
                CommandIntent.ActivateTarget, CommandIntent.WaitCondition
            }, lines.Select(line => line.Intent).ToArray());
            Assert.DoesNotContain(lines, line => line.Intent == CommandIntent.SetOperationTimeout);
            Assert.DoesNotContain(lines, line => line.Intent == CommandIntent.ResetOperationTimeout);
            for (int at = 0; at < lines.Length - 1; at++) Assert.Null(lines[at].OperationTimeout);
            Assert.Equal(TimeSpan.FromSeconds(60), lines[7].OperationTimeout);
            Assert.Equal(8, sent.Select(frame => frame.RequestId).Distinct().Count());
            foreach (ChannelFrame frame in sent)
                Assert.DoesNotContain("s3cr3t", c.Codec.DecodeExecute(frame.Payload, frame.RequestId).Line.Command ?? "");
        }

        [Fact]
        public void ExecuteLoginCourse_UsesItsActivationTimeoutOnlyForTheSevenEarlySteps()
        {
            foreach (TimeSpan configured in new[] { TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(45) })
            {
                var c = new Case();
                c.Activated(configured);
                Assert.Equal(ScriptActivateStatus.Failed,
                    c.Activate(loginStepTimeout: configured + TimeSpan.FromSeconds(1)).Status);
                PassLines(c, 9);

                Assert.True(c.Subject.Execute(LoginRow(), CancellationToken.None).Passed);
                Assert.True(c.Subject.Execute(Row("ActivateTarget", "#save"), CancellationToken.None).Passed);
                AuthoredLine[] lines = c.Channel.Sent.Where(frame => frame.Kind == ChannelFrameKind.Execute)
                    .Select(frame => c.Codec.DecodeExecute(frame.Payload, frame.RequestId).Line).ToArray();
                Assert.Equal(9, lines.Length);
                Assert.All(lines.Take(7), line => Assert.Equal(configured, line.OperationTimeout));
                Assert.Equal(TimeSpan.FromSeconds(60), lines[7].OperationTimeout);
                Assert.Equal(CommandIntent.WaitCondition, lines[7].Intent);
                Assert.Null(lines[8].OperationTimeout);
                Assert.Equal(CommandIntent.ActivateTarget, lines[8].Intent);
            }
        }

        [Fact]
        public void ExecuteLoginCourse_StopsAtTheFirstFailingSubstepBeforeTheWait_NamesThatStep_AndNeverSendsTheWait()
        {
            var c = new Case();
            c.Activated();
            PassLines(c, 3);
            c.Answer(new LineAnswer(LineStatus.FailedStop, "value mismatch", ContinuationKind.Stop, null, TerminalPersistence.NotApplicable));
            ScriptRowAnswer answer = c.Subject.Execute(LoginRow(), CancellationToken.None);
            Assert.Equal(ScriptRowStatus.FailedStop, answer.Status);
            Assert.False(answer.Passed);
            Assert.False(answer.ContinueScript);
            Assert.StartsWith("ReplaceText(txtNewUserName): FailedStop: value mismatch", answer.Message);
            Assert.DoesNotContain("s3cr3t", answer.Message);
            Assert.Equal(4, c.Channel.Sent.Count(frame => frame.Kind == ChannelFrameKind.Execute));
        }

        //◆ Scope:
        //◆   Covers:     Stopping on a typed LineStatus.Cancelled in an Answered reply for an early login step. The
        //◆               result names that step and no later frame is sent.
        //◆   Excludes:   Caller-token withdrawal. This case uses CancellationToken.None.
        [Fact]
        public void ExecuteLoginCourse_WhenAnEarlySubstepsReplyIsCancelled_StopsImmediately_WithZeroExtraFrames()
        {
            var c = new Case();
            c.Activated();
            PassLines(c, 1);
            c.Answer(new LineAnswer(LineStatus.Cancelled, "the caller withdrew this line", ContinuationKind.Stop, null, TerminalPersistence.NotApplicable));
            ScriptRowAnswer answer = c.Subject.Execute(LoginRow(), CancellationToken.None);
            Assert.Equal(ScriptRowStatus.Cancelled, answer.Status);
            Assert.StartsWith("ReplaceText(txtCompanyId): Cancelled: the caller withdrew this line", answer.Message);
            Assert.Equal(2, c.Channel.Sent.Count(frame => frame.Kind == ChannelFrameKind.Execute));
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Exercise both FailedContinue/Continue and Expired/Stop.
        //◇   Because:    The first needs a separate course latch. The second is already stopped by the line result.
        [Fact]
        public void ExecuteLoginCourse_WhenTheToolbarWaitFails_StopsWithExactlyEightFrames_LatchesEitherWay_AndSendsNoLaterRow()
        {
            foreach (var shape in new[]
            {
                Tuple.Create(LineStatus.FailedContinue, ContinuationKind.Continue, ScriptRowStatus.FailedContinue),
                Tuple.Create(LineStatus.Expired, ContinuationKind.Stop, ScriptRowStatus.Expired)
            })
            {
                var c = new Case();
                c.Activated();
                PassLines(c, 7);
                c.Answer(new LineAnswer(shape.Item1, "wrong credentials: no toolbar", shape.Item2, null, TerminalPersistence.NotApplicable));
                ScriptRowAnswer answer = c.Subject.Execute(LoginRow(), CancellationToken.None);
                Assert.Equal(shape.Item3, answer.Status);
                Assert.False(answer.Passed);
                Assert.False(answer.ContinueScript);
                Assert.StartsWith("WaitCondition(feature toolbar visible): " + shape.Item3 + ": wrong credentials: no toolbar", answer.Message);
                Assert.Contains("call #1", answer.Message);
                ChannelFrame[] sent = c.Channel.Sent.Where(frame => frame.Kind == ChannelFrameKind.Execute).ToArray();
                Assert.Equal(8, sent.Length);
                Assert.DoesNotContain(sent, frame => c.Codec.DecodeExecute(frame.Payload, frame.RequestId).Line.Intent == CommandIntent.ResetOperationTimeout);
                ScriptRowAnswer later = c.Subject.Execute(Row("ActivateTarget", "#next"), CancellationToken.None);
                Assert.Equal(ScriptRowStatus.Refused, later.Status);
                Assert.False(later.ContinueScript);
                Assert.StartsWith("Refused: an earlier row stopped the script; nothing was sent", later.Message);
                Assert.Contains("call #2 stopped by call #1 (" + shape.Item3 + ")", later.Message);
                Assert.Equal(8, c.Channel.Sent.Count(frame => frame.Kind == ChannelFrameKind.Execute));
            }
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Cancel a real caller token in the scripted channel after the first Passed reply.
        //◇   Because:    The next step reaches the shared pre-dispatch check, sends no additional frame and answers
        //◇               Cancelled without a supported-completion failure.
        [Fact]
        public void ExecuteLoginCourse_WhenTheRealCallerTokenIsCancelledAfterTheFirstPassedFrame_SendsNoLaterFrame()
        {
            var c = new Case();
            c.Activated();
            using (var withdrawal = new CancellationTokenSource())
            {
                c.Channel.Queue(frame =>
                {
                    withdrawal.Cancel();
                    return Reply(frame, c.Codec.EncodeLineAnswer(
                        new LineAnswer(LineStatus.Passed, "ok", ContinuationKind.Continue, null, TerminalPersistence.NotApplicable)));
                });
                ScriptRowAnswer answer = c.Subject.Execute(LoginRow(), withdrawal.Token);
                Assert.Equal(ScriptRowStatus.Cancelled, answer.Status);
                Assert.False(answer.ContinueScript);
                Assert.StartsWith("ReplaceText(txtCompanyId): Cancelled: withdrawn before this line was sent", answer.Message);
                Assert.Equal(1, c.Channel.Sent.Count(frame => frame.Kind == ChannelFrameKind.Execute));
                Assert.Equal(0, c.Channel.PendingReplies);
            }
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Start the ordinary row with a genuinely cancelled caller token.
        //◇   Because:    The same dispatch check must prevent a frame on the single-line path.
        [Fact]
        public void Execute_WithTheOrdinaryRow_WhenTheCallerIsAlreadyCancelled_SendsNoFrame_AndAnswersCancelled()
        {
            var c = new Case();
            c.Activated();
            using (var withdrawal = new CancellationTokenSource())
            {
                withdrawal.Cancel();
                ScriptRowAnswer answer = c.Subject.Execute(Row("ActivateTarget", "#save"), withdrawal.Token);
                Assert.Equal(ScriptRowStatus.Cancelled, answer.Status);
                Assert.False(answer.ContinueScript);
                Assert.StartsWith("Cancelled: withdrawn before this line was sent", answer.Message);
                Assert.Empty(c.Channel.Sent.Where(frame => frame.Kind == ChannelFrameKind.Execute));
            }
        }
    }
}
