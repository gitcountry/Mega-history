// ◆ The request checks made before anything is read or allocated: admitted rule identity, byte ceiling, image bounds
//   and binding form.
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;

namespace Mega.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation
{
    internal static class RequestShape
    {
        // [Constraint] null when the request may reach a read for `kind`; otherwise its refusal, in this order:
        //   - not `kind`, or not that kind's RepresentationRules (Version, RuleId): UnsupportedRule;
        //   - no Bounds or a negative MaxBytes; for Jpeg and Mp4 a MaxWidth or MaxHeight below 1: OverBound;
        //   - no Binding, a negative length, or a digest that is not 64 lowercase hex characters: BindingMismatch;
        //   - a bound length above MaxBytes: OverBound (the exact bytes could not be within the ceiling).
        internal static QualificationResult Check(QualificationRequest request, RepresentationKind kind)
        {
            if (!Admits(request, kind)) return QualificationAnswer.Refused(QualificationRefusal.UnsupportedRule);
            RepresentationBounds bounds = request.Bounds;
            if (bounds == null || bounds.MaxBytes < 0) return QualificationAnswer.Refused(QualificationRefusal.OverBound);
            if (kind != RepresentationKind.Utf8Text && (bounds.MaxWidth < 1 || bounds.MaxHeight < 1)) return QualificationAnswer.Refused(QualificationRefusal.OverBound);
            ProducerBinding binding = request.Binding;
            if (binding == null || binding.Length < 0 || !CanonicalDigest(binding.Sha256)) return QualificationAnswer.Refused(QualificationRefusal.BindingMismatch);
            if (binding.Length > bounds.MaxBytes) return QualificationAnswer.Refused(QualificationRefusal.OverBound);
            return null;
        }

        private static bool Admits(QualificationRequest request, RepresentationKind kind)
        {
            if (request.Kind != kind) return false;
            switch (kind)
            {
                case RepresentationKind.Jpeg: return string.Equals(request.Version, RepresentationRules.JpegV1Version) && string.Equals(request.RuleId, RepresentationRules.JpegV1RuleId);
                case RepresentationKind.Mp4: return string.Equals(request.Version, RepresentationRules.Mp4V1Version) && string.Equals(request.RuleId, RepresentationRules.Mp4V1RuleId);
                case RepresentationKind.Utf8Text: return string.Equals(request.Version, RepresentationRules.Utf8TextV1Version) && string.Equals(request.RuleId, RepresentationRules.Utf8TextV1RuleId);
                default: return false;
            }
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
