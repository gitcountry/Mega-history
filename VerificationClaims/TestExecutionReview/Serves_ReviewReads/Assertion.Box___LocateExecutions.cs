// ◆ Box cases for ILocateExecutions through the composed box: each located execution carries the readiness the box's
//   own rules derive from its owners' answers.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionReview.Serves_ReviewReads;
using Xunit;

namespace Mega.Tests.TestExecutionReview.Serves_ReviewReads
{
    public sealed class LocateExecutionsBoxTest
    {
        [Fact]
        public void LocateExecutions_AttachesTheBoxRulesReadiness_ToEachListedExecution()
        {
            var owners = new RecordOwners();
            ExecutionBinding published = OwnerStates.Binding("exec-p");
            ExecutionBinding pending = OwnerStates.Binding("exec-q");
            ExecutionBinding absent = OwnerStates.Binding("exec-r");
            owners.Add(published, OwnerStates.Published(published));
            owners.Add(pending, OwnerStates.PendingWork(pending));
            owners.Add(absent, OwnerStates.NeverActivated(absent));
            ILocateExecutions locate = ServesReviewReadsSetup.Compose(owners, owners, owners, owners, new SteppingClock()).Locate;

            LocateAnswer answer = locate.LocateExecutions(new LocateRequest(OwnerStates.Root, new ExecutionSelector(null, null), 10, 1024 * 1024, null, new MonotonicCut(0, TimeSpan.FromSeconds(30))), CancellationToken.None);

            Assert.Equal(LocateStatus.Page, answer.Status);
            Assert.True(answer.TraversalComplete);
            Assert.Equal(3, answer.Items.Length);
            Assert.Equal(ReadinessKind.Published, answer.Items[0].Readiness.Kind);
            Assert.Equal(ReadinessKind.TerminalPendingWork, answer.Items[1].Readiness.Kind);
            Assert.Equal(new[] { PendingWorkReason.SealOwed, PendingWorkReason.PublishOwed }, answer.Items[1].Readiness.Pending);
            Assert.Equal(ReadinessKind.ActivationAbsent, answer.Items[2].Readiness.Kind);
        }
    }
}
