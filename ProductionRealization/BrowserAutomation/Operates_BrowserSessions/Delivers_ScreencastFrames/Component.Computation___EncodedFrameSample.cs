//◆ Bounds an encoded screencast sample before any decode, and decodes a selected one.
//◆ Best-known arts: the framework base64 decoder; length arithmetic before allocation.
//◇ Minimal sufficiency: one pure sample owner; no codec of our own, no image library, no decode port.
using System;
using System.Collections.Immutable;

namespace Mega.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames
{
    //◆ The decode is here, not at the provider callback, so a sample the cadence never selects costs no
    //◆  decode and no image copy: ingress decides admission from DecodedByteCountAtMost alone, and the delivery
    //◆  activity decodes exactly the sample it claimed, outside the queue's gate. That call site is a review and test
    //◆  obligation, not something the kind rules can enforce.
    //◆ Cost of one SELECTED sample: two allocations, the framework decoder's array and the immutable copy
    //◆  ImmutableArray.Create makes of it. Nothing here removes the per-message SDK handling, JSON read, base64 text
    //◆  copy or acknowledgement the callback still pays.
    internal static class EncodedFrameSample
    {
        private const char Padding = '=';

        //◆ at most this many bytes `encoded` decodes to, from its length and padding alone: 0 for a missing or
        //◆  empty text, -1 when the length is not a whole number of base64 quads. It is the exact count for canonical
        //◆  text and an upper bound for text bearing the standard whitespace the framework decoder skips, because a
        //◆  skipped quad loses at least three bytes while a misread padding can overstate by at most two. So an
        //◆  admitted sample's actual image is never larger than this bound, and the byte bound is decided before
        //◆  anything is decoded or copied. Character validity is not read here: a well-formed length whose text cannot
        //◆  be decoded is refused at its selection instead.
        internal static long DecodedByteCountAtMost(string encoded)
        {
            if (string.IsNullOrEmpty(encoded)) return 0;
            int length = encoded.Length;
            if (length % 4 != 0) return -1;
            int padding = 0;
            if (encoded[length - 1] == Padding) padding = encoded[length - 2] == Padding ? 2 : 1;
            return (long)(length / 4) * 3 - padding;
        }

        //◆ the sample's bytes and the pixel size read from them. A text of no counted length is not even
        //◆  offered to the decoder; an invalid character, interior padding or an all-padding quad is the decoder's own
        //◆  refusal. Either way the answer is the invalid sample, a missing Image of size 0 x 0, never partial bytes,
        //◆  which ingress refuses as that sample's own loss.
        internal static DecodedFrameSample Decoded(string encoded)
        {
            if (DecodedByteCountAtMost(encoded) <= 0) return Invalid();
            byte[] bytes;
            try
            {
                bytes = Convert.FromBase64String(encoded);
            }
            catch (FormatException)
            {
                return Invalid();
            }
            ImmutableArray<byte> image = ImmutableArray.Create(bytes);
            int frame = StartOfFrame(image);
            if (frame < 0) return new DecodedFrameSample(image, 0, 0);
            return new DecodedFrameSample(image, (image[frame + 7] << 8) | image[frame + 8], (image[frame + 5] << 8) | image[frame + 6]);
        }

        private static DecodedFrameSample Invalid()
        {
            return new DecodedFrameSample(default(ImmutableArray<byte>), 0, 0);
        }

        //◆ the offset of a JPEG's first start-of-frame marker whose size fields are present; -1 when none is
        //◆  found, which is the 0 x 0 pixel size. It qualifies nothing else about the image: no signature, codec or
        //◆  payload check is made or implied here.
        private static int StartOfFrame(ImmutableArray<byte> image)
        {
            if (image.Length < 4 || image[0] != 0xFF || image[1] != 0xD8) return -1;
            int at = 2;
            while (at + 4 <= image.Length)
            {
                if (image[at] != 0xFF)
                {
                    at++;
                    continue;
                }
                byte marker = image[at + 1];
                if (marker == 0xFF)
                {
                    at++;
                    continue;
                }
                if (marker == 0xD8 || marker == 0x01 || marker >= 0xD0 && marker <= 0xD7)
                {
                    at += 2;
                    continue;
                }
                int length = (image[at + 2] << 8) | image[at + 3];
                bool sized = marker >= 0xC0 && marker <= 0xCF && marker != 0xC4 && marker != 0xC8 && marker != 0xCC;
                if (sized && at + 8 < image.Length) return at;
                if (length < 2) return -1;
                at += 2 + length;
            }
            return -1;
        }
    }
}
