//◆ Scope:        Checks byte ceiling, dimensions and binding before reading.
//◆ Best-known arts: validate at boundary; bounded resource admission.
//◇ Minimal sufficiency: rejects unsupported shapes early; no configurable validation engine.
using Mega.SharedPrimitives.Binds_ContentBytes;

namespace Mega.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation
{
    internal static class RequestShape
    {
        internal static QualificationResult Check(QualificationRequest request)
        {
            RepresentationBounds bounds = request.Bounds;
            if (bounds == null || bounds.MaxBytes < 0) return QualificationAnswer.Refused(QualificationRefusal.OverBound);
            if (bounds.MaxWidth < 1 || bounds.MaxHeight < 1) return QualificationAnswer.Refused(QualificationRefusal.OverBound);
            ContentBinding binding = request.Binding;
            if (binding == null || binding.Length < 0 || !CanonicalDigest(binding.Sha256)) return QualificationAnswer.Refused(QualificationRefusal.BindingMismatch);
            if (binding.Length > bounds.MaxBytes) return QualificationAnswer.Refused(QualificationRefusal.OverBound);
            return null;
        }

        private static bool CanonicalDigest(string digest)
        {
            if (digest == null || digest.Length != 64) return false;
            for (int i = 0; i < digest.Length; i++)
            {
                char c = digest[i];
                if (!((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f'))) return false;
            }
            return true;
        }
    }
}
