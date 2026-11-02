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

        //◆ null when the exact bytes may go to the decoder; otherwise the answer. After RequestShape and
        //◆  ExactBinding:
        //◆  - frame: empty bytes are Truncated; bytes not starting with SOI (FF D8) are Malformed; bytes not ending
        //◆    with EOI (FF D9) are Truncated, whatever a lenient decoder renders from them;
        //◆  - declared size: when the marker segments before the first SOS hold a frame header (SOF0-SOF15 except
        //◆    DHT, JPG and DAC) whose width or height exceeds Bounds, OverBound without decoding. A segment walk that
        //◆    finds no frame header refuses nothing; the decoder's facts decide.
        internal static QualificationResult BeforeDecode(CandidateRead read, QualificationRequest request, JpegFrameCheck framing)
        { throw new System.NotImplementedException(); }

        //◆ BeforeDecode's answer when it has one; otherwise, from the decoder's facts:
        //◆  - none or Unavailable answers Unavailable; Busy (no decode ran) answers Unavailable; Expired or
        //◆    Unfinished (the cut lapsed before the facts were measured) answers Expired; Undecodable is Malformed;
        //◆    a format other than DecodedFormat is UnsupportedLayout;
        //◆  - measured dimensions below 1 are Malformed; above Bounds.MaxWidth or MaxHeight, OverBound.
        internal static QualificationResult Decide(CandidateRead read, ImageDecodeFacts decoded, QualificationRequest request, JpegFrameCheck framing)
        { throw new System.NotImplementedException(); }
    }
}
