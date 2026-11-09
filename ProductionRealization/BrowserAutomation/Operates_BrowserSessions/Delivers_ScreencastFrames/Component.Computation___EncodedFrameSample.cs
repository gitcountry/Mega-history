//◆ Scope: Bound encoded screencast samples before decoding the selected one.
//◆ Best-known arts: the framework base64 decoder; length arithmetic before allocation.
//◇ Minimal sufficiency: one pure sample owner; no codec of our own, no image library, no decode port.
using System;
using System.Collections.Immutable;

namespace Mega.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames
{
    //◇ JustifyNonobviousChoice:
    //◇   Choice:     Decode only after the cadence selects a candidate.
    //◇   Because:    Ingress uses the upper bound. Delivery decodes outside the queue gate, saving the decoder
    //◇               allocation and immutable image copy for every unselected sample. SDK handling, JSON, text copy and
    //◇               acknowledgement still occur per message.
    internal static class EncodedFrameSample
    {
        private const char Padding = '=';

        //◆ BoundInference:
        //◆   From:       DecodedByteCountAtMost
        //◆   Warrants:   Zero for missing or empty text, minus one for ragged quads, exact for canonical base64 and
        //◆               otherwise an upper bound.
        //◆   LeavesOpen: Whether the characters can be decoded.
        //◇ CiteReliedOnFact:
        //◇   Source:     Framework base64 decoder
        //◇   Fact:       Whitespace can reduce decoded length. The bound includes skipped characters and discounts at
        //◇               most two bytes for trailing padding.
        internal static long DecodedByteCountAtMost(string encoded)
        {
            if (string.IsNullOrEmpty(encoded)) return 0;
            int length = encoded.Length;
            if (length % 4 != 0) return -1;
            int padding = 0;
            if (encoded[length - 1] == Padding) padding = encoded[length - 2] == Padding ? 2 : 1;
            return (long)(length / 4) * 3 - padding;
        }

        //◆ BoundInference:
        //◆   From:       Invalid sample
        //◆   Warrants:   Missing image and 0 × 0, whether length was refused before decode or the framework rejected
        //◆               the text. No partial bytes are returned. Ingress counts the selected refusal as its loss.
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

        //◆ BoundInference:
        //◆   From:       Start-of-frame marker offset
        //◆   Warrants:   First start-of-frame marker with present size fields. No marker yields minus one and 0 × 0.
        //◆               This header probe supplies no full JPEG, codec or payload qualification.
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
