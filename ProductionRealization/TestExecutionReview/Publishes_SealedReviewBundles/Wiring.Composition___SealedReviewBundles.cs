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
        // [Constraint] mandatory owner/caller capacities, not format limits or a universal shipping default. The root
        //   derives MaxSourceReturnedDecodedBytes from the SAME actual EI configuration; it bounds one returned graph,
        //   not EI's private cache or a release of data still held here. Publication reserves header plus current page.
        public SealedReviewBundlesOptions(string publicationRoot, TimeProvider time,
            PublicationReadAdmissionLimits readAdmissionLimits, SourceReadPageBudget sourcePageBudget,
            SourceReadWorkBudget sourceWorkBudget, long maxSourceReturnedDecodedBytes,
            int maxActivePublications, long maxPublicationResidentBytes, long maxTotalPublicationResidentBytes,
            int maxTimelineRunRows)
        {
            PublicationRoot = publicationRoot; Time = time; ReadAdmissionLimits = readAdmissionLimits;
            SourcePageBudget = sourcePageBudget; SourceWorkBudget = sourceWorkBudget;
            MaxSourceReturnedDecodedBytes = maxSourceReturnedDecodedBytes;
            MaxActivePublications = maxActivePublications; MaxPublicationResidentBytes = maxPublicationResidentBytes;
            MaxTotalPublicationResidentBytes = maxTotalPublicationResidentBytes; MaxTimelineRunRows = maxTimelineRunRows;
        }
        public string PublicationRoot { get; }
        public TimeProvider Time { get; }
        public PublicationReadAdmissionLimits ReadAdmissionLimits { get; }
        public SourceReadPageBudget SourcePageBudget { get; }
        public SourceReadWorkBudget SourceWorkBudget { get; }
        public long MaxSourceReturnedDecodedBytes { get; }
        public int MaxActivePublications { get; }
        public long MaxPublicationResidentBytes { get; }
        public long MaxTotalPublicationResidentBytes { get; }
        public int MaxTimelineRunRows { get; }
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
            Copies_SealedSource.UnitFactory.Create(evidence, Derives_ReviewFoundation.UnitFactory.Create(),
                options.PublicationRoot, writeTail, options.Time, options.ReadAdmissionLimits,
                options.SourcePageBudget, options.SourceWorkBudget, options.MaxSourceReturnedDecodedBytes,
                options.MaxActivePublications, options.MaxPublicationResidentBytes,
                options.MaxTotalPublicationResidentBytes, options.MaxTimelineRunRows,
                out IReviewPublication publish, out IPublicationRead read);
            return new SealedReviewBundlesOffer(publish, read);
        }
    }
}
