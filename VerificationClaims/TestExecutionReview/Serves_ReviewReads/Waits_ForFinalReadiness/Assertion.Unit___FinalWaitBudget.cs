//◆ Declares owed original-cut waiting under delayed or undelivered timer callbacks.
//◆ Best-known arts: controlled logical time; deterministic callback delivery.
//◇ Minimal sufficiency: One owned poll pause needs no scheduler or whole-machine quiet test.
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
        //◆ Exercise the real wait Protocol with controlled port answers; no callback or cancellation creates Ready.
        [Fact]
        public void Wait_KeepsOriginalBudgetWithUndeliveredCallbackAndWithdrawal()
        {
            ExecutionBinding binding = new ExecutionBinding(
                new StorageRoot("C:/MW/t/rd14/wait-root"), "exec-stuck", "act-1");
            Readiness pending = new Readiness(ReadinessKind.Running, ImmutableArray<PendingWorkReason>.Empty,
                ImmutableArray<PendingJob>.Empty, ReadinessUnavailable.None, null, null);

            //◆ A clock whose own armed timers never fire: even if the real native pause relied on one, this
            //◆ Protocol's own elapsed-time check -- not a delivered callback -- is what ends the wait.
            UndeliveredTimerClock clock = new UndeliveredTimerClock();
            CannedReview stuckReview = new CannedReview(pending);
            AdvancingPause pause = new AdvancingPause(clock);
            BoundedFinalWait wait = new BoundedFinalWait(stuckReview, pause, clock);

            FinalWaitRequest request = new FinalWaitRequest(ImmutableArray.Create(binding),
                TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(1));
            FinalWaitAnswer answer = wait.Wait(request, CancellationToken.None);

            //◆ Never resolved and never cancelled, yet the original five-second budget alone ends the wait:
            //◆ five one-second paces, never more, never fewer.
            Assert.Equal(FinalWaitExit.DeadlineUnresolved, answer.Exit);
            Assert.Equal(1, answer.Readiness.Length);
            Assert.Same(pending, answer.Readiness[0]);
            Assert.Equal(5, pause.PauseCalls);
            Assert.Equal(6, stuckReview.OpenReviewCalls);

            //◆ Withdrawal: the same still-pending selection, cancelled before the wait even starts. The pause
            //◆ substitute is never even asked, since the Protocol's own first elapsed check already sees it.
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

            //◆ Explicit empty selection is Ready at once, with no port reached at all.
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

        [Fact]
        public void Wait_RefusesPartialReportEvenWithPublishedReadiness()
        {
            var binding = new ExecutionBinding(new StorageRoot("C:/MW/t/wait776"), "exec-1", "act-1");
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
            var binding = new ExecutionBinding(new StorageRoot("C:/MW/t/wait810"), "exec-1", "act-1");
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

        //◆ A read admitted under a live budget that only answers after that one budget ended is this wait's own
        //◆ deadline, never a structurally invalid execution. The same unestablished reading inside a still-live
        //◆ budget stays invalid, and an already-settled invalid selection still wins the mixed precedence.
        [Fact]
        public void Wait_TreatsLateUnestablishedReadAsDeadlineNotStructuralInvalid()
        {
            StorageRoot root = new StorageRoot("C:/MW/t/rd16/wait-root");
            ExecutionBinding late = new ExecutionBinding(root, "exec-late", "act-1");

            //◆ One read admitted at elapsed zero under a two-second budget, which itself spends five seconds of
            //◆ the shared controlled clock before answering: this wait's budget ended while that read was in
            //◆ flight, so what came back is unestablished for a timing reason, not a defective execution.
            UndeliveredTimerClock clock = new UndeliveredTimerClock();
            LateUnestablishedReview lateReview = new LateUnestablishedReview(clock);
            lateReview.Costs("exec-late", TimeSpan.FromSeconds(5));
            AdvancingPause pause = new AdvancingPause(clock);
            BoundedFinalWait wait = new BoundedFinalWait(lateReview, pause, clock);

            FinalWaitAnswer answer = wait.Wait(new FinalWaitRequest(ImmutableArray.Create(late),
                TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(1)), CancellationToken.None);

            //◆ Deadline-unresolved, not invalid/report-failure: exactly one read was asked, the readiness it
            //◆ could not establish is disclosed as unestablished rather than invented, and no pace is ever
            //◆ asked because the budget was already gone when that answer arrived.
            Assert.Equal(FinalWaitExit.DeadlineUnresolved, answer.Exit);
            Assert.Equal(1, answer.Readiness.Length);
            Assert.Null(answer.Readiness[0]);
            Assert.Equal(1, lateReview.OpenReviewCalls);
            Assert.Equal(0, pause.PauseCalls);

            //◆ The identical unestablished reading, answered at once inside a budget still live, is still this
            //◆ selection's own invalid/discovery outcome: nothing about actual structural invalidity is narrowed.
            UndeliveredTimerClock liveClock = new UndeliveredTimerClock();
            LateUnestablishedReview promptReview = new LateUnestablishedReview(liveClock);
            AdvancingPause livePause = new AdvancingPause(liveClock);
            BoundedFinalWait liveWait = new BoundedFinalWait(promptReview, livePause, liveClock);
            FinalWaitAnswer invalid = liveWait.Wait(new FinalWaitRequest(ImmutableArray.Create(late),
                TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(1)), CancellationToken.None);
            Assert.Equal(FinalWaitExit.InvalidOrReportFailure, invalid.Exit);
            Assert.Equal(1, promptReview.OpenReviewCalls);
            Assert.Equal(0, livePause.PauseCalls);

            //◆ Mixed selection, one round: the first execution settles invalid while the budget is still live,
            //◆ the second then goes late-unknown. The already-established invalid still decides the answer by
            //◆ the stated 2 > 1 > 3 > 0 precedence, so a late unknown beside it cannot mask it.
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
    }
}
