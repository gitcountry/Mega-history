//◆ Admits JPEGs from bounded headers, measured decoder facts and exact binding.
//◆ Best-known arts: validate before allocation; explicit uncertainty.
//◇ Minimal sufficiency: one JPEG qualification path; no generic image validator.
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;

namespace Mega.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation
{
    internal static class JpegFacts
    {
        //◆ the container format DecodedImage reports when the platform decoder identified JPEG.
        internal const string DecodedFormat = "jpeg";

        //◆ After RequestShape and ExactBinding admit the bytes, null when the received framing (IJpegFramingRules.
        //◆  Inspect owns that grammar) also refuses nothing; otherwise framing's own refusal, translated to this
        //◆  request's QualificationResult. BeforeDecode owns only this admission order and translation.
        internal static QualificationResult BeforeDecode(CandidateRead read, QualificationRequest request, JpegFrameCheck framing)
        {
            QualificationResult refused = RequestShape.Check(request, RepresentationKind.Jpeg);
            if (refused != null) return refused;
            QualificationResult unbound = ExactBinding.Check(read, request);
            if (unbound != null) return unbound;
            if (framing.Refusal != QualificationRefusal.None) return QualificationAnswer.Refused(framing.Refusal);
            return null;
        }

        //◆ BeforeDecode's answer when it has one; otherwise, from the decoder's facts:
        //◆  - none or Unavailable answers Unavailable; Busy (no decode ran) answers Unavailable; Expired or
        //◆    Unfinished (the cut lapsed before the facts were measured) answers Expired; Undecodable is Malformed;
        //◆    a format other than DecodedFormat is UnsupportedLayout;
        //◆  - measured dimensions below 1 are Malformed; above Bounds.MaxWidth or MaxHeight, OverBound.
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
            return QualificationAnswer.Qualified(request, read.Length, decoded.Width, decoded.Height);
        }
    }
}
