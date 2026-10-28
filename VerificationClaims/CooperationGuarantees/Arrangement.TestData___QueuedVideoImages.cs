// ◆ Real JPEG bytes for the queued-video cooperation, written at test time by the platform's standard encoder
//   (System.Drawing) from a synthetic gradient of the frozen frame size; byte arrays only, every drawing resource
//   disposed before returning.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

namespace Mega.Tests.CooperationGuarantees
{
    internal static class QueuedVideoImages
    {
        internal const int Width = 160;
        internal const int Height = 120;

        // [Constraint] a Width x Height JPEG whose content differs by `shade`, so each frame has its own bytes.
        internal static byte[] Jpeg(int shade)
        {
            using (var bitmap = new Bitmap(Width, Height, PixelFormat.Format24bppRgb))
            {
                using (var graphics = Graphics.FromImage(bitmap))
                using (var brush = new LinearGradientBrush(new Rectangle(0, 0, Width, Height), Color.FromArgb(200, Math.Abs(shade * 7) % 256, 60), Color.FromArgb(30, 160, 220), 45f))
                {
                    graphics.FillRectangle(brush, 0, 0, Width, Height);
                }
                using (var stream = new MemoryStream())
                using (var parameters = new EncoderParameters(1))
                {
                    parameters.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 60L);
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
