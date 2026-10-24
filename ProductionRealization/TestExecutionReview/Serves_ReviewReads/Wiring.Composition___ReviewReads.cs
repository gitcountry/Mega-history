// ◆ Box Serves_ReviewReads. Owns read-only review: locating executions, progressive review reads, readiness derivation
//   and a bounded final wait. Hides readiness derivation and paging. Changes for review reading needs. Mutates nothing.
//   Construction is inert.
using System;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;

namespace Mega.TestExecutionReview.Serves_ReviewReads
{
    public sealed class ReviewReadsOffer
    {
        public ReviewReadsOffer(ILocateExecutions locate, IReviewRead review, IFinalWait finalWait) { Locate = locate; Review = review; FinalWait = finalWait; }
        public ILocateExecutions Locate { get; }
        public IReviewRead Review { get; }
        public IFinalWait FinalWait { get; }
    }

    public static class ReviewReadsBox
    {
        public static ReviewReadsOffer Create(IInvocationRead invocations, IExecutionRead history, IEvidenceRead evidence, IPublicationRead publication, TimeProvider time)
        {
            Derives_ExecutionReadiness.IReadinessRules readiness = Derives_ExecutionReadiness.UnitFactory.Create();
            return new ReviewReadsOffer(
                Locates_Executions.UnitFactory.Create(invocations, history, evidence, publication, readiness),
                Reads_ReviewSlices.UnitFactory.Create(history, evidence, publication, readiness),
                Waits_ForFinalReadiness.UnitFactory.Create(invocations, history, evidence, publication, readiness, time));
        }
    }
}
