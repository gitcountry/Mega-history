// ◆ Reads of what was published.
using System.Threading;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;

namespace Mega.TestExecutionReview.Publishes_SealedReviewBundles
{
    public interface IPublicationRead
    {
        // [Constraint] ReadPublication [REQ-043, REQ-013, REQ-007]: Qualify the publication/failure header against its
        //   original recorded identity/digest without materializing whole ledgers. Scanning carries no usable facts;
        //   original Cut/cancellation decide each call. Failed/Incomplete/Absent/Unavailable remain distinct.
        PublicationAnswer ReadPublication(ReadPublicationRequest request, CancellationToken cancellation);

        // [Constraint] ReadFoundation [REQ-038, REQ-044, REQ-007]: Return a header only after complete original
        //   foundation/source qualification. Legacy bundles remain readable without EI/ER roots; retain original
        //   encoding/digests and unknown fields, never invent an activation/pin or re-encode them as the new format.
        //   ReadPublication's original-cut/cancellation and progress-only rules also apply here.
        FoundationAnswer ReadFoundation(ReadPublicationRequest request, CancellationToken cancellation);

        // [Constraint] ReadPublicationPage [REQ-038, REQ-044, REQ-007]: Return bounded whole rows of the qualified
        //   foundation or failure record, echoing source/list/position and preserving order/content. Complete integrity
        //   precedes usable rows, including after an early match; Missing differs from present Empty. Reader pressure
        //   is temporary Unavailable, never proof of absence or permanent refusal; no reader-held writer gate.
        //   Honor the original call Cut/cancellation, never relabel quantum completion as success after expiry.
        PublicationPageAnswer ReadPublicationPage(ReadPublicationPageRequest request, CancellationToken cancellation);

        // [Constraint] ReleasePublicationRead [REQ-007]: Idempotently reclaim owner memory, even for unknown/stale
        //   tokens, without native retirement or storage mutation. Complete/abandoned holds end without another caller.
        void ReleasePublicationRead(PublicationReadCursor cursor);

        // [Constraint] ReadPublishedSeries [REQ-016, REQ-043]: Return a bounded page of the bundle's verified resource
        //   series; Absent when nothing was published. Qualification may examine the complete original files under
        //   this call's adequate original Cut, with owner memory/concurrency admission and bounded retained output/
        //   stream buffers; it promises no resumable fixed-input quantum. FromIndex selects output, not hash progress.
        SeriesAnswer ReadPublishedSeries(ReadSeriesRequest request, CancellationToken cancellation);

        // [Constraint] ReadPublishedPayload [REQ-011, REQ-043]: Return bounded bytes of the bundle's verified copy of
        //   one sealed entry, checked against its sealed binding. The same proportional complete-file/original-Cut
        //   qualification law applies; Offset selects output, never qualification progress. No bytes are usable before
        //   full original digest qualification. Foundation/page operations retain their separate work/progress laws.
        PayloadAnswer ReadPublishedPayload(PayloadRequest request, CancellationToken cancellation);
    }
}
