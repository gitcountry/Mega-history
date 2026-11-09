//◆ Scope: Checks read outcome, length, byte bound and digest against the producer binding.
//◆ Best-known arts: content-addressed identity; fail-closed validation.
//◇ Minimal sufficiency: one exact-byte check; a hash never stands in for format validation.
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.SharedPrimitives.Computes_ValueDigests;

namespace Mega.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation
{
    internal static class ExactBinding
    {
        //◆ BoundInference:
        //◆   From:       A complete read within the request ceiling.
        //◆   Warrants:   Null means its reported length and lowercase-hex SHA-256 match the producer binding.
        //◆   LeavesOpen: Whether the bytes meet the representation rule or can be decoded.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Classify the read before checking the bound and digest.
        //◇   Because:    A missing or inconsistent read is Unavailable. Changed remains retryable without a
        //◇               representation defect.
        internal static QualificationResult Check(CandidateRead read, QualificationRequest request)
        {
            if (read == null) return QualificationAnswer.Unestablished(QualificationStatus.Unavailable, QualificationRefusal.None);
            switch (read.Status)
            {
                case CandidateReadStatus.Read: break;
                case CandidateReadStatus.OverBound: return QualificationAnswer.Refused(QualificationRefusal.OverBound);
                case CandidateReadStatus.Changed: return QualificationAnswer.Unestablished(QualificationStatus.Unavailable, QualificationRefusal.Changed);
                case CandidateReadStatus.Expired: return QualificationAnswer.Unestablished(QualificationStatus.Expired, QualificationRefusal.None);
                default: return QualificationAnswer.Unestablished(QualificationStatus.Unavailable, QualificationRefusal.None);
            }
            byte[] bytes = read.Bytes;
            if (bytes == null || read.Length != bytes.Length) return QualificationAnswer.Unestablished(QualificationStatus.Unavailable, QualificationRefusal.None);
            RepresentationBounds bounds = request.Bounds;
            if (bounds == null || read.Length > bounds.MaxBytes) return QualificationAnswer.Refused(QualificationRefusal.OverBound);
            ContentBinding binding = request.Binding;
            if (binding == null || binding.Length != read.Length) return QualificationAnswer.Refused(QualificationRefusal.BindingMismatch);
            if (!string.Equals(HexText.Sha256Of(bytes), binding.Sha256)) return QualificationAnswer.Refused(QualificationRefusal.BindingMismatch);
            return null;
        }
    }
}
