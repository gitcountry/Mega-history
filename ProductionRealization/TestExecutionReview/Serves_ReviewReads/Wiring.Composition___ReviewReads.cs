// ◆ Box Serves_ReviewReads. Owns read-only review: locating executions, progressive review reads, readiness derivation
//   and a bounded final wait. Hides readiness derivation and paging. Changes for review reading needs. Mutates nothing.
//   Construction is inert.
using System;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;

namespace Mega.TestExecutionReview.Serves_ReviewReads
{
    // [Constraint] source limits must be the same configuration used to construct the supplied ER/EI/SRB readers.
    //   No hidden transfer ceiling or decoded-size default is inferred from encoded page limits. Each of the four
    //   unit reservations is independent; MaximumReservedBytes is their exact configured sum, excluding the source
    //   owners' private admission and caller-held answers/output staging, which have their own additional budgets.
    public sealed class ReviewReadsBoxOptions
    {
        public ReviewReadsBoxOptions(long historyTransferBytes, long inventoryTransferBytes, long publicationTransferBytes,
            long catalogTransferBytes,
            int maxPageItems, long maxPagePayloadBytes, long sourceQuantumBytes, int sourceQuantumRevisions,
            int maxConcurrentPerUnit, long readinessBytes, long locateBytes, long sliceBytes, long finalWaitBytes)
        {
            if (historyTransferBytes < 1 || inventoryTransferBytes < 1 || publicationTransferBytes < 1 || catalogTransferBytes < 1 ||
                maxPageItems < 1 || maxPagePayloadBytes < 1 || sourceQuantumBytes < 1 || sourceQuantumRevisions < 1 || maxConcurrentPerUnit < 1 ||
                readinessBytes < 1 || locateBytes < 1 || sliceBytes < 1 || finalWaitBytes < 1)
                throw new ArgumentException("positive matching review/source profiles required");
            Readiness = new ReviewReadLimits(maxConcurrentPerUnit, readinessBytes, maxPageItems,
                maxPagePayloadBytes, sourceQuantumBytes, sourceQuantumRevisions, historyTransferBytes,
                inventoryTransferBytes, publicationTransferBytes, catalogTransferBytes, readinessBytes);
            Location = new ReviewReadLimits(maxConcurrentPerUnit, locateBytes, maxPageItems,
                maxPagePayloadBytes, sourceQuantumBytes, sourceQuantumRevisions, historyTransferBytes,
                inventoryTransferBytes, publicationTransferBytes, catalogTransferBytes, readinessBytes);
            Slices = new ReviewReadLimits(maxConcurrentPerUnit, sliceBytes, maxPageItems,
                maxPagePayloadBytes, sourceQuantumBytes, sourceQuantumRevisions, historyTransferBytes,
                inventoryTransferBytes, publicationTransferBytes, catalogTransferBytes, readinessBytes);
            FinalWait = new ReviewReadLimits(maxConcurrentPerUnit, finalWaitBytes, maxPageItems,
                maxPagePayloadBytes, sourceQuantumBytes, sourceQuantumRevisions, historyTransferBytes,
                inventoryTransferBytes, publicationTransferBytes, catalogTransferBytes, readinessBytes);
            MaximumReservedBytes = checked(maxConcurrentPerUnit *
                checked(readinessBytes + locateBytes + sliceBytes + finalWaitBytes));
        }
        public ReviewReadLimits Readiness { get; }
        public ReviewReadLimits Location { get; }
        public ReviewReadLimits Slices { get; }
        public ReviewReadLimits FinalWait { get; }
        public long MaximumReservedBytes { get; }
    }

    public sealed class ReviewReadsOffer
    {
        public ReviewReadsOffer(ILocateExecutions locate, IReviewRead review, IFinalWait finalWait) { Locate = locate; Review = review; FinalWait = finalWait; }
        public ILocateExecutions Locate { get; }
        public IReviewRead Review { get; }
        public IFinalWait FinalWait { get; }
    }

    public static class ReviewReadsBox
    {
        public static ReviewReadsOffer Create(IInvocationRead invocations, IExecutionRead history, IEvidenceRead evidence,
            IPublicationRead publication, TimeProvider time, ReviewReadsBoxOptions options)
        {
            Derives_ExecutionReadiness.IReadinessObservation readiness = Derives_ExecutionReadiness.UnitFactory.CreateObserver(
                history, evidence, publication, time, options.Readiness);
            return new ReviewReadsOffer(
                Locates_Executions.UnitFactory.Create(invocations, readiness, options.Location),
                Reads_ReviewSlices.UnitFactory.Create(history, evidence, publication, readiness, time, options.Slices),
                Waits_ForFinalReadiness.UnitFactory.Create(invocations, readiness, time, options.FinalWait));
        }
    }
}
