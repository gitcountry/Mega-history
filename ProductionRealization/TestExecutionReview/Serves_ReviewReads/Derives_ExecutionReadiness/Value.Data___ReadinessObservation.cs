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

    // [Constraint] Finite caller-independent operation profile. Pending bytes charge both reference-array copies,
    //   each retained pending/reference object and its strings conservatively; source decoder scratch is additional
    //   and remains under that owner's admission. Values/CLR accounting and large-row progress need measured proof
    //   before shipping adoption. A larger declared profile may retry temporary pressure; no accepted row is capped.
    public sealed class ReadinessReadOptions
    {
        public ReadinessReadOptions(long sourceQuantumBytes, int sourceQuantumRevisions,
            long sourceRowBytes, long pendingBytes)
        { SourceQuantumBytes = sourceQuantumBytes; SourceQuantumRevisions = sourceQuantumRevisions;
            SourceRowBytes = sourceRowBytes; PendingBytes = pendingBytes; }
        public long SourceQuantumBytes { get; }
        public int SourceQuantumRevisions { get; }
        public long SourceRowBytes { get; }
        public long PendingBytes { get; }
    }
}
