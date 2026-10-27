// ◆ Composes the Serves_ReviewReads box through its public factory over the given record reads and clock.
using System;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;
using Mega.TestExecutionReview.Serves_ReviewReads;

namespace Mega.Tests.TestExecutionReview.Serves_ReviewReads
{
    // [Constraint] each call composes a new box; the readiness rules inside are the box's own, never a substitute.
    internal static class ServesReviewReadsSetup
    {
        internal static ReviewReadsOffer Compose(IInvocationRead invocations, IExecutionRead history, IEvidenceRead evidence, IPublicationRead publication, TimeProvider time)
        {
            return ReviewReadsBox.Create(invocations, history, evidence, publication, time);
        }
    }
}
