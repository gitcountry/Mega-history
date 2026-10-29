// ◆ Progressive read-only review.
using System.Threading;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;

namespace Mega.TestExecutionReview.Serves_ReviewReads
{
    public interface IReviewRead
    {
        // [Constraint] OpenReview [REQ-038, REQ-044, REQ-013]: Serve the compact published overview (spine, counts,
        //   digests), or before one exists a live summary with counts labelled not final, with readiness disclosed;
        //   rows come from ReadReview.
        ReviewAnswer OpenReview(OpenReviewRequest request, CancellationToken cancellation);

        // [Constraint] ReadReviewCoverage [REQ-007, REQ-038, REQ-044]: Page the original published coverage text only
        //   after complete integrity qualification, under the request's exact source/foundation expectations. No
        //   source mutation, synthetic empty list or live replacement. This fixed operation lets the existing overview
        //   output stream its complete coverage array/lines without retaining that array in the compact spine.
        ReviewCoveragePage ReadCoverage(ReadReviewCoverageRequest request, CancellationToken cancellation);

        // [Constraint] ReadReviewFailureItems [REQ-007, REQ-013, REQ-043]: Page the exact original qualified failure
        //   record's item list, preserving order and Missing versus Empty. Original-cut/cancellation and complete
        //   integrity precede usable references; temporary pressure never proves missing or permits partial success.
        ReviewFailureItemsPage ReadFailureItems(ReadReviewFailureItemsRequest request, CancellationToken cancellation);

        // [Constraint] ReadReviewItemUses [REQ-007, REQ-038]: Page the index parent's original uses under exactly its
        //   captured inventory pin or qualified publication, preserving every use/order/default/unknown. Full source
        //   integrity precedes usable rows; no newer source substitution, deduplication or same-name parent lookup.
        //   Honor original Cut/cancellation and temporary whole-use fit pressure; release private read state on exit.
        ReviewItemUsesPage ReadItemUses(ReadReviewItemUsesRequest request, CancellationToken cancellation);

        // [Constraint] ReadReview [REQ-013, REQ-040, REQ-038]: Return a bounded filtered slice over the index fields
        //   (time, type, provenance, availability, command, window, trigger, session) paging the timeline, index,
        //   triggers, jobs and gaps under one row bound with a continuation, that echoes the applied selection, counts
        //   rows excluded because a constrained field was unknown, and never claims to be the whole case; before
        //   publication it reads the live snapshot's items and jobs, labelled not final.
        ReviewSlice ReadReview(ReadReviewRequest request, CancellationToken cancellation);

        // [Constraint] ReadReviewSeries [REQ-016, REQ-040]: Return a bounded page of the execution's resource series
        //   for the timeline, checked against the series the source or publication pins; disclose a gap rather than an
        //   empty series.
        SeriesAnswer ReadSeries(ReadSeriesRequest request, CancellationToken cancellation);

        // [Constraint] ReadReviewEvidence [REQ-011, REQ-013]: Return bounded payload bytes checked by digest against
        //   the binding record, without requalifying identical bytes.
        ReviewEvidenceAnswer ReadEvidence(ReviewEvidenceRequest request, CancellationToken cancellation);
    }
}
