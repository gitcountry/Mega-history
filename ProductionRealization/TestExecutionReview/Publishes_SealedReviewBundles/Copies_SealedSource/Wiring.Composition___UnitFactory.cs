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
        // [Constraint] the longest publication root, in characters, at which every review bundle and failure record of
        //   any execution id stages within the platform path limit (PublicationStore's Path budget:
        //   259 - 44 - 96 - 73 = 46). Startup refuses a longer root as a configuration fault, so the store's own
        //   refusal of a staging beyond the limit is never reached in operation.
        public const int MaxPublicationRootLength = PublicationStore.MaxFilePath - PublicationStore.StagingOverhead - PublicationStore.MaxKeyLength - ReviewBundleFormat.LongestPath;

        // [Constraint] the verified source copy with its publication store, offered as publication and read.
        public static void Create(IEvidenceRead evidence, IProjectionRules projection, string publicationRoot, IExecutionWriteTail writeTail, TimeProvider time, out IReviewPublication publish, out IPublicationRead read)
        {
            VerifiedSourceCopy copy = new VerifiedSourceCopy(evidence, projection, new PublicationStore(publicationRoot, writeTail, time));
            publish = copy;
            read = copy;
        }
    }
}
