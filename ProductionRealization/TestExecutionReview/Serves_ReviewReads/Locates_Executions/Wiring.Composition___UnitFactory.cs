//◆ Inert wiring of execution discovery over the catalog and readiness observation.
using System;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;
using Mega.TestExecutionReview.Serves_ReviewReads.Derives_ExecutionReadiness;

namespace Mega.TestExecutionReview.Serves_ReviewReads.Locates_Executions
{
    //◆ used only by Serves_ReviewReads's box composition or this unit's own unit test
    //◆  (boundary guard MEGA003); each call builds new instances and forwards no operation.
    public static class UnitFactory
    {
        public static ILocateExecutions Create(IInvocationRead invocations, IReadinessObservation readiness, ReviewReadLimits limits)
        {
            return new ExecutionDiscovery(invocations, readiness, limits);
        }
    }
}
