//◆ Scope: Inspect bounded JPEG framing and declared dimensions without native decoding or byte qualification.
namespace Mega.TestExecutionEvidence.Qualifies_EvidenceBytes
{
    public interface IJpegFramingRules
    {
        //◆ Precondition:
        //◆   Requires:   Keep the borrowed bytes stable until Inspect returns.
        //◆   By:         The caller.
        //◆ Duty:
        //◆   Actor:      The framing rule.
        //◆   Do:         Borrow the bytes synchronously without retaining or mutating them.
        //◆ BoundInference:
        //◆   From:       A framing answer of None.
        //◆   Warrants:   The inspected framing and declared bounds were accepted. An absent frame header leaves
        //◆               DimensionsKnown false.
        //◆   LeavesOpen: Decodability and any dimensions the inspected headers do not declare.
        //◆ BoundInference:
        //◆   From:       The bounded marker read.
        //◆   Warrants:   Empty bytes or missing terminal EOI (FF D9) are Truncated. Missing initial SOI (FF D8) is
        //◆               Malformed. A frame header before the first SOS (SOF0–SOF15 except DHT, JPG and DAC) exceeding
        //◆               width or height is OverBound.
        JpegFrameCheck Inspect(byte[] bytes, RepresentationBounds bounds);
    }
}
