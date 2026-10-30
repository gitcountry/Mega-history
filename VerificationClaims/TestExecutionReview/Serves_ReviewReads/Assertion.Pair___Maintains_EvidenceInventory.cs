// ◆ Pair cases on the Serves_ReviewReads -> Maintains_EvidenceInventory edge: the final wait over the real inventory
//   box's read returns at its budget reporting the owed work, and never qualifies, writes or upgrades anything.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Serves_ReviewReads;
using Xunit;

namespace Mega.Tests.TestExecutionReview.Serves_ReviewReads
{
    // [Constraint] real participants: the composed review reads box and the inventory box on an owned root. The
    //   publication read is a consumer-local Absent because the real publication reads are owed in another lane; the
    //   history, catalog, write tail and qualification are consumer-local too (PairNeighbours).
    public sealed class Maintains_EvidenceInventoryPairTest
    {
        private static FinalWaitAnswer Wait(InventoryPairSetup pair, TimeSpan budget)
        {
            return pair.Reads().FinalWait.WaitForFinalization(new FinalWaitRequest(ImmutableArray.Create(pair.Binding), budget, TimeSpan.FromSeconds(1)), CancellationToken.None);
        }

        [Fact]
        public void WaitForFinalization_ReturnsAtTheBudgetReportingSealAndPublishOwed_OverABoundHandoffWithNoJobs()
        {
            using (var pair = new InventoryPairSetup())
            {
                pair.BindWithoutJobs();
                int qualified = pair.Qualification.Calls;
                int begun = pair.Tail.Begun;
                long log = pair.LogLength;
                TimeSpan start = pair.Clock.Elapsed;

                FinalWaitAnswer answer = Wait(pair, TimeSpan.FromSeconds(3));

                Assert.Equal(FinalWaitExit.DeadlineUnresolved, answer.Exit);
                Assert.Equal(ReadinessKind.TerminalPendingWork, answer.Readiness[0].Kind);
                Assert.Equal(new[] { PendingWorkReason.SealOwed, PendingWorkReason.PublishOwed }, answer.Readiness[0].Pending);
                Assert.Empty(answer.Readiness[0].PendingJobs);
                Assert.Equal(TimeSpan.FromSeconds(3), pair.Clock.Elapsed - start);
                Assert.Equal(0, qualified);
                Assert.Equal(qualified, pair.Qualification.Calls);
                Assert.Equal(begun, pair.Tail.Begun);
                Assert.True(log > 0, "the handoff was committed to the inventory log");
                Assert.Equal(log, pair.LogLength);
            }
        }

        // [Constraint] the inventory read is the one the encoder's acceptance wrote: the pending job and its own
        //   reason are reported as read, unchanged, after the budget; qualification ran for the frame during setup
        //   only.
        [Fact]
        public void WaitForFinalization_ReturnsAtTheBudgetReportingThePendingVideoJob_OverAcceptedVideoWork()
        {
            using (var pair = new InventoryPairSetup())
            {
                JobRef job = pair.BindWithPendingVideo();
                PendingReason pendingBefore = pair.ReadJob(job).Pending;
                int qualified = pair.Qualification.Calls;
                int begun = pair.Tail.Begun;
                long log = pair.LogLength;
                TimeSpan start = pair.Clock.Elapsed;

                FinalWaitAnswer answer = Wait(pair, TimeSpan.FromSeconds(3));

                Assert.Equal(FinalWaitExit.DeadlineUnresolved, answer.Exit);
                Readiness readiness = answer.Readiness[0];
                Assert.Equal(ReadinessKind.TerminalPendingWork, readiness.Kind);
                Assert.Equal(new[] { PendingWorkReason.JobsPending, PendingWorkReason.SealOwed, PendingWorkReason.PublishOwed }, readiness.Pending);
                Assert.Single(readiness.PendingJobs);
                Assert.Equal(job.JobId, readiness.PendingJobs[0].Job.JobId);
                Assert.Equal(pendingBefore, readiness.PendingJobs[0].Reason);
                Assert.Equal(TimeSpan.FromSeconds(3), pair.Clock.Elapsed - start);
                Assert.True(qualified > 0, "the frame was qualified during setup");
                Assert.Equal(qualified, pair.Qualification.Calls);
                Assert.Equal(begun, pair.Tail.Begun);
                Assert.Equal(log, pair.LogLength);
            }
        }

        // [Constraint] two job rows put the second job on a later inventory page, reached only through the
        //   inventory's own cursor: both pending jobs are reported in record order with their own reasons.
        [Fact]
        public void WaitForFinalization_ReportsEveryPendingVideoJob_AcrossTheInventoryJobPages()
        {
            using (var pair = new InventoryPairSetup())
            {
                ImmutableArray<JobRef> jobs = pair.BindWithTwoPendingVideos();
                PendingReason firstBefore = pair.ReadJob(jobs[0]).Pending;
                PendingReason secondBefore = pair.ReadJob(jobs[1]).Pending;
                int qualified = pair.Qualification.Calls;
                int begun = pair.Tail.Begun;
                long log = pair.LogLength;

                FinalWaitAnswer answer = Wait(pair, TimeSpan.FromSeconds(3));

                Assert.Equal(FinalWaitExit.DeadlineUnresolved, answer.Exit);
                Readiness readiness = answer.Readiness[0];
                Assert.Equal(ReadinessKind.TerminalPendingWork, readiness.Kind);
                Assert.Equal(new[] { PendingWorkReason.JobsPending, PendingWorkReason.SealOwed, PendingWorkReason.PublishOwed }, readiness.Pending);
                Assert.Equal(2, readiness.PendingJobs.Length);
                Assert.Equal("job-1", readiness.PendingJobs[0].Job.JobId);
                Assert.Equal(jobs[0].JobId, readiness.PendingJobs[0].Job.JobId);
                Assert.Equal(firstBefore, readiness.PendingJobs[0].Reason);
                Assert.Equal("job-2", readiness.PendingJobs[1].Job.JobId);
                Assert.Equal(jobs[1].JobId, readiness.PendingJobs[1].Job.JobId);
                Assert.Equal(secondBefore, readiness.PendingJobs[1].Reason);
                Assert.Equal(qualified, pair.Qualification.Calls);
                Assert.Equal(begun, pair.Tail.Begun);
                Assert.Equal(log, pair.LogLength);
            }
        }
    }
}
