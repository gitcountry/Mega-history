// ◆ The size a JPEG frame header declares.
namespace Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    internal sealed class JpegSize
    {
        internal JpegSize(bool found, int width, int height) { Found = found; Width = width; Height = height; }
        internal bool Found { get; }
        internal int Width { get; }
        internal int Height { get; }
    }
}
