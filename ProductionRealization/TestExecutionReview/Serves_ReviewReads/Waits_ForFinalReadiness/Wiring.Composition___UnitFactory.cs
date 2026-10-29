// ◆ Construction surface of unit Waits_ForFinalReadiness (box Serves_ReviewReads): inert wiring of its own components
//   and Adapters.
using System;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;
using Mega.TestExecutionReview.Serves_ReviewReads.Derives_ExecutionReadiness;

namespace Mega.TestExecutionReview.Serves_ReviewReads.Waits_ForFinalReadiness
{
    // [Constraint] used only by Serves_ReviewReads's box composition (boundary guard MEGA003); each call builds new
    //   instances and forwards no operation.
    public static class UnitFactory
    {
        // [Constraint] the bounded final wait with its poll pause on the same clock.
        public static IFinalWait Create(IInvocationRead invocations, IReadinessObservation readiness, TimeProvider time,
            ReviewReadLimits limits)
        {
            return new BoundedFinalWait(invocations, readiness, new PollPause(time), time, limits);
        }
    }
}
