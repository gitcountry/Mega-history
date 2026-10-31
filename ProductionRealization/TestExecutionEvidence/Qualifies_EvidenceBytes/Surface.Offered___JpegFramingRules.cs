//◆ Inspect bounded JPEG framing and declared dimensions without native decoding or byte qualification.
//◆ Best-known arts: functional core; bounds before allocation; one representation-rule owner.
//◇ Minimal sufficiency: Capture and Encoder receive one pure check instead of platform decoding or duplicate parsers.
namespace Mega.TestExecutionEvidence.Qualifies_EvidenceBytes
{
    public interface IJpegFramingRules
    {
        //◆ None rejects no framing or declared bound; it does not certify decodability or invent unknown dimensions.
        //◆ Borrow bytes synchronously without retaining or mutating them; the caller keeps them stable until return.
        JpegFrameCheck Inspect(byte[] bytes, RepresentationBounds bounds);
    }
}
