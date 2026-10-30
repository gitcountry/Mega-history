//◆ Inert wiring of the bounded final wait and its poll pause.
using System;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;
using Mega.TestExecutionReview.Serves_ReviewReads.Derives_ExecutionReadiness;

namespace Mega.TestExecutionReview.Serves_ReviewReads.Waits_ForFinalReadiness
{
    //◆ used only by Serves_ReviewReads's box composition or this unit's own unit test
    //◆  (boundary guard MEGA003); each call builds new instances and forwards no operation.
    public static class UnitFactory
    {
        public static IFinalWait Create(IInvocationRead invocations, IReadinessObservation readiness, TimeProvider time,
            ReviewReadLimits limits)
        {
            return new BoundedFinalWait(invocations, readiness, new PollPause(time), time, limits);
        }
    }
}
