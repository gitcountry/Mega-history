//◆ Tests the predecode byte bound, the standard decode grammar and the pixel size read from the decoded bytes.
//◆ Best-known arts: boundary-value testing; equivalence partitioning over the RFC 4648 grammar.
//◇ Minimal sufficiency: the pure sample owner needs no queue, activity or provider to be decided.
using System;
using Mega.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames;
using Xunit;

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames
{
    public sealed class EncodedFrameSampleUnitTest
    {
        //◇ The framework decoder skips the standard whitespace, so a quad of it decodes to nothing: the count a
        //◇ length alone can give is then larger than the actual image, which is why it binds "at most".
        private const string WhitespaceQuad = " \r\n\t";

        [Fact]
        public void DecodedByteCountAtMost_AnswersTheCanonicalCount_AndRefusesAnEmptyOrNonQuadText()
        {
            Assert.Equal(0, EncodedFrameSample.DecodedByteCountAtMost(null));
            Assert.Equal(0, EncodedFrameSample.DecodedByteCountAtMost(""));
            Assert.Equal(-1, EncodedFrameSample.DecodedByteCountAtMost("abc"));
            Assert.Equal(-1, EncodedFrameSample.DecodedByteCountAtMost("YQ=="  + "a"));
            Assert.Equal(1, EncodedFrameSample.DecodedByteCountAtMost("YQ=="));
            Assert.Equal(2, EncodedFrameSample.DecodedByteCountAtMost("YWI="));
            Assert.Equal(3, EncodedFrameSample.DecodedByteCountAtMost("YWJj"));
            Assert.Equal(16, EncodedFrameSample.DecodedByteCountAtMost(FrameSamples.Image(16, 100, 100)));
            Assert.Equal(64, EncodedFrameSample.DecodedByteCountAtMost(FrameSamples.Image(64, 640, 480)));
        }

        //◇ The bound may only overstate, never understate: a skipped whitespace quad loses three bytes while a
        //◇ padding misread can add at most two, so an admitted sample's image never exceeds the bound that admitted
        //◇ it.
        [Fact]
        public void DecodedByteCountAtMost_BindsAboveTheActualSize_ForAWhitespaceBearingQuadLengthText()
        {
            string canonical = FrameSamples.Image(16, 100, 100);
            string spaced = canonical + WhitespaceQuad;
            Assert.Equal(0, spaced.Length % 4);
            Assert.Equal(21, EncodedFrameSample.DecodedByteCountAtMost(spaced));
            Assert.Equal(16, EncodedFrameSample.Decoded(spaced).Image.Length);
        }

        [Fact]
        public void Decoded_AnswersTheImageAndThePixelSizeItsOwnBytesDeclare()
        {
            DecodedFrameSample small = EncodedFrameSample.Decoded(FrameSamples.Image(16, 100, 100));
            Assert.True(small.Image.Length == 16 && small.Width == 100 && small.Height == 100, "16 bytes, 100 x 100");
            Assert.True(small.Image[0] == 0xFF && small.Image[1] == 0xD8, "the sample's own first bytes");
            DecodedFrameSample large = EncodedFrameSample.Decoded(FrameSamples.Image(64, 640, 480));
            Assert.True(large.Image.Length == 64 && large.Width == 640 && large.Height == 480, "64 bytes, 640 x 480");
        }

        [Fact]
        public void Decoded_AcceptsTheStandardWhitespaceGrammar_AndKeepsThatImagesPixelSize()
        {
            DecodedFrameSample spaced = EncodedFrameSample.Decoded(WhitespaceQuad + FrameSamples.Image(16, 320, 240));
            Assert.True(spaced.Image.Length == 16 && spaced.Width == 320 && spaced.Height == 240, "the whitespace-bearing sample");
        }

        //◇ Each of these passes the length gate and is refused by the decoder itself, so the refusal grammar is
        //◇ the framework's and not a second grammar of ours.
        [Fact]
        public void Decoded_AnswersTheInvalidSample_ForAnInvalidCharacterInteriorPaddingOrAllPadding()
        {
            foreach (string refused in new[] { "!!!!", "QQ==QQ==", "====" })
            {
                Assert.True(EncodedFrameSample.DecodedByteCountAtMost(refused) > 0, "the length gate admits " + refused);
                DecodedFrameSample sample = EncodedFrameSample.Decoded(refused);
                Assert.True(sample.Image.IsDefault && sample.Width == 0 && sample.Height == 0, "the invalid sample for " + refused);
            }
        }

        //◆ Proof limit: the answer, not the absence of the call, is observable here; that an unselected sample is
        //◆  never decoded at all is the queue's and the activity's obligation.
        [Fact]
        public void Decoded_AnswersTheInvalidSample_ForAnEmptyOrNonQuadTextWithoutPartialBytes()
        {
            foreach (string refused in new[] { null, "", "abc" })
            {
                DecodedFrameSample sample = EncodedFrameSample.Decoded(refused);
                Assert.True(sample.Image.IsDefault && sample.Width == 0 && sample.Height == 0, "the invalid sample for an uncounted text");
            }
        }

        //◇ A frame marker whose size fields are cut off, and bytes with no marker at all, must not be read as a
        //◇ pixel size; the image itself is still the sample's own bytes.
        [Fact]
        public void Decoded_AnswersNoPixelSize_WhenNoCompleteStartOfFrameMarkerIsPresent()
        {
            DecodedFrameSample unmarked = EncodedFrameSample.Decoded(FrameSamples.Image(8, 100, 100));
            Assert.True(unmarked.Image.Length == 8 && unmarked.Width == 0 && unmarked.Height == 0, "no marker");
            string truncated = Convert.ToBase64String(new byte[] { 0xFF, 0xD8, 0xFF, 0xC0, 0x00, 0x11, 0x08, 0x01, 0x2C, 0x01 });
            DecodedFrameSample cut = EncodedFrameSample.Decoded(truncated);
            Assert.True(cut.Image.Length == 10 && cut.Width == 0 && cut.Height == 0, "a marker without its size fields");
        }
    }
}
