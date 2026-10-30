// ◆ Reads that never turn absence into proof of nonacceptance (O88).
using System.Threading;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory
{
    public interface IEvidenceRead
    {
        // [Constraint] ReadEvidence [REQ-007, REQ-008, REQ-019, REQ-013]: Return only the closed bounded selection at
        //   its captured inventory pin, satisfying exact/minimum expectations. Entire-prefix validation precedes Ready
        //   or selection absence/unknown, including after an early match. Qualified expected Job/Item missing is
        //   Unavailable(ExpectedDataMissing), never a borrowed same-id row; absent inventory never means no accepted
        //   work. Scanning carries no usable facts. Honor the original Cut/cancellation; never repair or grant effects.
        //   Changing applies only while this process's write acts; readers never hold its writer gate.
        //   Pages retain source order and their exact pin; after writes a fresh current settlement is a new traversal.
        //   Incomplete aggregate knowledge never establishes all-clean, no pending work or healthy census/idle.
        EvidenceAnswer ReadEvidence(ReadEvidenceRequest request, CancellationToken cancellation);

        // [Constraint] ReleaseEvidenceRead [REQ-007]: Idempotent owner-memory reclamation, including stale tokens;
        //   no native retirement. Completed state is reclaimed; expiry/sweep use SourceReadAdmissionLimits' policy.
        void ReleaseEvidenceRead(EvidenceReadCursor cursor);

        // [Constraint] ReadSeries [REQ-016, REQ-005]: Return a bounded page of the recorded resource samples in order,
        //   checked against the expected series when one is named; an expected series that cannot be read is
        //   Unavailable, never empty. Store unreadability maps to Storage, confirmed expected absence to
        //   ExpectedDataMissing and count/digest mismatch to DigestMismatch. Live absence is Missing; Expired/Cancelled
        //   remain their own answer, never definitive absence. A null request, an invalid binding, a negative
        //   FromIndex, a MaxItems below 1, a malformed Expected or a head positively of another binding is Refused.
        SeriesAnswer ReadSeries(ReadSeriesRequest request, CancellationToken cancellation);

        // [Constraint] OpenSource [REQ-009, REQ-007]: Return the descriptor only after complete original source/digest
        //   qualification; Scanning has progress only. Legacy embedded sources need no surviving ER root or forged
        //   pin. Preserve original encoding/digest and missing fields, never re-encode them as a new seal. A requested
        //   digest mismatch remains Refused; NotSealed never proves no accepted work. Each call honors its own
        //   Cut/cancellation.
        SourceAnswer OpenSource(OpenSourceRequest request, CancellationToken cancellation);

        // [Constraint] ReadSourcePage [REQ-009, REQ-007]: Return complete bounded rows of the named qualified source,
        //   with exact identity/list/position echoed, original order and no silent omission. Ready follows complete
        //   source qualification, never a prefix match. Missing differs from present Empty; no repair or write
        //   authority. Temporary reader pressure is Unavailable, not permanent refusal; readers never hold the writer's
        //   gate.
        //   Each call honors its original Cut/cancellation; Scanning never relabels expiry as success.
        SourcePageAnswer ReadSourcePage(ReadSourcePageRequest request, CancellationToken cancellation);

        // [Constraint] ReleaseSourceRead [REQ-007]: Idempotent owner-memory reclamation, including unknown/stale
        //   tokens; no native retirement or storage mutation. Completion reclaims state; abandoned state ends by finite
        //   lease.
        void ReleaseSourceRead(SourceReadCursor cursor);

        // [Constraint] ReadPayload [REQ-011, REQ-013, REQ-008]: Return bounded bytes checked against the binding
        //   digest; keep Retired, expected-but-missing Unavailable and Missing apart.
        PayloadAnswer ReadPayload(PayloadRequest request, CancellationToken cancellation);
    }
}
