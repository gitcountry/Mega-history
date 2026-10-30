// ◆ The real fixture/codec/gate consumes a real lifecycle's numeric-invalid pre-acquisition refusal without adopting
//   it.
using System.Linq;
using System.Threading;
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestRunnerIntegration.Connects_FitSharpToRuntime;
using Xunit;

namespace Mega.Tests.TestRunnerIntegration.Connects_FitSharpToRuntime
{
    // [Constraint] Pair only: both public boxes and the authenticated pipe are real; record, authority, handoff,
    //   browser/capture/process neighbours are local. No stock runner, durable storage or native host exit is claimed.
    public sealed class Controls_LiveExecutionPairTest
    {
        [Fact]
        public void Activate_NumericInvalidDurationIsRefusedBeforeAcquisition_WithoutReplacingTheAcknowledgedPredecessor_ThenThePermittedInvocationReleases()
        {
            PreAcquireCase.With(test =>
            {
                PreAcquirePeer a = test.Create("A");
                ScriptActivateAnswer admitted = a.StartAndActivate(null);
                Assert.Equal(ScriptActivateStatus.Activated, admitted.Status);
                Assert.Single(a.Authority.Acquires);
                Assert.Single(a.Record.Activations);
                Assert.Single(a.Capture.Starts);
                a.Handoff.Available = false;
                ScriptEndAnswer earlyEnd = a.Fixture.EndExecution(new ScriptEndRequest(System.TimeSpan.FromSeconds(1)), CancellationToken.None);
                Assert.Equal(ScriptEndStatus.Expired, earlyEnd.Status);
                Assert.True(earlyEnd.OutcomeKnown);
                Assert.Equal(TerminalOutcome.Succeeded, earlyEnd.Outcome);
                Assert.NotNull(a.Record.Terminal);
                Assert.True(a.Handoff.UnavailableOffers > 0, "the configured handoff unavailability was not reached");
                Assert.Equal(ScriptRetireAnswer.Retired, a.Fixture.Retire(new ScriptRetireRequest(PreAcquireCase.Budget), CancellationToken.None));
                Assert.Equal(RunRetireStatus.Owed, a.Run.Retire(test.RetireRequest(), CancellationToken.None).Status);
                Assert.False(a.Authority.Released);

                PreAcquirePeer invalid = test.Create("B", a);
                ScriptActivateAnswer refused = invalid.StartAndActivate("0");
                Assert.Equal(ScriptActivateStatus.Refused, refused.Status);
                Assert.Null(refused.ExecutionId);
                RunActivationAnswer producer = Assert.Single(invalid.Journal.ActivationAnswers);
                Assert.Equal(RunActivationStatus.Refused, producer.Status);
                Assert.Equal(RefusalExplanation.Invalid, producer.Refusal);
                Assert.Null(producer.Binding);
                Assert.Null(producer.Policy);
                Assert.True(Assert.Single(invalid.Journal.Activations).DurationOverridden);
                Assert.Equal(System.TimeSpan.Zero, invalid.Journal.Activations[0].Duration);
                Assert.Empty(invalid.Authority.Acquires);
                Assert.Empty(invalid.Record.Activations);
                Assert.Empty(invalid.Capture.Starts);
                Assert.Equal(0, invalid.Policy.Calls);
                Assert.Empty(invalid.Journal.Ends);
                Assert.Empty(invalid.Journal.Releases);
                invalid.JoinRetired();

                PreAcquirePeer probe = test.Create("B", a);
                Assert.Equal(ScriptActivateStatus.PredecessorUnsettled, probe.StartAndActivate(null).Status);
                RunnerPredecessor retained = Assert.Single(probe.Journal.Activations).Predecessor;
                AssertA(retained, a);
                var settlement = Assert.Single(probe.Handoff.Settlements);
                Assert.True(PreAcquireCase.Same(a.Record.Binding, settlement.Execution));
                Assert.Equal(retained.ReportedTerminalIdentity, settlement.ExpectedTerminalIdentity);
                Assert.True(settlement.ActivationAcknowledged);
                Assert.Equal(retained.Host.Pid, settlement.OriginalHost.Pid);
                Assert.Equal(retained.Host.StartTime, settlement.OriginalHost.StartTime);
                Assert.Equal(probe.Journal.Activations[0].Cut.EntryTimestamp, settlement.Cut.EntryTimestamp);
                Assert.Equal(probe.Journal.Activations[0].Cut.Bound, settlement.Cut.Bound);
                Assert.Empty(probe.Authority.Acquires);
                probe.JoinRetired();

                a.Handoff.Available = true;
                a.ProgressAndJoin();
                Assert.True(a.Authority.Released);
                Assert.True(a.Handoff.Bound);
                Assert.True(a.Handoff.BoundOrder > 0 && a.Handoff.BoundOrder < a.Authority.ReleaseOrder);

                PreAcquirePeer healthy = test.Create("B", a);
                Assert.Equal(ScriptActivateStatus.Activated, healthy.StartAndActivate(null).Status);
                AssertA(Assert.Single(healthy.Journal.Activations).Predecessor, a);
                Assert.Single(healthy.Authority.Acquires);
                Assert.Equal(ScriptEndStatus.Released, healthy.Fixture.EndExecution(new ScriptEndRequest(PreAcquireCase.Budget), CancellationToken.None).Status);
                healthy.JoinRetired();
                Assert.True(healthy.Handoff.BoundOrder > 0 && healthy.Handoff.BoundOrder < healthy.Authority.ReleaseOrder);

                PreAcquirePeer next = test.Create("C", healthy);
                Assert.Equal(ScriptActivateStatus.Activated, next.StartAndActivate(null).Status);
                RunnerPredecessor opened = Assert.Single(next.Journal.Activations).Predecessor;
                Assert.Equal(PredecessorStanding.None, opened.Standing);
                Assert.Null(opened.InvocationId);
                Assert.Null(opened.Execution);
                Assert.False(opened.ActivationAcknowledged);
                Assert.Equal(0, next.Handoff.Reads);
                Assert.Equal(ScriptEndStatus.Released, next.Fixture.EndExecution(new ScriptEndRequest(PreAcquireCase.Budget), CancellationToken.None).Status);
                next.JoinRetired();
            });
        }

        private static void AssertA(RunnerPredecessor retained, PreAcquirePeer a)
        {
            Assert.Equal(PredecessorStanding.Unreleased, retained.Standing);
            Assert.Equal("A", retained.InvocationId);
            Assert.True(PreAcquireCase.Same(a.Record.Binding, retained.Execution));
            Assert.Equal(a.Record.Terminal.Identity, retained.ReportedTerminalIdentity);
            Assert.True(retained.ActivationAcknowledged);
            Assert.Equal(a.Self.Pid, retained.Host.Pid);
            Assert.Equal(a.Self.StartTime, retained.Host.StartTime);
        }
    }
}
