//◆ Read fixed source-bound review pages and qualified artifact bytes without mutating execution state.
//◆ Best-known arts: bounded streaming; immutable selection; least authority.
//◇ Minimal sufficiency: direct fact projection replaces bundle, inventory, pin and generic item-use stores.
using System.Threading;
using System;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecutionReview.Serves_ReviewReads
{
    public interface IReviewRead
    {
        //◆ Count only retained per-entity metadata against the visible fold-entry budget; aggregate categories stay
        //◆ constant-space.
        //◆ Capacity exhaustion is Unavailable/Capacity with no usable partial rows, never truncated success or test
        //◆ failure.
        //◆ Overview includes the first bounded failure page from the same fold; its total/After never
        //◆ imply 20 is complete.
        ReviewAnswer OpenReview(OpenReviewRequest request, CancellationToken cancellation);
        //◆ After binds exact source prefixes, filter and position; changed or unavailable originals never float to
        //◆ newer data.
        //◆ Each page retains all five related semantic groups. A filter dimension constrains only the groups whose
        //◆ rows carry that member: roles, availability and represented time the index; triggerIds the index and
        //◆ triggers; windowIds those two and a gap's own recorded WindowId; sessionIds the index and a timeline
        //◆ row's own recorded session, by row kind, borrowed from no other row. Within an applicable group an
        //◆ unknown member is excluded and counted, a known nonmatch excluded uncounted; an inapplicable dimension
        //◆ leaves a group untouched as related context. The sequence range applies to every group, and gapsOnly is
        //◆ the only group selector.
        //◆ Gaps projects recorded source-loss observations only. Derived unmet coverage belongs to the overview and
        //◆ failure items, so an empty Gaps group alone establishes no complete evidence.
        ReviewSlice ReadReview(ReadReviewRequest request, CancellationToken cancellation);
        ReviewFailureItemsPage ReadFailureItems(ReadReviewFailureItemsRequest request, CancellationToken cancellation);
        SeriesAnswer ReadSeries(ReadSeriesRequest request, CancellationToken cancellation);
        //◆ Only accepted still/MP4 bindings yield bytes; raw frame metadata is visibly unqualified, never a fallback.
        ReviewEvidenceAnswer ReadEvidence(ReviewEvidenceRequest request, CancellationToken cancellation);
    }
}
