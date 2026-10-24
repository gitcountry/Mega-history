// ◆ Pages the catalog and attaches each execution's derived readiness.
using System;
using System.Threading;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;
using Mega.TestExecutionReview.Serves_ReviewReads.Derives_ExecutionReadiness;

namespace Mega.TestExecutionReview.Serves_ReviewReads.Locates_Executions
{
    internal sealed class ExecutionDiscovery : ILocateExecutions
    {
        internal ExecutionDiscovery(IInvocationRead invocations, IExecutionRead history, IEvidenceRead evidence, IPublicationRead publication, IReadinessRules readiness) { throw new NotImplementedException(); }
        public LocateAnswer LocateExecutions(LocateRequest request, CancellationToken cancellation) { throw new NotImplementedException(); }
    }
}
