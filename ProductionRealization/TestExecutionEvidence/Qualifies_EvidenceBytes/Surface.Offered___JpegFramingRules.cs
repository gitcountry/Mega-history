//◆ Inspect bounded JPEG framing and declared dimensions without native decoding or byte qualification.
//◆ Best-known arts: functional core; bounds before allocation; one representation-rule owner.
//◇ Minimal sufficiency: Capture and Encoder receive one pure check instead of platform decoding or duplicate parsers.
namespace Mega.TestExecutionEvidence.Qualifies_EvidenceBytes
{
    public interface IJpegFramingRules
    {
        //◆ None rejects no framing or declared bound; it never certifies decodability or invents unknown dimensions:
        //◆  - empty bytes are Truncated; not starting SOI (FF D8) is Malformed; not ending EOI (FF D9) is
        //◆    Truncated, whatever a lenient decoder would render;
        //◆  - a frame header (SOF0-SOF15 except DHT, JPG, DAC) before the first SOS over Bounds' width or height
        //◆    is OverBound without decoding; finding none leaves DimensionsKnown false, refusing nothing.
        //◆ Borrow bytes synchronously without retaining or mutating them; the caller keeps them stable until return.
        JpegFrameCheck Inspect(byte[] bytes, RepresentationBounds bounds);
    }
}
