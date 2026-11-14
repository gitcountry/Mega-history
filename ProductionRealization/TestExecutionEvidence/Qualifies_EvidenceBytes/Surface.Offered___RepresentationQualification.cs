//◆ Scope: Qualify one rooted candidate's exact bytes as the JPEG this unit's own rule admits.
using System.Threading;

namespace Mega.TestExecutionEvidence.Qualifies_EvidenceBytes
{
    public interface IRepresentationQualification
    {
        //◆ QualifyRepresentation [REQ-011, REQ-029, REQ-007]
        //◆ Duty:
        //◆   Actor:      The qualification owner.
        //◆   Do:         Qualify the locator's exact bounded bytes once against the producer length and digest and
        //◆               admitted JPEG layout. Return only the established standing, with no raw fallback and
        //◆               without relying on a caller's qualification flag.
        //◆ BoundInference:
        //◆   From:       Qualified.
        //◆   Warrants:   The exact bytes read matched the producer length and SHA-256 and met the admitted layout.
        //◆ BoundInference:
        //◆   From:       Pending.
        //◆   Warrants:   The decode of these exact bytes was submitted or still acts; no standing is established yet.
        //◆               The caller asks again with the same candidate and bounds, presenting this answer's receipt,
        //◆               to collect its answer. An ask without it neither collects nor drops that decode.
        //◆   LeavesOpen: Whether those bytes qualify.
        //◆ BoundInference:
        //◆   From:       Unavailable without a refusal.
        //◆   Warrants:   Nothing about the bytes. A decode for another caller still acts, among other causes; two
        //◆               asks of one candidate are a lower bound, not a promise.
        //◆ BoundInference:
        //◆   From:       Unavailable with Changed.
        //◆   Warrants:   A writer or exclusive opener prevented a stable read, or the read disagreed with the length at
        //◆               open through short or excess bytes. Retry remains possible.
        //◆   LeavesOpen: Whether a later stable read would qualify or establish a representation defect.
        //◆ Invariant:    The read excludes writers until it ends.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Report Changed for short or excess bytes.
        //◇   Because:    A mismatch against the length at open leaves stable bytes unestablished, even if write
        //◇               exclusion should make that outcome unreachable.
        //◆ BoundInference:
        //◆   From:       A candidate altered despite exclusion.
        //◆   Warrants:   A digest different from the producer binding establishes BindingMismatch.
        //◇ CiteReliedOnFact:
        //◇   Source:     Local NTFS observations.
        //◇   Fact:       Writer exclusion is established on local NTFS. SMB, ReFS and other redirectors remain
        //◇               unobserved.
        QualificationResult QualifyRepresentation(QualificationRequest request, CancellationToken cancellation);
    }
}
