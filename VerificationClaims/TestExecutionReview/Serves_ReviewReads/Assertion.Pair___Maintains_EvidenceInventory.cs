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
            InventoryPairSetup.WithPair(pair =>
            {
                pair.BindWithoutJobs();
                EvidenceReadPage before = pair.ReadSummary();
                int qualified = pair.Qualification.Calls;
                int begun = pair.Tail.Begun;
                ImmutableArray<string> storage = pair.StorageSnapshot();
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
                Assert.Equal(EvidenceStage.HandoffBound, before.Summary.Stage);
                Assert.True(before.Pin.CommittedEndOffset > 0, "the handoff has an authenticated committed prefix");
                Assert.NotEmpty(storage);
                EvidenceReadPage after = pair.ReadSummary(new InventoryReadExpectation(before.Pin, 0));
                Assert.Equal(before.Pin.Revision, after.Pin.Revision);
                Assert.Equal(before.Pin.CommittedEndOffset, after.Pin.CommittedEndOffset);
                Assert.Equal(before.Pin.TailDigest, after.Pin.TailDigest);
                Assert.Equal<string>(storage, pair.StorageSnapshot());
            });
        }

        // [Constraint] the inventory read is the one the encoder's acceptance wrote: the pending job and its own
        //   reason are reported as read, unchanged, after the budget; qualification ran for the frame during setup
        //   only.
        [Fact]
        public void WaitForFinalization_ReturnsAtTheBudgetReportingThePendingVideoJob_OverAcceptedVideoWork()
        {
            InventoryPairSetup.WithPair(pair =>
            {
                JobRef job = pair.BindWithPendingVideo();
                PendingReason pendingBefore = pair.ReadJob(job).Pending;
                EvidenceReadPage before = pair.ReadSummary();
                int qualified = pair.Qualification.Calls;
                int begun = pair.Tail.Begun;
                ImmutableArray<string> storage = pair.StorageSnapshot();
                TimeSpan start = pair.Clock.Elapsed;

                FinalWaitAnswer answer = Wait(pair, TimeSpan.FromSeconds(3));

                Assert.Equal(FinalWaitExit.DeadlineUnresolved, answer.Exit);
                Readiness readiness = answer.Readiness[0];
                Assert.Equal(ReadinessKind.TerminalPendingWork, readiness.Kind);
                Assert.Equal(new[] { PendingWorkReason.JobsPending, PendingWorkReason.SealOwed, PendingWorkReason.PublishOwed }, readiness.Pending);
                Assert.Single(readiness.PendingJobs);
                Assert.True(InventoryPairSetup.SameJob(job, readiness.PendingJobs[0].Job));
                Assert.Equal(pendingBefore, readiness.PendingJobs[0].Reason);
                Assert.Equal(TimeSpan.FromSeconds(3), pair.Clock.Elapsed - start);
                Assert.True(qualified > 0, "the frame was qualified during setup");
                Assert.Equal(qualified, pair.Qualification.Calls);
                Assert.Equal(begun, pair.Tail.Begun);
                Assert.Equal(EvidenceStage.HandoffBound, before.Summary.Stage);
                Assert.True(before.Pin.CommittedEndOffset > 0, "the handoff has an authenticated committed prefix");
                Assert.NotEmpty(storage);
                EvidenceReadPage after = pair.ReadSummary(new InventoryReadExpectation(before.Pin, 0));
                Assert.Equal(before.Pin.Revision, after.Pin.Revision);
                Assert.Equal(before.Pin.CommittedEndOffset, after.Pin.CommittedEndOffset);
                Assert.Equal(before.Pin.TailDigest, after.Pin.TailDigest);
                Assert.Equal<string>(storage, pair.StorageSnapshot());
            });
        }
    }
}
