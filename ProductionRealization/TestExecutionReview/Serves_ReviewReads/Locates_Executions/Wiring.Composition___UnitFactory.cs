// ◆ Construction surface of unit Locates_Executions (box Serves_ReviewReads): inert wiring of its own components and
//   Adapters.
using System;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;
using Mega.TestExecutionReview.Serves_ReviewReads.Derives_ExecutionReadiness;

namespace Mega.TestExecutionReview.Serves_ReviewReads.Locates_Executions
{
    // [Constraint] used only by Serves_ReviewReads's box composition (boundary guard MEGA003); each call builds new
    //   instances and forwards no operation.
    public static class UnitFactory
    {
        // [Constraint] the execution discovery.
        public static ILocateExecutions Create(IInvocationRead invocations, IExecutionRead history, IEvidenceRead evidence, IPublicationRead publication, IReadinessRules readiness)
        {
            return new ExecutionDiscovery(invocations, history, evidence, publication, readiness);
        }
    }
}
