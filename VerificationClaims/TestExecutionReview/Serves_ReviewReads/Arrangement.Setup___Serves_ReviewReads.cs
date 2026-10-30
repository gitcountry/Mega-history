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
            var limits = new ReviewReadsBoxOptions(65536, 65536, 65536, 65536,
                128, 1048576, 8388608, 16, 2, 4194304, 16777216, 33554432, 16777216);
            return Compose(invocations, history, evidence, publication, time, limits);
        }

        internal static ReviewReadsOffer Compose(IInvocationRead invocations, IExecutionRead history, IEvidenceRead evidence,
            IPublicationRead publication, TimeProvider time, ReviewReadsBoxOptions limits)
        {
            return ReviewReadsBox.Create(invocations, history, evidence, publication, time, limits);
        }
    }
}
