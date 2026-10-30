// ◆ Synthetic JPEG bytes for this Pair's existing dimensions/quality; drawing resources close before intake.
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;

namespace Mega.Tests.TestExecutionReview.Serves_ReviewReads
{
    // [Constraint] creates test bytes only; the Pair still substitutes representation qualification and proves no
    //   real decoder, browser capture, physical encoder or shipping media profile by using these bytes.
    internal static class PairFrame
    {
        internal static byte[] Jpeg(int width, int height, int quality)
        {
            ImageCodecInfo jpeg = null;
            foreach (ImageCodecInfo candidate in ImageCodecInfo.GetImageEncoders())
                if (candidate.FormatID == ImageFormat.Jpeg.Guid) { jpeg = candidate; break; }
            if (jpeg == null) throw new InvalidOperationException("the platform has no JPEG encoder");
            using (var bitmap = new Bitmap(width, height, PixelFormat.Format24bppRgb))
            using (var stream = new MemoryStream())
            using (var parameters = new EncoderParameters(1))
            {
                using (var drawing = Graphics.FromImage(bitmap)) { drawing.Clear(Color.CornflowerBlue); }
                parameters.Param[0] = new EncoderParameter(Encoder.Quality, (long)quality);
                bitmap.Save(stream, jpeg, parameters);
                return stream.ToArray();
            }
        }
    }
}
