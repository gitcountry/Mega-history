//◆ Checks read outcome, length, byte bound and digest against the producer binding.
//◆ Best-known arts: content-addressed identity; fail-closed validation.
//◇ Minimal sufficiency: one exact-byte check; a hash never stands in for format validation.
using System.Security.Cryptography;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Mega.SharedPrimitives.Binds_ContentBytes;

namespace Mega.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation
{
    internal static class ExactBinding
    {
        //◆ null when the read is Read, within Bounds.MaxBytes, and its length and SHA-256 equal the
        //◆  producer binding; otherwise the answer, in this order:
        //◆  - read OverBound: Refused OverBound; Changed: Unavailable with Changed; Expired: Expired; Unavailable, a
        //◆    missing read or bytes disagreeing with the reported length: Unavailable (never a representation defect);
        //◆  - no Bounds, or more bytes than MaxBytes: Refused OverBound;
        //◆  - no Binding, another length, or a digest that is not the bytes' lowercase-hex SHA-256: BindingMismatch.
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
            if (!string.Equals(Sha256Hex(bytes), binding.Sha256)) return QualificationAnswer.Refused(QualificationRefusal.BindingMismatch);
            return null;
        }

        private static string Sha256Hex(byte[] bytes)
        {
            byte[] hash;
            using (var sha = new SHA256Managed())
            {
                hash = sha.ComputeHash(bytes);
            }
            const string Digits = "0123456789abcdef";
            char[] hex = new char[hash.Length * 2];
            for (int i = 0; i < hash.Length; i++)
            {
                hex[2 * i] = Digits[hash[i] >> 4];
                hex[2 * i + 1] = Digits[hash[i] & 0xF];
            }
            return new string(hex);
        }
    }
}
