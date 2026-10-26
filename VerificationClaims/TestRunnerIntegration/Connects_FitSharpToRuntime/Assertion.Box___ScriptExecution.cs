// ◆ ScriptExecution box claims over a real named pipe: the box's fixture side and its declared server composition
//   cooperating through activation, a row, the end and the release, healthy and with an undeliverable row answer.
using System;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Maintains_ExecutionRecord;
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
        public void OverARealPipe_TheFixtureActivatesRunsARowEndsAndIsReleased_OpeningTheNextTest_WithoutStoppingTheHost()
        {
            RunnerScope runner = FitSharpToRuntimeBox.CreateRunnerScope();
            var pairing = new ChannelPairing(runner);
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
            Assert.Equal(ScriptRetireAnswer.Retired, pairing.Fixture.Retire(new ScriptRetireRequest(Budget), CancellationToken.None));
            Assert.Equal(1, pairing.Processes.LaunchCalls);

            var next = new ChannelPairing(runner);
            Assert.Equal(StartRuntimeStatus.Started, next.Start().Status);
            Assert.Equal(ScriptActivateStatus.Activated, next.Fixture.Activate(Activation("inv-box-2"), CancellationToken.None).Status);
            RunnerPredecessor named = next.Run.Activations.Single().Predecessor;
            Assert.Equal(PredecessorStanding.None, named.Standing);
            Assert.Null(named.InvocationId);
            next.Fixture.Retire(new ScriptRetireRequest(Budget), CancellationToken.None);
            Assert.True(next.Run.BoundaryReported.Wait(Budget));
            Assert.Equal(ServeRetireAnswer.Retired, next.RetireServer());
        }

        [Fact]
        public void OverARealPipe_AnUndeliverableRowAnswerIsUnestablishedStop_TheEndExitRuns_AndTheNextTestIsNotReleased()
        {
            RunnerScope runner = FitSharpToRuntimeBox.CreateRunnerScope();
            var pairing = new ChannelPairing(runner);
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
            pairing.Run.ReleaseAnswer = new ReleaseAnswer(ReleaseStatus.Owed, ImmutableArray.Create(ReleaseBlocker.LineFactsOwed));
            ScriptEndAnswer ended = pairing.Fixture.EndExecution(new ScriptEndRequest(TimeSpan.FromSeconds(1)), CancellationToken.None);
            Assert.Equal(ScriptEndStatus.Expired, ended.Status);
            Assert.Contains("LineFactsOwed", ended.Message);
            Assert.Single(pairing.Run.Ends);
            Assert.InRange(pairing.Run.Releases.Count, 2, 11);
            Assert.True(pairing.Run.BoundaryReported.Wait(Budget));
            Assert.Equal(BoundaryObservationKind.Disconnected, pairing.Run.Boundaries.Single().Observation);
            Assert.Equal(ServeRetireAnswer.Retired, pairing.RetireServer());

            var next = new ChannelPairing(runner);
            Assert.Equal(StartRuntimeStatus.Started, next.Start().Status);
            next.Run.ActivateAnswer = new RunActivationAnswer(RunActivationStatus.PredecessorUnsettled, new ExecutionBinding(new StorageRoot("box-root"), "box-e2", "box-a2"), null, RefusalExplanation.None);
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
        }
    }
}
