// ◆ Fail-closed qualification of one exact candidate against its producer binding.
using System.Threading;

namespace Mega.TestExecutionEvidence.Qualifies_EvidenceBytes
{
    public interface IRepresentationQualification
    {
        // [Constraint] QualifyRepresentation [REQ-011, REQ-029, REQ-007]: Qualify the exact bounded bytes once, against
        //   the producer's length and digest binding and the admitted layout, returning the qualified snapshot; never
        //   supply a raw fallback or trust a caller's qualification flag.
        QualificationResult QualifyRepresentation(QualificationRequest request, CancellationToken cancellation);
    }
}
