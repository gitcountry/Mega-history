// ◆ Decides JPEG admission from the platform decoder's measured facts and the producer binding.
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;

namespace Mega.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation
{
    internal static class JpegFacts
    {
        // [Constraint] the container format DecodedImage reports when the platform decoder identified JPEG.
        internal const string DecodedFormat = "jpeg";

        // [Constraint] null when the exact bytes may go to the decoder; otherwise the answer. After RequestShape and
        //   ExactBinding:
        //   - frame: empty bytes are Truncated; bytes not starting with SOI (FF D8) are Malformed; bytes not ending
        //     with EOI (FF D9) are Truncated, whatever a lenient decoder renders from them;
        //   - declared size: when the marker segments before the first SOS hold a frame header (SOF0-SOF15 except
        //     DHT, JPG and DAC) whose width or height exceeds Bounds, OverBound without decoding. A segment walk that
        //     finds no frame header refuses nothing; the decoder's facts decide.
        internal static QualificationResult BeforeDecode(CandidateRead read, QualificationRequest request)
        {
            QualificationResult refused = RequestShape.Check(request, RepresentationKind.Jpeg);
            if (refused != null) return refused;
            QualificationResult unbound = ExactBinding.Check(read, request);
            if (unbound != null) return unbound;
            byte[] bytes = read.Bytes;
            QualificationRefusal frame = Frame(bytes);
            if (frame != QualificationRefusal.None) return QualificationAnswer.Refused(frame);
            if (DeclaredOverBound(bytes, request.Bounds)) return QualificationAnswer.Refused(QualificationRefusal.OverBound);
            return null;
        }

        // [Constraint] BeforeDecode's answer when it has one; otherwise, from the decoder's facts:
        //   - none or Unavailable answers Unavailable; Busy (no decode ran) answers Unavailable; Expired or
        //     Unfinished (the cut lapsed before the facts were measured) answers Expired; Undecodable is Malformed;
        //     a format other than DecodedFormat is UnsupportedLayout;
        //   - measured dimensions below 1 are Malformed; above Bounds.MaxWidth or MaxHeight, OverBound.
        internal static QualificationResult Decide(CandidateRead read, ImageDecodeFacts decoded, QualificationRequest request)
        {
            QualificationResult early = BeforeDecode(read, request);
            if (early != null) return early;
            if (decoded == null) return QualificationAnswer.Unestablished(QualificationStatus.Unavailable, QualificationRefusal.None);
            switch (decoded.Status)
            {
                case ImageDecodeStatus.Decoded: break;
                case ImageDecodeStatus.Undecodable: return QualificationAnswer.Refused(QualificationRefusal.Malformed);
                case ImageDecodeStatus.Expired:
                case ImageDecodeStatus.Unfinished: return QualificationAnswer.Unestablished(QualificationStatus.Expired, QualificationRefusal.None);
                default: return QualificationAnswer.Unestablished(QualificationStatus.Unavailable, QualificationRefusal.None);
            }
            if (!string.Equals(decoded.Format, DecodedFormat)) return QualificationAnswer.Refused(QualificationRefusal.UnsupportedLayout);
            if (decoded.Width < 1 || decoded.Height < 1) return QualificationAnswer.Refused(QualificationRefusal.Malformed);
            if (decoded.Width > request.Bounds.MaxWidth || decoded.Height > request.Bounds.MaxHeight) return QualificationAnswer.Refused(QualificationRefusal.OverBound);
            return QualificationAnswer.Qualified(request, read.Length, decoded.Width, decoded.Height);
        }

        private static QualificationRefusal Frame(byte[] bytes)
        {
            int length = bytes.Length;
            if (length == 0) return QualificationRefusal.Truncated;
            if (length < 2 || bytes[0] != 0xFF || bytes[1] != 0xD8) return QualificationRefusal.Malformed;
            if (length < 4 || bytes[length - 2] != 0xFF || bytes[length - 1] != 0xD9) return QualificationRefusal.Truncated;
            return QualificationRefusal.None;
        }

        private static bool DeclaredOverBound(byte[] bytes, RepresentationBounds bounds)
        {
            int at = 2;
            while (at + 1 < bytes.Length)
            {
                if (bytes[at] != 0xFF) return false;
                int marker = bytes[at + 1];
                if (marker == 0xFF)
                {
                    at++;
                    continue;
                }
                if (marker == 0xD9 || marker == 0xDA) return false;
                if (marker == 0x01 || (marker >= 0xD0 && marker <= 0xD7))
                {
                    at += 2;
                    continue;
                }
                if (at + 3 >= bytes.Length) return false;
                int length = (bytes[at + 2] << 8) | bytes[at + 3];
                if (length < 2 || at + 2 + length > bytes.Length) return false;
                bool frameHeader = marker >= 0xC0 && marker <= 0xCF && marker != 0xC4 && marker != 0xC8 && marker != 0xCC;
                if (frameHeader)
                {
                    if (length < 7) return false;
                    int height = (bytes[at + 5] << 8) | bytes[at + 6];
                    int width = (bytes[at + 7] << 8) | bytes[at + 8];
                    return width > bounds.MaxWidth || height > bounds.MaxHeight;
                }
                at += 2 + length;
            }
            return false;
        }
    }
}
