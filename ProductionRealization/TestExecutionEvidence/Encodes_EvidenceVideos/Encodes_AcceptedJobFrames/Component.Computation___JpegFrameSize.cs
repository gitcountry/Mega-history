// ◆ The width and height a JPEG's own frame header declares, read before any decoder allocates an image.
namespace Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    internal static class JpegFrameSize
    {
        // [Constraint] The size of the first start-of-frame segment after SOI, walking segment lengths; Found false
        //   for anything else (no SOI, a scan or end before any frame header, a truncated segment).
        internal static JpegSize Read(byte[] bytes)
        {
            var none = new JpegSize(false, 0, 0);
            if (bytes == null || bytes.Length < 4 || bytes[0] != 0xFF || bytes[1] != 0xD8) return none;
            int at = 2;
            while (at + 4 <= bytes.Length)
            {
                if (bytes[at] != 0xFF) return none;
                byte marker = bytes[at + 1];
                if (marker == 0xFF)
                {
                    at++;
                    continue;
                }
                if (marker == 0x01 || (marker >= 0xD0 && marker <= 0xD7))
                {
                    at += 2;
                    continue;
                }
                if (marker == 0xD9 || marker == 0xDA) return none;
                int length = (bytes[at + 2] << 8) | bytes[at + 3];
                if (length < 2 || at + 2 + length > bytes.Length) return none;
                bool frameHeader = marker >= 0xC0 && marker <= 0xCF && marker != 0xC4 && marker != 0xC8 && marker != 0xCC;
                if (frameHeader)
                {
                    if (length < 7) return none;
                    return new JpegSize(true, (bytes[at + 7] << 8) | bytes[at + 8], (bytes[at + 5] << 8) | bytes[at + 6]);
                }
                at += 2 + length;
            }
            return none;
        }
    }
}
