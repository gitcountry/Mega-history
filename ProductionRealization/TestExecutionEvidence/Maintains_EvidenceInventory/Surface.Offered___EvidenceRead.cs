// ◆ Reads that never turn absence into proof of nonacceptance (O88).
using System.Threading;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory
{
    public interface IEvidenceRead
    {
        // [Constraint] ReadEvidence [REQ-008, REQ-019, REQ-013]: Return the inventory snapshot with readiness and
        //   completeness; expected records that cannot be found are Unavailable; an absent inventory never means no
        //   accepted work.
        EvidenceAnswer ReadEvidence(ReadEvidenceRequest request, CancellationToken cancellation);

        // [Constraint] ReadSeries [REQ-016, REQ-005]: Return a bounded page of the recorded resource samples in order,
        //   checked against the expected series when one is named; an expected series that cannot be read is
        //   Unavailable, never empty. Store unreadability maps to Storage, confirmed expected absence to
        //   ExpectedDataMissing and count/digest mismatch to DigestMismatch. Live absence is Missing; Expired/Cancelled
        //   remain their own answer, never definitive absence. A null request, an invalid binding, a negative
        //   FromIndex, a MaxItems below 1, a malformed Expected or a head positively of another binding is Refused.
        SeriesAnswer ReadSeries(ReadSeriesRequest request, CancellationToken cancellation);

        // [Constraint] OpenSource [REQ-009]: Open the sealed manifest pinned by its digest.
        SourceAnswer OpenSource(OpenSourceRequest request, CancellationToken cancellation);

        // [Constraint] ReadPayload [REQ-011, REQ-013, REQ-008]: Return bounded bytes checked against the binding
        //   digest; keep Retired, expected-but-missing Unavailable and Missing apart.
        PayloadAnswer ReadPayload(PayloadRequest request, CancellationToken cancellation);
    }
}
