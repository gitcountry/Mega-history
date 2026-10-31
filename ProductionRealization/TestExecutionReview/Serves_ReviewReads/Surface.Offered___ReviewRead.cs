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
        //◆ imply20iscomplete.
        ReviewAnswer OpenReview(OpenReviewRequest request, CancellationToken cancellation);
        //◆ After binds exact source prefixes, filter and position; changed or unavailable originals never float to
        //◆ newer data.
        //◆ Unknown constrained fields are excluded and counted; each page retains all five related semantic groups.
        ReviewSlice ReadReview(ReadReviewRequest request, CancellationToken cancellation);
        ReviewFailureItemsPage ReadFailureItems(ReadReviewFailureItemsRequest request, CancellationToken cancellation);
        SeriesAnswer ReadSeries(ReadSeriesRequest request, CancellationToken cancellation);
        //◆ Only accepted still/MP4 bindings yield bytes; raw frame metadata is visibly unqualified, never a fallback.
        ReviewEvidenceAnswer ReadEvidence(ReviewEvidenceRequest request, CancellationToken cancellation);
    }
}
