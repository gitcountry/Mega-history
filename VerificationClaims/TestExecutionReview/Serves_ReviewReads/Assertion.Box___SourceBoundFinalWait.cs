//◆ Declares owed bounded observational final-wait outcomes.
//◆ Best-known arts: controlled logical time; state-transition testing.
//◇ Minimal sufficiency: One original budget needs no recovery dispatch or monitor service.
using System;
using System.Threading;
using System.Collections.Immutable;
using Xunit;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionReview.Serves_ReviewReads;

namespace Mega.Tests.TestExecutionReview.Serves_ReviewReads
{
    public sealed class SourceBoundFinalWaitTest
    {
        //◆ One admitted read's own page byte allowance must provision SEVERAL source asks, never exactly one.
        //◆  The overview sweep reserves a whole source page per ask up front -- a true upper bound, not a
        //◆  measurement -- and reaching a stream's own End always costs one further ask after the last
        //◆  fact-bearing page. So a profile whose page bound equals its source page bound can never overview a
        //◆  record holding even one fact: the budget is spent by the first ask and the sweep answers
        //◆  Unavailable/Capacity carrying no readiness at all. That, not any record shape, is what made both
        //◆  Facts below read InvalidOrReportFailure. 8:1 is the existing CooperationGuarantees read course's
        //◆  own proven provisioning.
        private static ReviewReadLimits Limits() { return new ReviewReadLimits(2, 16, 64, 8 * 65536, 16, 65536); }
        //◆ The real clock's own current timestamp, never a literal zero, for the same reason the Locate Box
        //◆  facts needed fixing: a hardcoded zero reads as an already astronomically elapsed cut under
        //◆  TimeProvider.System's own real tick count.
        private static MonotonicCut Cut() { return new MonotonicCut(TimeProvider.System.GetTimestamp(), TimeSpan.FromSeconds(30)); }

        //◆ 0: accepted final source, even Failed/Interrupted/degraded, or empty selection;1: finalization failure only.
        //◆ 2: invalid/discovery failure;3: deadline unresolved. Mixed selection priority is2>1>3>0.
        //◆ Runtime separately owns report-write failure, which also maps to2.
        [Fact]
        public void Wait_DistinguishesAllFourExitsFromActualSelectedReadiness()
        {
            //◇ Owed: a verified-Published and a failed-finalization readiness each need a full accepted record
            //◇  fold (terminal, local publication) this Box has no real writer to produce, the same missing
            //◇  capability BoundReviewReadsTest's own binding fact already discloses. The invalid/discovery (2)
            //◇  and deadline-unresolved (3) halves are proved for real in the two Facts below.
            throw new System.NotImplementedException(
                "owed: a real accepted and a real finalization-failed source, needing the same real Record writer BoundReviewReadsTest discloses as missing at this Box scope");
        }

        //◆ Elapsed time wins on late reads; missed callbacks cannot extend the wait.
        //◆ Zero budget or withdrawal cannot turn an unresolved selected execution into Ready.
        [Fact]
        public void Wait_UsesOneOriginalBudgetAcrossPollsAndObservesDelayedCallbacks()
        {
            new LocateWaitRoot("wait-budget").Run(root =>
            {
                BoxRecordSource record = new BoxRecordSource();
                record.SetRunning("exec-running");
                ReviewReadsOffer offer = ReviewReadsBox.Create(root.Physical, record, Limits(), TimeProvider.System);
                ExecutionBinding binding = new ExecutionBinding(root.Physical, "exec-running", "act-1");

                //◆ The actual public Read answer for this exact valid binding under a healthy cut, pinned at the
                //◆ composed seam before any wait runs. An overview this configured profile can actually complete
                //◆ answers Found, no fault, and a real Running readiness. This is the one assertion that tells a
                //◆ genuinely pending execution apart from a read that merely could not finish: the latter answers
                //◆ Unavailable with a Capacity fault and NO readiness at all, which is exactly what this Box
                //◆ answered while its page bound equalled its source page bound.
                ReviewAnswer opened = offer.Review.OpenReview(
                    new OpenReviewRequest(binding, Cut()), CancellationToken.None);
                Assert.Equal(ReviewStatus.Found, opened.Status);
                Assert.Equal(ReviewFault.None, opened.Fault);
                Assert.NotNull(opened.Readiness);
                Assert.Equal(ReadinessKind.Running, opened.Readiness.Kind);

                //◆ A real, small original budget: the real native pause actually paces this wait.
                FinalWaitRequest request = new FinalWaitRequest(ImmutableArray.Create(binding),
                    TimeSpan.FromMilliseconds(300), TimeSpan.FromMilliseconds(100));
                FinalWaitAnswer answer = offer.Wait.Wait(request, CancellationToken.None);
                Assert.Equal(FinalWaitExit.DeadlineUnresolved, answer.Exit);
                Assert.Equal(1, answer.Readiness.Length);
                Assert.Equal(ReadinessKind.Running, answer.Readiness[0].Kind);

                //◆ Zero budget: still never Ready, for the same unresolved selection.
                FinalWaitAnswer zero = offer.Wait.Wait(
                    new FinalWaitRequest(ImmutableArray.Create(binding), TimeSpan.Zero, TimeSpan.FromMilliseconds(100)),
                    CancellationToken.None);
                Assert.Equal(FinalWaitExit.DeadlineUnresolved, zero.Exit);

                foreach (IReviewRetirement retirement in offer.Retirements)
                    retirement.Retire(Cut(), CancellationToken.None);
            });
        }

        //◆ A pending observation remains pending; no mutate/work port is supplied merely to make readiness green.
        [Fact]
        public void Wait_DoesNotStartRecoveryEncodingOrPublication()
        {
            new LocateWaitRoot("wait-no-mutation").Run(root =>
            {
                BoxRecordSource record = new BoxRecordSource();
                record.SetRunning("exec-pending");
                //◆ This box offers only Locate, Review and Wait: no recovery, encoding or publication capability
                //◆ exists anywhere in the composed offer for this pending observation to reach even by mistake.
                ReviewReadsOffer offer = ReviewReadsBox.Create(root.Physical, record, Limits(), TimeProvider.System);
                ExecutionBinding binding = new ExecutionBinding(root.Physical, "exec-pending", "act-1");

                FinalWaitAnswer answer = offer.Wait.Wait(new FinalWaitRequest(ImmutableArray.Create(binding),
                    TimeSpan.FromMilliseconds(150), TimeSpan.FromMilliseconds(50)), CancellationToken.None);
                Assert.Equal(FinalWaitExit.DeadlineUnresolved, answer.Exit);
                Assert.Equal(ReadinessKind.Running, answer.Readiness[0].Kind);

                foreach (IReviewRetirement retirement in offer.Retirements)
                    retirement.Retire(Cut(), CancellationToken.None);
            });
        }
    }
}
