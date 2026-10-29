// ◆ Construction surface of unit Derives_ExecutionReadiness (box Serves_ReviewReads): inert wiring of its own
//   components and Adapters.
using System;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;

namespace Mega.TestExecutionReview.Serves_ReviewReads.Derives_ExecutionReadiness
{
    // [Constraint] used only by Serves_ReviewReads's box composition (boundary guard MEGA003); each call builds new
    //   instances and forwards no operation.
    public static class UnitFactory
    {
        // [Constraint] the readiness rules.
        public static IReadinessRules Create()
        {
            return new ReadinessRules();
        }

        // [Constraint] the one concrete readiness acquisition course, distinct from its pure rules. These defaults
        //   are the experimental owner profile, not accepted producer maxima or a shipping memory/progress proof.
        public static IReadinessObservation CreateObserver(IExecutionRead history, IEvidenceRead evidence,
            IPublicationRead publication, TimeProvider time, ReadinessReadOptions options = null)
        {
            ReadinessReadOptions selected = options ?? new ReadinessReadOptions(8 * 1024 * 1024, 256,
                4 * 1024 * 1024, 16 * 1024 * 1024);
            if (selected.SourceQuantumBytes < 1 || selected.SourceQuantumRevisions < 1 ||
                selected.SourceRowBytes < 1 || selected.PendingBytes < 48)
                throw new ArgumentException("positive readiness read profile required", nameof(options));
            return new ReadinessReader(history, evidence, publication, new ReadinessRules(), time, selected);
        }
    }
}
