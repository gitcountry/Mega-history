//◆ Scope:        Admits JPEGs from bounded headers, measured decoder facts and exact binding.
//◆ Best-known arts: validate before allocation; explicit uncertainty.
//◇ Minimal sufficiency: one JPEG qualification path; no generic image validator.

namespace Mega.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation
{
    internal static class JpegFacts
    {
        internal const string DecodedFormat = "jpeg";

        //◆ Scope:
        //◆   Owns:       Admission order and translation of the framing answer.
        //◆   Excludes:   The JPEG marker grammar belongs to IJpegFramingRules.
        internal static QualificationResult BeforeDecode(CandidateRead read, QualificationRequest request, JpegFrameCheck framing)
        {
            QualificationResult refused = RequestShape.Check(request);
            if (refused != null) return refused;
            QualificationResult unbound = ExactBinding.Check(read, request);
            if (unbound != null) return unbound;
            if (framing.Refusal != QualificationRefusal.None) return QualificationAnswer.Refused(framing.Refusal);
            return null;
        }

        //◇ Meaning:
        //◇   From:       Decoder facts after admission.
        //◇   Warrants:   Undecodable establishes Malformed. An unavailable or unfinished decode establishes no
        //◇               representation defect.
        internal static QualificationResult Decide(CandidateRead read, ImageDecodeFacts decoded, QualificationRequest request, JpegFrameCheck framing)
        {
            QualificationResult before = BeforeDecode(read, request, framing);
            if (before != null) return before;
            if (decoded == null || decoded.Status == ImageDecodeStatus.Unavailable || decoded.Status == ImageDecodeStatus.Busy)
                return QualificationAnswer.Unestablished(QualificationStatus.Unavailable, QualificationRefusal.None);
            if (decoded.Status == ImageDecodeStatus.Expired || decoded.Status == ImageDecodeStatus.Unfinished)
                return QualificationAnswer.Unestablished(QualificationStatus.Expired, QualificationRefusal.None);
            if (decoded.Status == ImageDecodeStatus.Undecodable) return QualificationAnswer.Refused(QualificationRefusal.Malformed);
            if (!string.Equals(decoded.Format, DecodedFormat)) return QualificationAnswer.Refused(QualificationRefusal.UnsupportedLayout);
            if (decoded.Width < 1 || decoded.Height < 1) return QualificationAnswer.Refused(QualificationRefusal.Malformed);
            RepresentationBounds bounds = request.Bounds;
            if (decoded.Width > bounds.MaxWidth || decoded.Height > bounds.MaxHeight) return QualificationAnswer.Refused(QualificationRefusal.OverBound);
            return QualificationAnswer.Qualified();
        }
    }
}
