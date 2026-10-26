// ◆ Bounded polling of readiness for a selection; never mutates anything.
using System;
using System.Threading;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;
using Mega.TestExecutionReview.Serves_ReviewReads.Derives_ExecutionReadiness;

namespace Mega.TestExecutionReview.Serves_ReviewReads.Waits_ForFinalReadiness
{
    internal sealed class BoundedFinalWait : IFinalWait
    {
        private readonly IInvocationRead _invocations;
        private readonly IExecutionRead _history;
        private readonly IEvidenceRead _evidence;
        private readonly IPublicationRead _publication;
        private readonly IReadinessRules _readiness;
        private readonly TimeProvider _time;

        internal BoundedFinalWait(IInvocationRead invocations, IExecutionRead history, IEvidenceRead evidence, IPublicationRead publication, IReadinessRules readiness, TimeProvider time)
        {
            _invocations = invocations;
            _history = history;
            _evidence = evidence;
            _publication = publication;
            _readiness = readiness;
            _time = time;
        }

        public FinalWaitAnswer WaitForFinalization(FinalWaitRequest request, CancellationToken cancellation) { throw new NotImplementedException(); }
    }
}
