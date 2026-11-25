//◆ Scope: Checks wait rounds, classification, precedence and reported observations with controlled collaborators.
using System;
using System.Collections.Immutable;
using System.Threading;
using Xunit;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecutionReview.Serves_ReviewReads;
using Mega.TestExecutionReview.Serves_ReviewReads.Waits_ForFinalReadiness;
using Mega.Tests.TestFacilities.Controls_TestTime;

namespace Mega.Tests.TestExecutionReview.Serves_ReviewReads.Waits_ForFinalReadiness
{
    public sealed class FinalWaitBudgetTest
    {
        //◆ Scope:
        //◆   Covers:     Exercise round accounting under a controlled pause and withdrawal.
        //◆   Excludes:   A native callback or timer-delivery test.
        [Fact]
        public void Wait_KeepsOriginalBudgetWithUndeliveredCallbackAndWithdrawal()
        {
            ExecutionBinding binding = new ExecutionBinding(
                new StorageRoot("C:/test-data/rd14/wait-root"), "exec-stuck", "act-1");
            Readiness pending = new Readiness(ReadinessKind.Running, ImmutableArray<PendingWorkReason>.Empty,
                ImmutableArray<PendingJob>.Empty, ReadinessUnavailable.None, null, null);

            //◆ BoundInference:
            //◆   From:       The controlled pause advances the silent clock without arming a timer.
            //◆   Warrants:   The protocol's elapsed check ends the rounds without relying on the substitute to
            //◆               withdraw.
            UndeliveredTimerClock clock = new UndeliveredTimerClock();
            CannedReview stuckReview = new CannedReview(pending);
            AdvancingPause pause = new AdvancingPause(clock);
            BoundedFinalWait wait = new BoundedFinalWait(stuckReview, pause, clock);

            FinalWaitRequest request = new FinalWaitRequest(ImmutableArray.Create(binding),
                TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(1));
            FinalWaitAnswer answer = wait.Wait(request, CancellationToken.None);

            Assert.Equal(FinalWaitExit.DeadlineUnresolved, answer.Exit);
            Assert.Equal(1, answer.Readiness.Length);
            Assert.Same(pending, answer.Readiness[0]);
            Assert.Equal(5, pause.PauseCalls);
            Assert.Equal(6, stuckReview.OpenReviewCalls);

            UndeliveredTimerClock withdrawnClock = new UndeliveredTimerClock();
            CannedReview stillStuck = new CannedReview(pending);
            AdvancingPause unusedPause = new AdvancingPause(withdrawnClock);
            BoundedFinalWait withdrawnWait = new BoundedFinalWait(stillStuck, unusedPause, withdrawnClock);
            using (CancellationTokenSource withdrawn = new CancellationTokenSource())
            {
                withdrawn.Cancel();
                FinalWaitAnswer withdrawnAnswer = withdrawnWait.Wait(request, withdrawn.Token);
                Assert.Equal(FinalWaitExit.DeadlineUnresolved, withdrawnAnswer.Exit);
                Assert.Equal(0, unusedPause.PauseCalls);
            }

            CannedReview untouchedReview = new CannedReview(pending);
            AdvancingPause untouchedPause = new AdvancingPause(new UndeliveredTimerClock());
            BoundedFinalWait emptyWait = new BoundedFinalWait(untouchedReview, untouchedPause, new UndeliveredTimerClock());
            FinalWaitAnswer emptyAnswer = emptyWait.Wait(
                new FinalWaitRequest(ImmutableArray<ExecutionBinding>.Empty, TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(1)),
                CancellationToken.None);
            Assert.Equal(FinalWaitExit.Ready, emptyAnswer.Exit);
            Assert.Equal(0, emptyAnswer.Readiness.Length);
            Assert.Equal(0, untouchedReview.OpenReviewCalls);
            Assert.Equal(0, untouchedPause.PauseCalls);
        }

        //◆ BoundInference:
        //◆   From:       An incomplete review followed by a scripted repair or the original deadline.
        //◆   Warrants:   Only that read stays pending; every retry keeps the original cut.
        [Fact]
        public void Wait_RechecksIncompleteReviews_WithoutRestartingItsBudget()
        {
            var binding = new ExecutionBinding(new StorageRoot("C:/test-data/wait-incomplete"), "exec-1", "act-1");
            var request = new FinalWaitRequest(ImmutableArray.Create(binding), TimeSpan.FromSeconds(5),
                TimeSpan.FromSeconds(1));
            var published = new Readiness(ReadinessKind.Published, ImmutableArray<PendingWorkReason>.Empty,
                ImmutableArray<PendingJob>.Empty, ReadinessUnavailable.None, null, null);
            var unavailable = new Readiness(ReadinessKind.Unavailable, ImmutableArray<PendingWorkReason>.Empty,
                ImmutableArray<PendingJob>.Empty, ReadinessUnavailable.Incomplete, null, null);
            foreach (bool publishedSnapshot in new[] { false, true })
            {
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Also script Published readiness next to an incomplete review.
                //◇   Because:    This adversarial snapshot pins the fault's precedence; real incomplete source
                //◇               readiness is Unavailable (Incomplete), not Published.
                var incomplete = new ReviewAnswer(ReviewStatus.Partial, ReviewFault.Incomplete,
                    "the last frame is incomplete", publishedSnapshot ? published : unavailable,
                    publishedSnapshot ? new ReviewOverview(null, null, null, null, null, null, null) : null,
                    null, false);
                foreach (bool repairs in new[] { false, true })
                {
                    var clock = new UndeliveredTimerClock();
                    var review = new CannedReview(incomplete);
                    long? entry = null;
                    review.OnOpen = (read, cancellation) =>
                    {
                        if (!entry.HasValue) entry = read.Cut.EntryTimestamp;
                        Assert.Equal(entry.Value, read.Cut.EntryTimestamp);
                        Assert.Equal(request.Budget, read.Cut.Bound);
                        return repairs && review.OpenReviewCalls > 1
                            ? new ReviewAnswer(ReviewStatus.Found, ReviewFault.None, null, published, null, null, false)
                            : incomplete;
                    };
                    var pause = new AdvancingPause(clock);
                    var wait = new BoundedFinalWait(review, pause, clock);
                    FinalWaitAnswer answer = wait.Wait(request, CancellationToken.None);
                    Assert.Equal(repairs ? FinalWaitExit.Ready : FinalWaitExit.DeadlineUnresolved, answer.Exit);
                    Assert.Equal(repairs ? 2 : 6, review.OpenReviewCalls);
                    Assert.Equal(repairs ? 1 : 5, pause.PauseCalls);
                    Assert.Same(repairs ? published : incomplete.Readiness, Assert.Single(answer.Readiness));
                }
            }

            var latestClock = new UndeliveredTimerClock();
            var running = new Readiness(ReadinessKind.Running, ImmutableArray<PendingWorkReason>.Empty,
                ImmutableArray<PendingJob>.Empty, ReadinessUnavailable.None, null, null);
            var latestReview = new CannedReview(new ReviewAnswer(ReviewStatus.Partial, ReviewFault.Incomplete,
                null, unavailable, null, null, false));
            latestReview.OnOpen = (read, cancellation) => latestReview.OpenReviewCalls == 1
                ? new ReviewAnswer(ReviewStatus.Found, ReviewFault.None, null, running, null, null, false)
                : new ReviewAnswer(ReviewStatus.Partial, ReviewFault.Incomplete, null, unavailable, null, null, false);
            FinalWaitAnswer latest = new BoundedFinalWait(latestReview, new AdvancingPause(latestClock), latestClock)
                .Wait(request, CancellationToken.None);
            Assert.Equal(FinalWaitExit.DeadlineUnresolved, latest.Exit);
            Assert.Same(unavailable, Assert.Single(latest.Readiness));

            var damagedClock = new UndeliveredTimerClock();
            var damagedPause = new AdvancingPause(damagedClock);
            var damaged = new CannedReview(new ReviewAnswer(ReviewStatus.Unavailable, ReviewFault.Corrupt,
                null, null, null, null, false));
            Assert.Equal(FinalWaitExit.InvalidOrReportFailure,
                new BoundedFinalWait(damaged, damagedPause, damagedClock).Wait(request, CancellationToken.None).Exit);
            Assert.Equal(0, damagedPause.PauseCalls);
        }

        [Fact]
        public void Wait_RefusesPartialReportEvenWithPublishedReadiness()
        {
            var binding = new ExecutionBinding(new StorageRoot("C:/test-data/wait776"), "exec-1", "act-1");
            var request = new FinalWaitRequest(ImmutableArray.Create(binding),
                TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(1));
            var published = new Readiness(ReadinessKind.Published, ImmutableArray<PendingWorkReason>.Empty,
                ImmutableArray<PendingJob>.Empty, ReadinessUnavailable.None, null, null);
            var clock = new UndeliveredTimerClock();
            var pause = new AdvancingPause(clock);

            var partial = new BoundedFinalWait(new CannedReview(published, partial: true), pause, clock);
            Assert.Equal(FinalWaitExit.InvalidOrReportFailure, partial.Wait(request, CancellationToken.None).Exit);

            var complete = new BoundedFinalWait(new CannedReview(published), pause, clock);
            Assert.Equal(FinalWaitExit.Ready, complete.Wait(request, CancellationToken.None).Exit);
            Assert.Equal(0, pause.PauseCalls);
        }

        [Fact]
        public void Wait_RequiresFinalLocalVerificationAndOnlyProducerDutiesOwed()
        {
            var binding = new ExecutionBinding(new StorageRoot("C:/test-data/wait810"), "exec-1", "act-1");
            var request = new FinalWaitRequest(ImmutableArray.Create(binding),
                TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1));
            var producerOwed = ImmutableArray.Create(PendingWorkReason.HandoffOwed, PendingWorkReason.CleanupOwed);
            var verified = new PublicationFact("local", null, null, PublicationScope.Local, null,
                PublicationStanding.Verified, null, null);
            var wrongScope = new PublicationFact("copy", null, null, PublicationScope.Configured, null,
                PublicationStanding.Verified, null, null);
            var unverified = new PublicationFact("local", null, null, PublicationScope.Local, null,
                PublicationStanding.Pending, null, null);

            Assert.Equal(FinalWaitExit.Ready, WaitFor(request, producerOwed, verified, final: true));
            Assert.Equal(FinalWaitExit.DeadlineUnresolved, WaitFor(request, producerOwed, verified, final: false));
            Assert.Equal(FinalWaitExit.DeadlineUnresolved, WaitFor(request, producerOwed, wrongScope, final: true));
            Assert.Equal(FinalWaitExit.DeadlineUnresolved, WaitFor(request, producerOwed, unverified, final: true));
            Assert.Equal(FinalWaitExit.DeadlineUnresolved, WaitFor(request, producerOwed, null, final: true));
            Assert.Equal(FinalWaitExit.DeadlineUnresolved,
                WaitFor(request, producerOwed.Add(PendingWorkReason.JobsPending), verified, final: true));
            Assert.Equal(FinalWaitExit.DeadlineUnresolved,
                WaitFor(request, default(ImmutableArray<PendingWorkReason>), verified, final: true));
        }

        private static FinalWaitExit WaitFor(FinalWaitRequest request, ImmutableArray<PendingWorkReason> pending,
            PublicationFact publication, bool final)
        {
            var readiness = new Readiness(ReadinessKind.TerminalPendingWork, pending,
                ImmutableArray<PendingJob>.Empty, ReadinessUnavailable.None, null, null);
            var overview = publication == null ? null : new ReviewOverview(null, null, null, null, null, publication, null);
            var review = new ReviewAnswer(ReviewStatus.Found, ReviewFault.None, null, readiness, overview, null, final);
            var clock = new UndeliveredTimerClock();
            return new BoundedFinalWait(new CannedReview(review), new AdvancingPause(clock), clock)
                .Wait(request, CancellationToken.None).Exit;
        }

        [Fact]
        public void Wait_TreatsLateUnestablishedReadAsDeadlineNotStructuralInvalid()
        {
            StorageRoot root = new StorageRoot("C:/test-data/rd16/wait-root");
            ExecutionBinding late = new ExecutionBinding(root, "exec-late", "act-1");

            //◆ Invariant:    The admitted read crosses the original deadline before returning an unestablished answer.
            UndeliveredTimerClock clock = new UndeliveredTimerClock();
            LateUnestablishedReview lateReview = new LateUnestablishedReview(clock);
            lateReview.Costs("exec-late", TimeSpan.FromSeconds(5));
            AdvancingPause pause = new AdvancingPause(clock);
            BoundedFinalWait wait = new BoundedFinalWait(lateReview, pause, clock);

            FinalWaitAnswer answer = wait.Wait(new FinalWaitRequest(ImmutableArray.Create(late),
                TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(1)), CancellationToken.None);

            Assert.Equal(FinalWaitExit.DeadlineUnresolved, answer.Exit);
            Assert.Equal(1, answer.Readiness.Length);
            Assert.Null(answer.Readiness[0]);
            Assert.Equal(1, lateReview.OpenReviewCalls);
            Assert.Equal(0, pause.PauseCalls);

            //◆ Invariant:    The same unestablished answer under a live cut remains invalid.
            UndeliveredTimerClock liveClock = new UndeliveredTimerClock();
            LateUnestablishedReview promptReview = new LateUnestablishedReview(liveClock);
            AdvancingPause livePause = new AdvancingPause(liveClock);
            BoundedFinalWait liveWait = new BoundedFinalWait(promptReview, livePause, liveClock);
            FinalWaitAnswer invalid = liveWait.Wait(new FinalWaitRequest(ImmutableArray.Create(late),
                TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(1)), CancellationToken.None);
            Assert.Equal(FinalWaitExit.InvalidOrReportFailure, invalid.Exit);
            Assert.Equal(1, promptReview.OpenReviewCalls);
            Assert.Equal(0, livePause.PauseCalls);

            //◆ Invariant:    An invalid selection settled under a live cut keeps precedence over a late unestablished
            //◆               selection.
            ExecutionBinding broken = new ExecutionBinding(root, "exec-broken", "act-1");
            UndeliveredTimerClock mixedClock = new UndeliveredTimerClock();
            LateUnestablishedReview mixedReview = new LateUnestablishedReview(mixedClock);
            mixedReview.Costs("exec-late", TimeSpan.FromSeconds(5));
            AdvancingPause mixedPause = new AdvancingPause(mixedClock);
            BoundedFinalWait mixedWait = new BoundedFinalWait(mixedReview, mixedPause, mixedClock);
            FinalWaitAnswer mixed = mixedWait.Wait(new FinalWaitRequest(ImmutableArray.Create(broken, late),
                TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(1)), CancellationToken.None);
            Assert.Equal(FinalWaitExit.InvalidOrReportFailure, mixed.Exit);
            Assert.Equal(2, mixed.Readiness.Length);
            Assert.Equal(2, mixedReview.OpenReviewCalls);
        }

        [Fact]
        public void Wait_KeepsItsLastCompletedReading_WhenTheNextReadExpires()
        { ReportAfterReadEnds(ReviewStatus.Expired, true, true); }

        [Fact]
        public void Wait_KeepsItsLastCompletedReading_WhenTheNextReadIsWithdrawn()
        { ReportAfterReadEnds(ReviewStatus.Cancelled, true, true); }

        [Fact]
        public void Wait_ReportsUnavailability_WhenItsOnlyReadExpires()
        { ReportAfterReadEnds(ReviewStatus.Expired, false, false); }

        [Fact]
        public void Wait_ReplacesItsPriorReading_WhenACompletedUnusableReadFinishesAfterTheCut()
        { ReportAfterReadEnds(ReviewStatus.Unavailable, true, false); }

        //◆ Scope:
        //◆   Covers:     Report observation retention after expiry or withdrawal, with a completed-error control.
        //◆   Excludes:   Native I/O, publication or the state of an execution beyond its observed reading.
        private static void ReportAfterReadEnds(ReviewStatus ending, bool prior, bool keepPrior)
        {
            var clock = new UndeliveredTimerClock();
            var pending = new Readiness(ReadinessKind.TerminalPendingWork,
                ImmutableArray.Create(PendingWorkReason.FinalizeOwed), ImmutableArray<PendingJob>.Empty,
                ReadinessUnavailable.None, null, null);
            var unavailable = new Readiness(ReadinessKind.Unavailable, ImmutableArray<PendingWorkReason>.Empty,
                ImmutableArray<PendingJob>.Empty, ReadinessUnavailable.ReadFailed, null, null);
            var review = new CannedReview(pending);
            var pause = new AdvancingPause(clock);
            var binding = new ExecutionBinding(new StorageRoot("C:/test-data/final-wait-report"), "execution", "activation");
            using (var withdrawn = new CancellationTokenSource())
            {
                review.OnOpen = (request, cancellation) =>
                {
                    if (prior && review.OpenReviewCalls == 1)
                        return new ReviewAnswer(ReviewStatus.Found, ReviewFault.None, null, pending, null, null, false);
                    if (ending == ReviewStatus.Cancelled) withdrawn.Cancel();
                    else clock.Advance(TimeSpan.FromSeconds(2));
                    return new ReviewAnswer(ending, ReviewFault.Unknown, null, unavailable, null, null, false);
                };
                FinalWaitAnswer answer = new BoundedFinalWait(review, pause, clock).Wait(
                    new FinalWaitRequest(ImmutableArray.Create(binding), TimeSpan.FromSeconds(2),
                        TimeSpan.FromSeconds(1)), withdrawn.Token);

                Assert.Equal(FinalWaitExit.DeadlineUnresolved, answer.Exit);
                Readiness observed = Assert.Single(answer.Readiness);
                Assert.Equal(keepPrior ? ReadinessKind.TerminalPendingWork : ReadinessKind.Unavailable,
                    observed.Kind);
                if (keepPrior) Assert.Equal(PendingWorkReason.FinalizeOwed, Assert.Single(observed.Pending));
                else
                {
                    Assert.Empty(observed.Pending);
                    Assert.Equal(ReadinessUnavailable.ReadFailed, observed.Unavailable);
                }
                Assert.Equal(prior ? 2 : 1, review.OpenReviewCalls);
                Assert.Equal(prior ? 1 : 0, pause.PauseCalls);
            }
        }
    }
}
