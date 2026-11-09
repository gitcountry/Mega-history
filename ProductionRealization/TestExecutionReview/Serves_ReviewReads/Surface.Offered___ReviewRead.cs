//◆ Scope:        Read fixed source-bound review pages and qualified artifact bytes without mutating execution state.
//◆ Best-known arts: bounded streaming; immutable selection; least authority.
//◇ Minimal sufficiency: direct fact projection replaces bundle, inventory, pin and generic item-use stores.
using System.Threading;

namespace Mega.TestExecutionReview.Serves_ReviewReads
{
    public interface IReviewRead
    {
        //◆ Invariant:    Overview counts retained per-entity metadata against the fold-entry budget and keeps aggregate
        //◆               categories in constant space.
        //◆ Meaning:
        //◆   From:       Unavailable with Capacity.
        //◆   Warrants:   The answer establishes no usable partial rows.
        //◆   Excludes:   A truncated success or an automation failure.
        //◆ Meaning:
        //◆   From:       The first bounded failure page in Overview.
        //◆   Warrants:   The same fold supplies its items. Total and After disclose what the fold established about
        //◆               remaining failures. A short fold cannot establish a whole-source total.
        //◆   Excludes:   A complete case inferred from twenty rows or no continuation alone.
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
        //◆ Meaning:
        //◆   From:       The Gaps group.
        //◆   Warrants:   Its rows are recorded source-loss observations. Derived unmet coverage belongs in the overview
        //◆               and failure items.
        //◆   Excludes:   Evidence completeness inferred from an empty Gaps group.
        ReviewSlice ReadReview(ReadReviewRequest request, CancellationToken cancellation);
        ReviewFailureItemsPage ReadFailureItems(ReadReviewFailureItemsRequest request, CancellationToken cancellation);
        SeriesAnswer ReadSeries(ReadSeriesRequest request, CancellationToken cancellation);
        //◆ Meaning:
        //◆   From:       An accepted qualified still or MP4 binding.
        //◆   Warrants:   Its exact content is eligible for bounded byte retrieval.
        //◆   Excludes:   Raw frame metadata carries no fallback authority.
        ReviewEvidenceAnswer ReadEvidence(ReviewEvidenceRequest request, CancellationToken cancellation);
    }
}
