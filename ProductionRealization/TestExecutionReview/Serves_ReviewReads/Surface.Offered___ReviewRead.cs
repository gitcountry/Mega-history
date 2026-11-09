//◆ Scope: Read fixed source-bound review pages and qualified artifact bytes without mutating execution state.
//◆ Best-known arts: bounded streaming; immutable selection; least authority.
//◇ Minimal sufficiency: direct fact projection replaces bundle, inventory, pin and generic item-use stores.
using System.Threading;

namespace Mega.TestExecutionReview.Serves_ReviewReads
{
    public interface IReviewRead
    {
        //◆ Invariant:    Overview counts retained per-entity metadata against the fold-entry budget and keeps aggregate
        //◆               categories in constant space.
        //◆ BoundInference:
        //◆   From:       Unavailable with Capacity.
        //◆   Warrants:   No usable partial rows are established. This is a read failure.
        //◆   LeavesOpen: Whether the automation itself failed.
        //◆ BoundInference:
        //◆   From:       The first bounded failure page in Overview.
        //◆   Warrants:   The same fold supplies these items. Total and After report what it established. A short fold
        //◆               cannot establish the whole total. Twenty rows or no continuation alone cannot establish
        //◆               completeness.
        ReviewAnswer OpenReview(OpenReviewRequest request, CancellationToken cancellation);
        //◆ Invariant:    After binds the exact source prefixes, filter and position. Changed or unavailable originals
        //◆               cannot move to newer data.
        //◆ Invariant:    Each page retains the five semantic groups. Roles, availability and represented time constrain
        //◆               Index. Trigger IDs constrain Index and Triggers. Window IDs constrain those two groups and a
        //◆               Gap's own recorded window. Session IDs constrain Index and the Timeline row's own session by
        //◆               row kind.
        //◆ Invariant:    An applicable unknown field is excluded and counted. A known nonmatch is excluded without a
        //◆               count. An inapplicable field leaves the group as context. Sequence range applies to all
        //◆               groups. GapsOnly alone selects groups.
        //◆ BoundInference:
        //◆   From:       The Gaps group.
        //◆   Warrants:   Rows are recorded source losses. Derived unmet coverage belongs in Overview and FailureItems.
        //◆   LeavesOpen: Whether evidence coverage was complete when Gaps is empty.
        ReviewSlice ReadReview(ReadReviewRequest request, CancellationToken cancellation);
        ReviewFailureItemsPage ReadFailureItems(ReadReviewFailureItemsRequest request, CancellationToken cancellation);
        SeriesAnswer ReadSeries(ReadSeriesRequest request, CancellationToken cancellation);
        //◆ BoundInference:
        //◆   From:       An accepted qualified still or MP4 binding.
        //◆   Warrants:   Exact accepted content is eligible for bounded retrieval. Raw frame metadata gives no fallback
        //◆               authority.
        ReviewEvidenceAnswer ReadEvidence(ReviewEvidenceRequest request, CancellationToken cancellation);
    }
}
