// ◆ Box Publishes_SealedReviewBundles. Owns the published review namespace: a verified copy of exactly the sealed
//   source plus one derived foundation, and its reads. Hides staging, verification, rename and the projection rules.
//   Changes for bundle layout or projection. Adds no fact the sealed source lacks. Construction is inert.
using System;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;

namespace Mega.TestExecutionReview.Publishes_SealedReviewBundles
{
    public sealed class SealedReviewBundlesOptions
    {
        public SealedReviewBundlesOptions(string publicationRoot, TimeProvider time) { PublicationRoot = publicationRoot; Time = time; }
        public string PublicationRoot { get; }
        public TimeProvider Time { get; }
    }

    public sealed class SealedReviewBundlesOffer
    {
        public SealedReviewBundlesOffer(IReviewPublication publish, IPublicationRead read) { Publish = publish; Read = read; }
        public IReviewPublication Publish { get; }
        public IPublicationRead Read { get; }
    }

    public static class SealedReviewBundlesBox
    {
        public static SealedReviewBundlesOffer Create(SealedReviewBundlesOptions options, IEvidenceRead evidence, IExecutionWriteTail writeTail)
        {
            Copies_SealedSource.UnitFactory.Create(evidence, Derives_ReviewFoundation.UnitFactory.Create(), options.PublicationRoot, writeTail, options.Time, out IReviewPublication publish, out IPublicationRead read);
            return new SealedReviewBundlesOffer(publish, read);
        }
    }
}
