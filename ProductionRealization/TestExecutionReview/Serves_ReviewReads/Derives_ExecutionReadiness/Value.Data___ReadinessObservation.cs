// ◆ Qualified inputs and derived readiness for one observation; no payload ledgers or read authority.
using System;
using System.Collections.Immutable;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;

namespace Mega.TestExecutionReview.Serves_ReviewReads.Derives_ExecutionReadiness
{
    public sealed class ReadinessObservation
    {
        public ReadinessObservation(ReadExecutionResult history, EvidenceAnswer evidence,
            PublicationAnswer publication, ImmutableArray<PendingJob> pendingJobs, Readiness readiness)
        { History = history; Evidence = evidence; Publication = publication; PendingJobs = pendingJobs;
            Readiness = readiness; }
        public ReadExecutionResult History { get; }
        public EvidenceAnswer Evidence { get; }
        public PublicationAnswer Publication { get; }
        public ImmutableArray<PendingJob> PendingJobs { get; }
        public Readiness Readiness { get; }
    }

}
