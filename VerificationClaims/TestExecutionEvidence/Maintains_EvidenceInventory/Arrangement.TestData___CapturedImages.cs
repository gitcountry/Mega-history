// ◆ Real image bytes written at test time by the platform's standard encoders (System.Drawing): a JPEG at the profile's
//   quality and a PNG, from a synthetic gradient; byte arrays only, every drawing resource disposed before returning.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

namespace Mega.Tests.TestExecutionEvidence.Maintains_EvidenceInventory
{
    internal static class CapturedImages
    {
        internal static byte[] Jpeg(int width, int height, int shade = 40) { return Encode(width, height, shade, true); }

        internal static byte[] Png(int width, int height) { return Encode(width, height, 40, false); }

        private static byte[] Encode(int width, int height, int shade, bool jpeg)
        {
            using (var bitmap = new Bitmap(width, height, PixelFormat.Format24bppRgb))
            {
                using (var graphics = Graphics.FromImage(bitmap))
                using (var brush = new LinearGradientBrush(new Rectangle(0, 0, width, height), Color.FromArgb(200, shade, 60), Color.FromArgb(30, 160, 220), 45f))
                {
                    graphics.FillRectangle(brush, 0, 0, width, height);
                }
                using (var stream = new MemoryStream())
                {
                    if (jpeg)
                    {
                        using (var parameters = new EncoderParameters(1))
                        {
                            parameters.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 55L);
                            bitmap.Save(stream, JpegEncoder(), parameters);
                        }
                    }
                    else
                    {
                        bitmap.Save(stream, ImageFormat.Png);
                    }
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
