// ◆ Real image bytes written at test time by the platform's standard encoders (System.Drawing): JPEG at quality 55
//   and PNG, from synthetic gradients; byte arrays only, every drawing resource disposed before returning.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

namespace Mega.Tests.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation
{
    internal static class ImageSamples
    {
        internal static byte[] Jpeg(int width, int height) { return Encode(width, height, true); }

        internal static byte[] Png(int width, int height) { return Encode(width, height, false); }

        // [Constraint] a copy that stops `drop` bytes before the end, so a JPEG loses its EOI and part of its scan.
        internal static byte[] Shortened(byte[] bytes, int drop)
        {
            byte[] shorter = new byte[bytes.Length - drop];
            Array.Copy(bytes, shorter, shorter.Length);
            return shorter;
        }

        private static byte[] Encode(int width, int height, bool jpeg)
        {
            using (var bitmap = new Bitmap(width, height, PixelFormat.Format24bppRgb))
            {
                using (var graphics = Graphics.FromImage(bitmap))
                using (var brush = new LinearGradientBrush(new Rectangle(0, 0, width, height), Color.FromArgb(20, 90, 200), Color.FromArgb(230, 180, 40), 30f))
                using (var pen = new Pen(Color.FromArgb(10, 10, 10), 3f))
                {
                    graphics.FillRectangle(brush, 0, 0, width, height);
                    for (int x = 0; x < width; x += 37) graphics.DrawLine(pen, x, 0, width - x, height);
                }
                using (var stream = new MemoryStream())
                {
                    if (jpeg)
                    {
                        using (var parameters = new EncoderParameters(1))
                        {
                            parameters.Param[0] = new EncoderParameter(Encoder.Quality, 55L);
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
