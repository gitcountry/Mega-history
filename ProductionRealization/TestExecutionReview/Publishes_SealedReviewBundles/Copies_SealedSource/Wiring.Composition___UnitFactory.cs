// ◆ Construction surface of unit Copies_SealedSource (box Publishes_SealedReviewBundles): inert wiring of its own
//   components.
using System;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles.Derives_ReviewFoundation;

namespace Mega.TestExecutionReview.Publishes_SealedReviewBundles.Copies_SealedSource
{
    // [Constraint] used only by Publishes_SealedReviewBundles's box composition (boundary guard MEGA003); each call
    //   builds new instances and forwards no operation.
    public static class UnitFactory
    {
        // [Constraint] the verified source copy with its publication store, offered as publication and read.
        public static void Create(IEvidenceRead evidence, IProjectionRules projection, string publicationRoot,
            IExecutionWriteTail writeTail, TimeProvider time, PublicationReadAdmissionLimits readAdmissionLimits,
            SourceReadPageBudget sourcePageBudget, SourceReadWorkBudget sourceWorkBudget,
            long maxSourceReturnedDecodedBytes, int maxActivePublications, long maxPublicationResidentBytes,
            long maxTotalPublicationResidentBytes, int maxTimelineRunRows,
            out IReviewPublication publish, out IPublicationRead read)
        {
            PublicationStore store = new PublicationStore(publicationRoot, writeTail, time, projection, readAdmissionLimits,
                maxActivePublications, maxPublicationResidentBytes, maxTotalPublicationResidentBytes);
            VerifiedSourceCopy copy = new VerifiedSourceCopy(evidence, projection, store, sourcePageBudget,
                sourceWorkBudget, maxSourceReturnedDecodedBytes, maxTimelineRunRows);
            publish = copy;
            read = store;
        }
    }
}
