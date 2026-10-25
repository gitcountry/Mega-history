// ◆ Unit cases for DecodedImage over the real platform decoder: measured facts for real JPEG, PNG and garbage bytes,
//   admission, the held slot (Unfinished, Busy, a discarded late result) and retirement after the decode returned.
using System;
using System.Diagnostics;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation;
using Xunit;

namespace Mega.Tests.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation
{
    // [Constraint] the real decoder with the real system clock: these cases observe the decoder's answers within
    //   their own bounds. They do not claim a native call was in flight at a cut; that a long decode outlasts a 30 ms
    //   cut is the arrangement, and the Unfinished, Busy and Owed answers are the decoder's own.
    public sealed class DecodedImageUnitTest
    {
        private static readonly TimeSpan Ample = TimeSpan.FromSeconds(30);

        // [Constraint] short enough that the 40-megapixel decode outlasts it, long enough that admission, which reads
        //   the clock first, is not lapsed by ordinary scheduling delay.
        private static readonly TimeSpan Short = TimeSpan.FromMilliseconds(30);

        [Fact]
        public void Decode_ReportsMeasuredFacts_ForRealJpegPngAndGarbage()
        {
            var decoder = new DecodedImage(TimeProvider.System);
            try
            {
                ImageDecodeFacts jpeg = decoder.Decode(ImageSamples.Jpeg(64, 40), Cut(Ample), CancellationToken.None);
                Assert.Equal(ImageDecodeStatus.Decoded, jpeg.Status);
                Assert.Equal(64, jpeg.Width);
                Assert.Equal(40, jpeg.Height);
                Assert.Equal("jpeg", jpeg.Format);
                ImageDecodeFacts png = decoder.Decode(ImageSamples.Png(16, 12), Cut(Ample), CancellationToken.None);
                Assert.Equal(ImageDecodeStatus.Decoded, png.Status);
                Assert.Equal(16, png.Width);
                Assert.Equal(12, png.Height);
                Assert.Equal("png", png.Format);
                Assert.Equal(ImageDecodeStatus.Undecodable, decoder.Decode(new byte[] { 0xFF, 0xD8, 0x01, 0x02, 0x03, 0xFF, 0xD9 }, Cut(Ample), CancellationToken.None).Status);
                Assert.Equal(ImageDecodeStatus.Undecodable, decoder.Decode(new byte[0], Cut(Ample), CancellationToken.None).Status);
            }
            finally
            {
                Assert.Equal(DecodeRetirement.Retired, decoder.Retire(Cut(Ample), CancellationToken.None));
            }
        }

        // [Constraint] a decoder never asked to decode retires at once, even under a cut already lapsed; after
        //   retirement no decode starts, and retiring again stays Retired.
        [Fact]
        public void Retire_AnswersRetiredAtOnce_WhenNothingWasDecoded_AndThenRefusesDecodes()
        {
            var decoder = new DecodedImage(TimeProvider.System);
            Assert.Equal(DecodeRetirement.Retired, decoder.Retire(Cut(TimeSpan.Zero), CancellationToken.None));
            Assert.Equal(ImageDecodeStatus.Unavailable, decoder.Decode(ImageSamples.Jpeg(8, 8), Cut(Ample), CancellationToken.None).Status);
            Assert.Equal(DecodeRetirement.Retired, decoder.Retire(Cut(Ample), CancellationToken.None));
        }

        // [Constraint] admission precedes submission: a lapsed cut is Expired and a withdrawn caller Unavailable, and
        //   neither starts the owner thread, so retirement is immediate even under a lapsed cut.
        [Fact]
        public void Decode_SubmitsNothing_WhenTheCutLapsedOrTheCallerWithdrew()
        {
            var decoder = new DecodedImage(TimeProvider.System);
            Assert.Equal(ImageDecodeStatus.Expired, decoder.Decode(ImageSamples.Jpeg(8, 8), Cut(TimeSpan.Zero), CancellationToken.None).Status);
            using (var withdrawn = new CancellationTokenSource())
            {
                withdrawn.Cancel();
                Assert.Equal(ImageDecodeStatus.Unavailable, decoder.Decode(ImageSamples.Jpeg(8, 8), Cut(Ample), withdrawn.Token).Status);
            }
            Assert.Equal(DecodeRetirement.Retired, decoder.Retire(Cut(TimeSpan.Zero), CancellationToken.None));
        }

        // [Constraint] a long decode under a 30 ms cut answers Unfinished and keeps the slot: a second decode is Busy,
        //   retirement within a short cut is Owed, and only after the decode returned and the context was torn down
        //   does a later retirement answer Retired (the healthy Owed then Retired progression).
        [Fact]
        public void Decode_HoldsTheSlotPastItsCut_AndRetirementProgressesFromOwedToRetired()
        {
            byte[] large = ImageSamples.Jpeg(8000, 5000);
            var decoder = new DecodedImage(TimeProvider.System);
            ImageDecodeFacts first = decoder.Decode(large, Cut(Short), CancellationToken.None);
            Assert.Equal(ImageDecodeStatus.Unfinished, first.Status);
            Assert.Equal(ImageDecodeStatus.Busy, decoder.Decode(ImageSamples.Jpeg(8, 8), Cut(Ample), CancellationToken.None).Status);
            Assert.Equal(DecodeRetirement.Owed, decoder.Retire(Cut(Short), CancellationToken.None));
            Assert.Equal(DecodeRetirement.Retired, decoder.Retire(Cut(Ample), CancellationToken.None));
            Assert.Equal(ImageDecodeStatus.Unavailable, decoder.Decode(ImageSamples.Jpeg(8, 8), Cut(Ample), CancellationToken.None).Status);
        }

        // [Constraint] the result of a decode that outlasted its caller is discarded: once it has returned, the slot
        //   frees and the next decode reports its own image's facts, never the earlier one's.
        [Fact]
        public void Decode_DiscardsALateResult_AndFreesTheSlotOnceItReturned()
        {
            byte[] large = ImageSamples.Jpeg(8000, 5000);
            byte[] small = ImageSamples.Jpeg(64, 40);
            var decoder = new DecodedImage(TimeProvider.System);
            try
            {
                Assert.Equal(ImageDecodeStatus.Unfinished, decoder.Decode(large, Cut(Short), CancellationToken.None).Status);
                ImageDecodeFacts next = decoder.Decode(small, Cut(Ample), CancellationToken.None);
                var watch = Stopwatch.StartNew();
                while (next.Status == ImageDecodeStatus.Busy && watch.Elapsed < Ample)
                {
                    Thread.Sleep(20);
                    next = decoder.Decode(small, Cut(Ample), CancellationToken.None);
                }
                Assert.Equal(ImageDecodeStatus.Decoded, next.Status);
                Assert.Equal(64, next.Width);
                Assert.Equal(40, next.Height);
            }
            finally
            {
                Assert.Equal(DecodeRetirement.Retired, decoder.Retire(Cut(Ample), CancellationToken.None));
            }
        }

        // [Constraint] a caller that withdraws while its decode acts gets Unfinished promptly, not after the decode.
        [Fact]
        public void Decode_AnswersUnfinished_WhenTheCallerWithdrawsWhileItActs()
        {
            byte[] large = ImageSamples.Jpeg(8000, 5000);
            var decoder = new DecodedImage(TimeProvider.System);
            try
            {
                using (var withdraw = new CancellationTokenSource())
                {
                    withdraw.CancelAfter(20);
                    Assert.Equal(ImageDecodeStatus.Unfinished, decoder.Decode(large, Cut(Ample), withdraw.Token).Status);
                }
            }
            finally
            {
                Assert.Equal(DecodeRetirement.Retired, decoder.Retire(Cut(Ample), CancellationToken.None));
            }
        }

        private static MonotonicCut Cut(TimeSpan bound)
        {
            return new MonotonicCut(TimeProvider.System.GetTimestamp(), bound);
        }
    }
}
