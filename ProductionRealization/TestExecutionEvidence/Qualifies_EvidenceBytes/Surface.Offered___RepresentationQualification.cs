//◆ Qualify one rooted candidate's exact bytes as the JPEG this unit's own rule admits.
//◆ Best-known arts: exact content binding; fail-closed validation.
//◇ Minimal sufficiency: qualification does not accept, publish, register or delete evidence.
using System.Threading;

namespace Mega.TestExecutionEvidence.Qualifies_EvidenceBytes
{
    public interface IRepresentationQualification
    {
        //◆ QualifyRepresentation [REQ-011, REQ-029, REQ-007]: Qualify one locator's exact bounded bytes once,
        //◆  against the producer's length and digest binding and the admitted JPEG layout, answering that
        //◆  established status alone; never supply a raw fallback or trust a caller's qualification flag.
        //◆ Qualified means the exact bytes read equal the producer binding (length and SHA-256) and meet
        //◆  the admitted layout. Unavailable with Changed means a writer or an exclusive opener held the candidate when
        //◆  it was opened, so stable exact bytes could not be held: retryable, never Qualified and never a
        //◆  representation defect. The read excludes writers until it ends; Changed also answers, as a fail-closed
        //◆  guard the exclusion should make unreachable, bytes that end before or continue past the length found at
        //◆  open. A candidate altered despite the exclusion would differ from the producer digest and answer
        //◆  BindingMismatch.
        //◆ The exclusion is observed on local NTFS only; SMB, ReFS and other redirectors are unobserved.
        QualificationResult QualifyRepresentation(QualificationRequest request, CancellationToken cancellation);
    }
}
