// ◆ Reads of what was published.
using System.Threading;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;

namespace Mega.TestExecutionReview.Publishes_SealedReviewBundles
{
    public interface IPublicationRead
    {
        // [Constraint] ReadPublication [REQ-043, REQ-013]: Report published, incomplete or absent standing for one
        //   execution.
        PublicationAnswer ReadPublication(ReadPublicationRequest request, CancellationToken cancellation);

        // [Constraint] ReadFoundation [REQ-038, REQ-044]: Return the published review foundation bound to its exact
        //   source digest.
        FoundationAnswer ReadFoundation(ReadPublicationRequest request, CancellationToken cancellation);

        // [Constraint] ReadPublishedSeries [REQ-016, REQ-043]: Return a bounded page of the bundle's verified resource
        //   series; Absent when nothing was published.
        SeriesAnswer ReadPublishedSeries(ReadSeriesRequest request, CancellationToken cancellation);

        // [Constraint] ReadPublishedPayload [REQ-011, REQ-043]: Return bounded bytes of the bundle's verified copy of
        //   one sealed entry, checked against its sealed binding.
        PayloadAnswer ReadPublishedPayload(PayloadRequest request, CancellationToken cancellation);
    }
}
