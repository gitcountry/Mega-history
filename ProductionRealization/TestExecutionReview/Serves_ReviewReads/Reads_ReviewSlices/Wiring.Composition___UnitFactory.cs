//◆ Inert wiring of review retrieval over history, inventory, publication and readiness reads.
using System;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;
using Mega.TestExecutionReview.Serves_ReviewReads.Derives_ExecutionReadiness;

namespace Mega.TestExecutionReview.Serves_ReviewReads.Reads_ReviewSlices
{
    //◆ used only by Serves_ReviewReads's box composition or this unit's own unit test
    //◆  (boundary guard MEGA003); each call builds new instances and forwards no operation.
    public static class UnitFactory
    {
        public static IReviewRead Create(IExecutionRead history, IEvidenceRead evidence, IPublicationRead publication,
            IReadinessObservation readiness, TimeProvider time, ReviewReadLimits limits)
        {
            return new ReviewRetrieval(history, evidence, publication, readiness, time, limits);
        }
    }
}
