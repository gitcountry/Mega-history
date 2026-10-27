// ◆ Box cases for IReviewRead through the composed box: a live summary with the box rules' readiness, and the
//   published foundation's final slice.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecutionReview.Serves_ReviewReads;
using Xunit;

namespace Mega.Tests.TestExecutionReview.Serves_ReviewReads
{
    public sealed class ReviewReadBoxTest
    {
        private static readonly MonotonicCut Cut = new MonotonicCut(0, TimeSpan.FromSeconds(30));

        [Fact]
        public void OpenReview_ServesALiveSummaryNotFinal_WithTheBoxRulesReadiness_BeforePublication()
        {
            var owners = new RecordOwners();
            ExecutionBinding running = OwnerStates.Binding("exec-live");
            owners.Add(running, OwnerStates.Running(running));
            IReviewRead review = ServesReviewReadsSetup.Compose(owners, owners, owners, owners, new SteppingClock()).Review;

            ReviewAnswer answer = review.OpenReview(new OpenReviewRequest(running, Cut), CancellationToken.None);

            Assert.Equal(ReviewStatus.Found, answer.Status);
            Assert.False(answer.Final);
            Assert.Equal(ReadinessKind.Running, answer.Readiness.Kind);
            Assert.Equal(1, answer.Live.Counts.Timeline);
            Assert.Equal(0, answer.Live.Counts.Index);
            Assert.Null(answer.Overview);
        }

        [Fact]
        public void ReadReview_ServesThePublishedFoundationFinal_WhenItsSourceIsGone()
        {
            var owners = new RecordOwners();
            ExecutionBinding published = OwnerStates.Binding("exec-pub");
            owners.Add(published, OwnerStates.Published(published));
            IReviewRead review = ServesReviewReadsSetup.Compose(owners, owners, owners, owners, new SteppingClock()).Review;
            var filter = new ReviewFilter(0, long.MaxValue, default(System.Collections.Immutable.ImmutableArray<Mega.TestExecutionEvidence.Maintains_EvidenceInventory.ItemRole>), false, null, null,
                default(System.Collections.Immutable.ImmutableArray<string>), default(System.Collections.Immutable.ImmutableArray<Mega.TestExecutionEvidence.Maintains_EvidenceInventory.SealedPayload>),
                default(System.Collections.Immutable.ImmutableArray<string>), default(System.Collections.Immutable.ImmutableArray<string>), default(System.Collections.Immutable.ImmutableArray<string>));

            ReviewSlice slice = review.ReadReview(new ReadReviewRequest(published, filter, 10, null, Cut), CancellationToken.None);

            Assert.Equal(ReviewStatus.Found, slice.Status);
            Assert.True(slice.Final);
            Assert.Single(slice.Timeline);
            Assert.Null(slice.Continuation);
        }
    }
}
