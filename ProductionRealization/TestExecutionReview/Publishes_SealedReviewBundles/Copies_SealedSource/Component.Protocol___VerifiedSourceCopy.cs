// ◆ Reads the sealed source before staging; one owned Adapter operation stages, verifies and renames.
using System;
using System.Threading;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles.Derives_ReviewFoundation;

namespace Mega.TestExecutionReview.Publishes_SealedReviewBundles.Copies_SealedSource
{
    // [Constraint] Owns: one execution's published review namespace: a verified copy of exactly the sealed source, plus
    //   the one foundation ProjectionRules derives from it, and reads of that namespace.
    // [Constraint] Excludes: add a fact or artifact the sealed source does not contain. A new derived artifact belongs
    //   in Maintains_EvidenceInventory as sealed evidence, or in ProjectionRules as projection, before it can be
    //   published.
    // [Constraint] Protocol: PublishReview: IEvidenceRead.OpenSource(manifest digest) returns the stored immutable
    //   SourceManifest; Derive from that value alone; stage the foundation, every entry with ReviewCopy and Payload
    //   Present (each read by ReadPayload and checked against its sealed length and digest), and the pinned resource
    //   series (read in bounded pages by ReadSeries with the manifest's SampleSeriesReference as Expected, so the owner
    //   verifies every page; written in the same canonical data encoding as the foundation, its own length and digest
    //   recorded in PublishedFile); then StageVerifyRename. A definitive read failure (a payload Missing established by
    //   a successful read, Unavailable(ExpectedDataMissing or DigestMismatch) for either payload or pinned series, or a
    //   digest mismatch verified here) makes publication impossible: RecordFailure writes PublicationFailure (Failed
    //   once confirmed, Uncertain otherwise). Unavailable(Storage), Expired, Cancelled, Changing or a store refusal
    //   establishes no permanent loss: answer Unavailable and retry within later callers' bounds.
    //   ReadPublishedSeries/Payload preserve the same reason distinction; readiness keeps transient PublishOwed versus
    //   a durably confirmed definitive Failed. Never turn an unknown read into an empty value or terminal failure. No
    //   live snapshot or later history is read, so a retry after an uncertain publication derives the same foundation
    //   digest (AlreadyPublished when the namespace already holds it); entries with ReviewCopy false (exactly the
    //   retention-eligible inputs covered by a verified video) are not copied, so their later retirement changes
    //   nothing published.
    // [Constraint] Protocol: ReadPublication answers Found, Failed with the recorded failure, Incomplete, Absent or the
    //   read's own unavailability. ReadPublishedSeries and ReadPublishedPayload read the bundle's verified files,
    //   checked against their PublishedFile digest and, for a payload, the sealed binding: the portable result stays
    //   readable after the data root is gone.
    internal sealed class VerifiedSourceCopy : IReviewPublication, IPublicationRead
    {
        private readonly IEvidenceRead _evidence;
        private readonly IProjectionRules _projection;
        private readonly IPublicationStore _store;

        internal VerifiedSourceCopy(IEvidenceRead evidence, IProjectionRules projection, IPublicationStore store)
        {
            _evidence = evidence;
            _projection = projection;
            _store = store;
        }


        public PublicationResult PublishReview(PublishRequest request, CancellationToken cancellation) { throw new NotImplementedException(); }
        public PublicationAnswer ReadPublication(ReadPublicationRequest request, CancellationToken cancellation) { throw new NotImplementedException(); }
        public FoundationAnswer ReadFoundation(ReadPublicationRequest request, CancellationToken cancellation) { throw new NotImplementedException(); }
        public SeriesAnswer ReadPublishedSeries(ReadSeriesRequest request, CancellationToken cancellation) { throw new NotImplementedException(); }
        public PayloadAnswer ReadPublishedPayload(PayloadRequest request, CancellationToken cancellation) { throw new NotImplementedException(); }
    }
}
