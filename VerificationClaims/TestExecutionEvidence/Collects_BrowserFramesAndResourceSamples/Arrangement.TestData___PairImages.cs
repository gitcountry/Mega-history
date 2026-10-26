// ◆ Real JPEG bytes for the capture Pair, written at test time by the platform's standard encoder (System.Drawing) from
//   a synthetic gradient of the frozen frame size; byte arrays only, every drawing resource disposed before returning.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples
{
    internal static class PairImages
    {
        // [Constraint] a 64x48 JPEG at quality 55 whose content differs by `shade`, so each frame has its own bytes.
        internal static byte[] Jpeg(int shade)
        {
            using (var bitmap = new Bitmap(64, 48, PixelFormat.Format24bppRgb))
            {
                using (var graphics = Graphics.FromImage(bitmap))
                using (var brush = new LinearGradientBrush(new Rectangle(0, 0, 64, 48), Color.FromArgb(200, shade % 256, 60), Color.FromArgb(30, 160, 220), 45f))
                {
                    graphics.FillRectangle(brush, 0, 0, 64, 48);
                }
                using (var stream = new MemoryStream())
                using (var parameters = new EncoderParameters(1))
                {
                    parameters.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 55L);
                    bitmap.Save(stream, JpegEncoder(), parameters);
                    return stream.ToArray();
                }
            }
        }

        private static ImageCodecInfo JpegEncoder()
        {
            foreach (ImageCodecInfo codec in ImageCodecInfo.GetImageEncoders())
            {
                if (codec.FormatID == ImageFormat.Jpeg.Guid) return codec;
            }
            throw new InvalidOperationException("the platform has no JPEG encoder");
        }
    }
}
