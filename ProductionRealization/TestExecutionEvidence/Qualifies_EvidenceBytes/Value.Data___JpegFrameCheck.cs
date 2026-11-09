//◆ Scope:        The pure framing refusal and any dimensions actually declared by the bounded JPEG header.
namespace Mega.TestExecutionEvidence.Qualifies_EvidenceBytes
{
    public sealed class JpegFrameCheck
    {
        public JpegFrameCheck(QualificationRefusal refusal, bool dimensionsKnown, int width, int height)
        { Refusal = refusal; DimensionsKnown = dimensionsKnown; Width = width; Height = height; }
        public QualificationRefusal Refusal { get; }
        public bool DimensionsKnown { get; }
        public int Width { get; }
        public int Height { get; }
    }
}
