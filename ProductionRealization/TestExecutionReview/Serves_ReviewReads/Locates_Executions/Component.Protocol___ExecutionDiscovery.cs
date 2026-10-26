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
        private readonly IInvocationRead _invocations;
        private readonly IExecutionRead _history;
        private readonly IEvidenceRead _evidence;
        private readonly IPublicationRead _publication;
        private readonly IReadinessRules _readiness;

        internal ExecutionDiscovery(IInvocationRead invocations, IExecutionRead history, IEvidenceRead evidence, IPublicationRead publication, IReadinessRules readiness)
        {
            _invocations = invocations;
            _history = history;
            _evidence = evidence;
            _publication = publication;
            _readiness = readiness;
        }

        public LocateAnswer LocateExecutions(LocateRequest request, CancellationToken cancellation) { throw new NotImplementedException(); }
    }
}
