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
        internal BoundedFinalWait(IInvocationRead invocations, IExecutionRead history, IEvidenceRead evidence, IPublicationRead publication, IReadinessRules readiness, TimeProvider time) { throw new NotImplementedException(); }
        public FinalWaitAnswer WaitForFinalization(FinalWaitRequest request, CancellationToken cancellation) { throw new NotImplementedException(); }
    }
}
