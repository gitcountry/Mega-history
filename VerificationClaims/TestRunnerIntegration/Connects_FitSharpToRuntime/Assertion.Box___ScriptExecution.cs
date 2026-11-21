//◆ Scope: Checks fixture/server cooperation over a real pipe through activation, row, end and release.
using System;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestRunnerIntegration.Connects_FitSharpToRuntime;
using Xunit;

namespace Mega.Tests.TestRunnerIntegration.Connects_FitSharpToRuntime
{
    public sealed class ScriptExecutionBoxTest
    {
        private static readonly TimeSpan Budget = ChannelPairing.Budget;

        private static ScriptActivateRequest Activation(string invocation)
        {
            return new ScriptActivateRequest(invocation, new ExternalReferences("run-d2", "test-d2", "1"), null, null, Budget, Budget);
        }

        private static ScriptRowRequest Row(int row, params string[] cells)
        {
            return new ScriptRowRequest(row, ImmutableArray.Create(cells), "group", "page", Budget);
        }

        [Fact]
        public void OverARealPipe_TheFixtureKeepsNeutralDistinctFromPassed_AndContinuesToAHealthyRow()
        {
            ChannelPairings.With(pairings =>
            {
                var pairing = pairings.Create(FitSharpToRuntimeBox.CreateRunnerScope());
                Assert.Equal(StartRuntimeStatus.Started, pairing.Start().Status);
                Assert.Equal(ScriptActivateStatus.Activated, pairing.Fixture.Activate(Activation("inv-neutral-box"), CancellationToken.None).Status);
                pairing.Run.QueueLine(new LineAnswer(LineStatus.Neutral, "condition expired", ContinuationKind.Continue, null, TerminalPersistence.NotApplicable));
                ScriptRowAnswer neutral = pairing.Fixture.Execute(Row(1, "WaitCondition", "#hidden", "Neutral", "visible"), CancellationToken.None);
                Assert.Equal(ScriptRowStatus.Neutral, neutral.Status);
                Assert.False(neutral.Passed);
                Assert.True(neutral.ContinueScript);
                Assert.Equal("Neutral: condition expired", neutral.Message);
                pairing.Run.QueueLine(new LineAnswer(LineStatus.Passed, "later progress", ContinuationKind.Continue, null, TerminalPersistence.NotApplicable));
                ScriptRowAnswer later = pairing.Fixture.Execute(Row(2, "ResetOperationTimeout", ""), CancellationToken.None);
                Assert.Equal(ScriptRowStatus.Passed, later.Status);
                Assert.True(later.Passed);
                Assert.Equal(2, pairing.Run.Lines.Count);
                Assert.Equal(ScriptEndStatus.Released, pairing.Fixture.EndExecution(new ScriptEndRequest(Budget), CancellationToken.None).Status);
            });
        }

        [Fact]
        public void OverARealPipe_TheFixtureActivatesRunsARowEndsAndIsReleased_OpeningTheNextTest_WithoutStoppingTheHost()
        {
            ChannelPairings.With(pairings =>
            {
                RunnerScope runner = FitSharpToRuntimeBox.CreateRunnerScope();
                var pairing = pairings.Create(runner);
                StartRuntimeAnswer started = pairing.Start();
                Assert.Equal(StartRuntimeStatus.Started, started.Status);
                Assert.Equal(pairing.Self.Pid, started.Host.Pid);
                Assert.Equal(LaunchBootstrap.ArgumentCount, pairing.Processes.Launched.Arguments.Length);
                Assert.Equal(ProcessContainment.None, pairing.Processes.Launched.Containment);
                ScriptActivateAnswer activated = pairing.Fixture.Activate(Activation("inv-box-1"), CancellationToken.None);
                Assert.Equal(ScriptActivateStatus.Activated, activated.Status);
                Assert.Equal("box-e1", activated.ExecutionId);
                RunActivationRequest received = pairing.Run.Activations.Single();
                Assert.Equal("inv-box-1", received.InvocationId);
                Assert.Equal(pairing.Self.Pid, received.Runner.Pid);
                Assert.Equal(pairing.Self.StartTime.UtcTicks, received.Runner.StartTime.UtcTicks);
                Assert.Equal(pairing.Processes.Launched.Arguments[LaunchBootstrap.ArgumentRunnerPid], received.Runner.Pid.ToString(System.Globalization.CultureInfo.InvariantCulture));
                Assert.Equal(pairing.Processes.Launched.Arguments[LaunchBootstrap.ArgumentRunnerStartUtcTicks], received.Runner.StartTime.UtcTicks.ToString(System.Globalization.CultureInfo.InvariantCulture));
                Assert.Equal(PredecessorStanding.None, received.Predecessor.Standing);
                pairing.Run.QueueLine(new LineAnswer(LineStatus.Passed, "navigated", ContinuationKind.Continue, null, TerminalPersistence.NotApplicable));
                ScriptRowAnswer row = pairing.Fixture.Execute(Row(1, "Navigate", "https://app.example/start"), CancellationToken.None);
                Assert.True(row.Passed);
                Assert.True(row.ContinueScript);
                Assert.Equal("Passed: navigated", row.Message);
                ExecuteRequest line = pairing.Run.Lines.Single();
                Assert.Equal(CommandIntent.Navigate, line.Line.Intent);
                Assert.Equal("https://app.example/start", line.Line.Target);
                Assert.Equal("box-e1", line.Binding.ExecutionId);
                ScriptEndAnswer ended = pairing.Fixture.EndExecution(new ScriptEndRequest(Budget), CancellationToken.None);
                Assert.Equal(ScriptEndStatus.Released, ended.Status);
                Assert.True(ended.OutcomeKnown);
                Assert.Equal(TerminalOutcome.Succeeded, ended.Outcome);
                Assert.Equal("box-t1", pairing.Run.Releases.Single().TerminalIdentity);
                Assert.True(pairing.Run.BoundaryReported.Wait(Budget));
                Assert.Equal(ServeRetireAnswer.Retired, pairing.RetireServer());
                Assert.Equal(ScriptRetireAnswer.Released, pairing.Fixture.Retire(new ScriptRetireRequest(Budget), CancellationToken.None));
                Assert.Equal(1, pairing.Processes.LaunchCalls);

                var next = pairings.Create(runner);
                Assert.Equal(StartRuntimeStatus.Started, next.Start().Status);
                Assert.Equal(ScriptActivateStatus.Activated, next.Fixture.Activate(Activation("inv-box-2"), CancellationToken.None).Status);
                RunnerPredecessor named = next.Run.Activations.Single().Predecessor;
                Assert.Equal(PredecessorStanding.None, named.Standing);
                Assert.Null(named.InvocationId);
                next.Fixture.Retire(new ScriptRetireRequest(Budget), CancellationToken.None);
                Assert.True(next.Run.BoundaryReported.Wait(Budget));
                Assert.Equal(ServeRetireAnswer.Retired, next.RetireServer());
            });
        }

        [Fact]
        public void OverARealPipe_AnUndeliverableRowAnswerIsUnestablishedStop_TheEndExitRuns_AndTheNextTestIsNotReleased()
        {
            ChannelPairings.With(pairings =>
            {
                RunnerScope runner = FitSharpToRuntimeBox.CreateRunnerScope();
                var pairing = pairings.Create(runner);
                Assert.Equal(StartRuntimeStatus.Started, pairing.Start().Status);
                Assert.Equal(ScriptActivateStatus.Activated, pairing.Fixture.Activate(Activation("inv-box-1"), CancellationToken.None).Status);
                pairing.Run.QueueLine(new LineAnswer(LineStatus.Passed, new string('x', ChannelPairing.MaxFrameBytes), ContinuationKind.Continue, null, TerminalPersistence.NotApplicable));
                pairing.Run.QueueLine(new LineAnswer(LineStatus.Passed, "a replayed effect", ContinuationKind.Continue, null, TerminalPersistence.NotApplicable));
                ScriptRowAnswer row = pairing.Fixture.Execute(Row(1, "ActivateTarget", "#save"), CancellationToken.None);
                Assert.False(row.Passed);
                Assert.False(row.ContinueScript);
                Assert.StartsWith("Unestablished: ", row.Message);
                ScriptRowAnswer later = pairing.Fixture.Execute(Row(2, "ActivateTarget", "#save"), CancellationToken.None);
                Assert.False(later.ContinueScript);
                Assert.StartsWith("Refused: ", later.Message);
                Assert.Single(pairing.Run.Lines);
                pairing.Run.ReleaseAnswer = new ReleaseAnswer(ReleaseStatus.Owed, ImmutableArray.Create(ReleaseBlocker.LineFactsOwed), null);
                ScriptEndAnswer ended = pairing.Fixture.EndExecution(new ScriptEndRequest(TimeSpan.FromSeconds(1)), CancellationToken.None);
                Assert.Equal(ScriptEndStatus.Expired, ended.Status);
                Assert.Contains("LineFactsOwed", ended.Message);
                Assert.Single(pairing.Run.Ends);
                Assert.InRange(pairing.Run.Releases.Count, 2, 11);
                Assert.True(pairing.Run.BoundaryReported.Wait(Budget));
                Assert.Equal(BoundaryObservationKind.Disconnected, pairing.Run.Boundaries.Single().Observation);
                Assert.Equal(ServeRetireAnswer.Retired, pairing.RetireServer());

                var next = pairings.Create(runner);
                Assert.Equal(StartRuntimeStatus.Started, next.Start().Status);
                next.Run.ActivateAnswer = new RunActivationAnswer(RunActivationStatus.PredecessorUnsettled, ScriptedRunControl.DerivedBinding, null, RefusalExplanation.None);
                Assert.Equal(ScriptActivateStatus.PredecessorUnsettled, next.Fixture.Activate(Activation("inv-box-2"), CancellationToken.None).Status);
                RunnerPredecessor named = next.Run.Activations.Single().Predecessor;
                Assert.Equal(PredecessorStanding.Unreleased, named.Standing);
                Assert.Equal("inv-box-1", named.InvocationId);
                Assert.Equal("box-e1", named.Execution.ExecutionId);
                Assert.Equal("box-t1", named.ReportedTerminalIdentity);
                Assert.True(named.ActivationAcknowledged);
                Assert.True(next.Run.BoundaryReported.Wait(Budget));
                Assert.Equal(BoundaryObservationKind.Disconnected, next.Run.Boundaries.Single().Observation);
                Assert.Empty(next.Run.Ends);
                Assert.Empty(next.Run.Releases);
                next.Fixture.Retire(new ScriptRetireRequest(Budget), CancellationToken.None);
                Assert.Single(next.Run.Boundaries);
                Assert.Equal(ServeRetireAnswer.Retired, next.RetireServer());
                Assert.Equal(1, pairing.Processes.LaunchCalls);
            });
        }

        [Fact]
        public void OverARealPipe_AnAssertionFailureAfterStart_RetiresItsPairing_WhileADistinctPairingCompletes()
        {
            ChannelPairings.With(healthyPairings =>
            {
                ChannelPairing healthy = healthyPairings.Create(FitSharpToRuntimeBox.CreateRunnerScope());
                Assert.Equal(StartRuntimeStatus.Started, healthy.Start().Status);
                ChannelPairing failed = null;
                var primary = new InvalidOperationException("case assertion failed immediately after Start");
                Exception observed = Record.Exception(() => ChannelPairings.With(failedPairings =>
                {
                    failed = failedPairings.Create(FitSharpToRuntimeBox.CreateRunnerScope());
                    Assert.Equal(StartRuntimeStatus.Started, failed.Start().Status);
                    throw primary;
                }));
                Assert.Same(primary, observed);
                Assert.True(failed.CleanupComplete);
                Assert.False(healthy.CleanupComplete);
                Assert.NotEqual(healthy.Bootstrap.Endpoint, failed.Bootstrap.Endpoint);
                Assert.Equal(ScriptActivateStatus.Activated, healthy.Fixture.Activate(Activation("inv-independent"), CancellationToken.None).Status);
                healthy.Run.QueueLine(new LineAnswer(LineStatus.Passed, "independent progress", ContinuationKind.Continue, null, TerminalPersistence.NotApplicable));
                ScriptRowAnswer row = healthy.Fixture.Execute(Row(1, "Navigate", "https://app.example/independent"), CancellationToken.None);
                Assert.True(row.Passed);
                Assert.True(row.ContinueScript);
                ScriptEndAnswer ended = healthy.Fixture.EndExecution(new ScriptEndRequest(Budget), CancellationToken.None);
                Assert.Equal(ScriptEndStatus.Released, ended.Status);
                Assert.Equal(TerminalOutcome.Succeeded, ended.Outcome);
            });
        }

        private static ScriptActivateRequest Activation(string invocation, TimeSpan budget, TimeSpan releaseBudget)
        {
            return new ScriptActivateRequest(invocation, new ExternalReferences("run-d2", "test-d2", "1"), null, null, budget, releaseBudget);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Observe the predecessor on a second pairing sharing the runner scope.
        //◇   Because:    The real outgoing activation carries the gate's retained identity to the runtime-side
        //◇               recorder.
        private static RunnerPredecessor PredecessorTheNextFixtureNames(ChannelPairings pairings, RunnerScope runner)
        {
            var next = pairings.Create(runner);
            Assert.Equal(StartRuntimeStatus.Started, next.Start().Status);
            Assert.Equal(ScriptActivateStatus.Activated, next.Fixture.Activate(Activation("inv-box-next"), CancellationToken.None).Status);
            RunnerPredecessor named = next.Run.Activations.Single().Predecessor;
            next.Fixture.Retire(new ScriptRetireRequest(Budget), CancellationToken.None);
            Assert.True(next.Run.BoundaryReported.Wait(Budget));
            Assert.Equal(ServeRetireAnswer.Retired, next.RetireServer());
            return named;
        }

        private static void AssertTheFailedPairingEndedItsChannel(ChannelPairing pairing)
        {
            Assert.True(pairing.Run.BoundaryReported.Wait(Budget));
            Assert.Equal(BoundaryObservationKind.Disconnected, pairing.Run.Boundaries.Single().Observation);
            Assert.Equal(ServeRetireAnswer.Retired, pairing.RetireServer());
        }

        [Fact]
        public void OverARealPipe_AnActivationAnswerNamingNoBinding_EndsItsChannel_AndOnlyADecodedRefusalReopensItsFreshGate()
        {
            ChannelPairings.With(pairings =>
            {
                foreach (var shape in new[]
                {
                    Tuple.Create(new RunActivationAnswer(RunActivationStatus.PredecessorUnsettled, null, null, RefusalExplanation.None), ScriptActivateStatus.PredecessorUnsettled, PredecessorStanding.Unreleased),
                    Tuple.Create(new RunActivationAnswer(RunActivationStatus.Refused, null, null, RefusalExplanation.Conflict), ScriptActivateStatus.Refused, PredecessorStanding.None),
                    Tuple.Create(new RunActivationAnswer(RunActivationStatus.Refused, null, null, RefusalExplanation.Invalid), ScriptActivateStatus.Refused, PredecessorStanding.None),
                    Tuple.Create(new RunActivationAnswer(RunActivationStatus.Cancelled, null, null, RefusalExplanation.None), ScriptActivateStatus.Cancelled, PredecessorStanding.Unreleased)
                })
                {
                    RunnerScope runner = FitSharpToRuntimeBox.CreateRunnerScope();
                    var pairing = pairings.Create(runner);
                    Assert.Equal(StartRuntimeStatus.Started, pairing.Start().Status);
                    pairing.Run.ActivateAnswer = shape.Item1;
                    ScriptActivateAnswer answer = pairing.Fixture.Activate(Activation("inv-box-null"), CancellationToken.None);
                    Assert.Equal(shape.Item2, answer.Status);
                    Assert.Null(answer.ExecutionId);
                    Assert.Single(pairing.Run.Activations);
                    Assert.Empty(pairing.Run.Ends);
                    Assert.Empty(pairing.Run.Releases);
                    AssertTheFailedPairingEndedItsChannel(pairing);
                    RunnerPredecessor held = PredecessorTheNextFixtureNames(pairings, runner);
                    Assert.Equal(shape.Item3, held.Standing);
                    Assert.Equal(shape.Item3 == PredecessorStanding.None ? null : "inv-box-null", held.InvocationId);
                    if (shape.Item3 == PredecessorStanding.None) Assert.Null(held.Host);
                    else Assert.NotNull(held.Host);
                    Assert.Null(held.Execution);
                    Assert.False(held.ActivationAcknowledged);
                }
            });
        }

        [Fact]
        public void OverARealPipe_AnActivationAnswerNamingABinding_ArrivesIntact_AndRunsTheEndCourseForThatExactBinding()
        {
            ChannelPairings.With(pairings =>
            {
                foreach (var shape in new[]
                {
                    Tuple.Create(new RunActivationAnswer(RunActivationStatus.Refused, ScriptedRunControl.DerivedBinding, null, RefusalExplanation.None), ScriptActivateStatus.Refused),
                    Tuple.Create(new RunActivationAnswer(RunActivationStatus.Failed, ScriptedRunControl.DerivedBinding, FrozenPolicyKind.Resolved, RefusalExplanation.None), ScriptActivateStatus.Failed)
                })
                {
                    foreach (bool released in new[] { true, false })
                    {
                        RunnerScope runner = FitSharpToRuntimeBox.CreateRunnerScope();
                        var pairing = pairings.Create(runner);
                        Assert.Equal(StartRuntimeStatus.Started, pairing.Start().Status);
                        pairing.Run.ActivateAnswer = shape.Item1;
                        if (!released) pairing.Run.ReleaseAnswer = new ReleaseAnswer(ReleaseStatus.Owed, ImmutableArray.Create(ReleaseBlocker.CleanupNotObserved), null);
                        ScriptActivateAnswer answer = pairing.Fixture.Activate(Activation("inv-box-bound", Budget, TimeSpan.FromSeconds(1)), CancellationToken.None);
                        Assert.Equal(shape.Item2, answer.Status);
                        Assert.Equal("box-e2", answer.ExecutionId);
                        Assert.Single(pairing.Run.Activations);
                        EndRequest end = pairing.Run.Ends.Single();
                        Assert.Equal("box-e2", end.Binding.ExecutionId);
                        Assert.Equal("box-a2", end.Binding.ActivationId);
                        Assert.Equal(ScriptedRunControl.DerivedBinding.Root.Identity, end.Binding.Root.Identity);
                        Assert.Equal("box-e2", pairing.Run.Releases.First().Binding.ExecutionId);
                        AssertTheFailedPairingEndedItsChannel(pairing);
                        RunnerPredecessor held = PredecessorTheNextFixtureNames(pairings, runner);
                        if (released)
                        {
                            Assert.Equal(PredecessorStanding.None, held.Standing);
                        }
                        else
                        {
                            Assert.Equal(PredecessorStanding.Unreleased, held.Standing);
                            Assert.Equal("inv-box-bound", held.InvocationId);
                            Assert.Equal("box-e2", held.Execution.ExecutionId);
                            Assert.False(held.ActivationAcknowledged);
                        }
                    }
                }
            });
        }

        [Fact]
        public void OverARealPipe_AnUncertainActivationWithABinding_IsAskedAgainUntilTheBudget_ThenRunsTheEndCourseForThatBinding()
        {
            ChannelPairings.With(pairings =>
            {
                RunnerScope runner = FitSharpToRuntimeBox.CreateRunnerScope();
                var pairing = pairings.Create(runner);
                Assert.Equal(StartRuntimeStatus.Started, pairing.Start().Status);
                pairing.Run.ActivateAnswer = new RunActivationAnswer(RunActivationStatus.Uncertain, ScriptedRunControl.DerivedBinding, FrozenPolicyKind.Resolved, RefusalExplanation.None);
                pairing.Run.ReleaseAnswer = new ReleaseAnswer(ReleaseStatus.Owed, ImmutableArray.Create(ReleaseBlocker.CleanupNotObserved), null);
                ScriptActivateAnswer answer = pairing.Fixture.Activate(Activation("inv-box-unknown", TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1)), CancellationToken.None);
                Assert.Equal(ScriptActivateStatus.Expired, answer.Status);
                Assert.Equal("box-e2", answer.ExecutionId);
                Assert.True(pairing.Run.Activations.Count >= 2);
                Assert.All(pairing.Run.Activations, request => Assert.Equal("inv-box-unknown", request.InvocationId));
                Assert.Equal("box-e2", pairing.Run.Ends.Single().Binding.ExecutionId);
                AssertTheFailedPairingEndedItsChannel(pairing);
                RunnerPredecessor held = PredecessorTheNextFixtureNames(pairings, runner);
                Assert.Equal(PredecessorStanding.Unreleased, held.Standing);
                Assert.Equal("inv-box-unknown", held.InvocationId);
                Assert.Equal("box-e2", held.Execution.ExecutionId);
                Assert.False(held.ActivationAcknowledged);
            });
        }
    }
}
