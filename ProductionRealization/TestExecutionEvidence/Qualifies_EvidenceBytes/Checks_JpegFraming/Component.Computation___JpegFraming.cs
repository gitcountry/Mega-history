//◆ Inspect the bounded JPEG frame markers and declared dimensions without I/O or native allocation.
//◆ Best-known arts: functional core; validation before allocation; bounded parsing.
//◇ Minimal sufficiency: one framing rule serves capture and encoding; still decoding remains separately qualified.
namespace Mega.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_JpegFraming
{
    internal sealed class JpegFraming : IJpegFramingRules
    {
        public JpegFrameCheck Inspect(byte[] bytes, RepresentationBounds bounds)
        { throw new System.NotImplementedException(); }
    }
}
