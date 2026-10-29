// ◆ Construction surface of unit Reads_ReviewSlices (box Serves_ReviewReads): inert wiring of its own components and
//   Adapters.
using System;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;
using Mega.TestExecutionReview.Serves_ReviewReads.Derives_ExecutionReadiness;

namespace Mega.TestExecutionReview.Serves_ReviewReads.Reads_ReviewSlices
{
    // [Constraint] used only by Serves_ReviewReads's box composition (boundary guard MEGA003); each call builds new
    //   instances and forwards no operation.
    public static class UnitFactory
    {
        // [Constraint] the review retrieval.
        public static IReviewRead Create(IExecutionRead history, IEvidenceRead evidence, IPublicationRead publication,
            IReadinessObservation readiness, TimeProvider time, ReviewReadLimits limits)
        {
            return new ReviewRetrieval(history, evidence, publication, readiness, time, limits);
        }
    }
}
