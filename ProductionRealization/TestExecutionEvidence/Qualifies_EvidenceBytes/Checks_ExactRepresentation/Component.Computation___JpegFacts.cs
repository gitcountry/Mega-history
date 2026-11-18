//◆ Scope: Admits JPEGs from measured decoder facts within the request's declared dimension bounds.

namespace Mega.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation
{
    internal static class JpegFacts
    {
        internal const string DecodedFormat = "jpeg";

        //◆ Precondition:
        //◆   Requires:   The request shape, the read's exact binding and the framing answer already admitted this
        //◆               candidate, and the decode was submitted after them.
        //◆   By:         The qualification Protocol, at its one pre-decode validation boundary.
        //◆ BoundInference:
        //◆   From:       Decoder facts after admission.
        //◆   Warrants:   Undecodable establishes Malformed. An unavailable, pending or expired decode establishes no
        //◆               representation defect.
        internal static QualificationResult Decide(ImageDecodeFacts decoded, QualificationRequest request)
        {
            if (decoded == null || decoded.Status == ImageDecodeStatus.Unavailable || decoded.Status == ImageDecodeStatus.Busy)
                return QualificationAnswer.Unestablished(QualificationStatus.Unavailable, QualificationRefusal.None);
            if (decoded.Status == ImageDecodeStatus.Unfinished)
                return QualificationAnswer.Unestablished(QualificationStatus.Pending, QualificationRefusal.None);
            if (decoded.Status == ImageDecodeStatus.Expired)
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
