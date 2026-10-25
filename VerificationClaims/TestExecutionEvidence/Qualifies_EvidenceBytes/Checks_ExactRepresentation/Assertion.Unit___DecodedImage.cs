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
    // [Constraint] the real decoder with the real system clock. The held-slot cases use calibrated timing: each
    //   measures one warm decode of the stall image with its own stopwatch, gives the decoder a cut of a quarter of
    //   that, and grows the stall image (StallSizes) until that quarter reaches MinimumCut, failing loudly at the
    //   ceiling instead of passing vacuously. They do not claim a native call was in flight at a cut; the
    //   Unfinished, Busy and Owed answers are the decoder's own.
    public sealed class DecodedImageUnitTest
    {
        private static readonly TimeSpan Ample = TimeSpan.FromSeconds(30);

        // [Constraint] the smallest cut the arrangement accepts: well above the scheduling delay between stamping a
        //   cut and the decoder's admission reading.
        private static readonly TimeSpan MinimumCut = TimeSpan.FromMilliseconds(15);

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

        // [Constraint] defects of the image data itself (garbage, empty bytes, a header cut short, a wrong signature,
        //   a frame header of width 0) are Undecodable through DecoderFailure's data-defect status.
        [Fact]
        public void Decode_AnswersUndecodable_ForDefectiveImageData()
        {
            byte[] jpeg = ImageSamples.Jpeg(64, 40);
            byte[] cutHeader = new byte[20];
            Array.Copy(jpeg, cutHeader, cutHeader.Length);
            byte[] wrongSignature = (byte[])jpeg.Clone();
            wrongSignature[0] = 0x00;
            wrongSignature[1] = 0x00;
            byte[] zeroWidth = (byte[])jpeg.Clone();
            int frame = LastMarker(jpeg, 0xC0);
            zeroWidth[frame + 7] = 0;
            zeroWidth[frame + 8] = 0;
            byte[][] defective = { new byte[] { 0xFF, 0xD8, 0x01, 0x02, 0x03, 0xFF, 0xD9 }, new byte[0], cutHeader, wrongSignature, zeroWidth };
            var decoder = new DecodedImage(TimeProvider.System);
            try
            {
                for (int i = 0; i < defective.Length; i++)
                {
                    ImageDecodeFacts facts = decoder.Decode(defective[i], Cut(Ample), CancellationToken.None);
                    Assert.True(facts.Status == ImageDecodeStatus.Undecodable, "defect " + i + " answered " + facts.Status);
                }
            }
            finally
            {
                Assert.Equal(DecodeRetirement.Retired, decoder.Retire(Cut(Ample), CancellationToken.None));
            }
        }

        // [Constraint] the platform limit DecodedImage's Constraint states: with SOI and EOI intact, a JPEG whose
        //   second half of entropy data is zeroed still answers Decoded with its dimensions, so decoding establishes
        //   format and size only and integrity rests on JpegFacts' frame and the producer digest.
        [Fact]
        public void Decode_AnswersDecoded_ForCorruptScanDataInsideAnIntactFrame()
        {
            byte[] jpeg = ImageSamples.Jpeg(640, 400);
            int scan = LastMarker(jpeg, 0xDA);
            byte[] corrupt = (byte[])jpeg.Clone();
            for (int i = scan + (jpeg.Length - scan) / 2; i < jpeg.Length - 2; i++) corrupt[i] = 0;
            var decoder = new DecodedImage(TimeProvider.System);
            try
            {
                ImageDecodeFacts facts = decoder.Decode(corrupt, Cut(Ample), CancellationToken.None);
                Assert.Equal(ImageDecodeStatus.Decoded, facts.Status);
                Assert.Equal(640, facts.Width);
                Assert.Equal(400, facts.Height);
                Assert.Equal("jpeg", facts.Format);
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

        // [Constraint] a started decoder retired under a cut already lapsed establishes nothing (Expired), never
        //   Retired; a later retirement with time waits for the teardown and answers Retired.
        [Fact]
        public void Retire_AnswersExpired_ForAStartedDecoder_WhenItsCutHasLapsed()
        {
            var decoder = new DecodedImage(TimeProvider.System);
            Assert.Equal(ImageDecodeStatus.Decoded, decoder.Decode(ImageSamples.Jpeg(8, 8), Cut(Ample), CancellationToken.None).Status);
            Assert.Equal(DecodeRetirement.Expired, decoder.Retire(Cut(TimeSpan.Zero), CancellationToken.None));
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

        // [Constraint] a decode under a calibrated short cut answers Unfinished well before the decode could end and
        //   keeps the slot: a second decode is Busy, retirement within the short cut is Owed, and only after the
        //   decode returned and the context was torn down does a later retirement answer Retired.
        [Fact]
        public void Decode_HoldsTheSlotPastItsCut_AndRetirementProgressesFromOwedToRetired()
        {
            byte[] stall;
            TimeSpan measured;
            TimeSpan quarter = Calibrated(out stall, out measured);
            var decoder = new DecodedImage(TimeProvider.System);
            var watch = Stopwatch.StartNew();
            ImageDecodeFacts first = decoder.Decode(stall, Cut(quarter), CancellationToken.None);
            TimeSpan answered = watch.Elapsed;
            Assert.Equal(ImageDecodeStatus.Unfinished, first.Status);
            Assert.True(answered < measured, "Unfinished came after " + answered.TotalMilliseconds + " ms, not before the " + measured.TotalMilliseconds + " ms decode");
            Assert.Equal(ImageDecodeStatus.Busy, decoder.Decode(ImageSamples.Jpeg(8, 8), Cut(Ample), CancellationToken.None).Status);
            Assert.Equal(DecodeRetirement.Owed, decoder.Retire(Cut(quarter), CancellationToken.None));
            Assert.Equal(DecodeRetirement.Retired, decoder.Retire(Cut(Ample), CancellationToken.None));
            Assert.Equal(ImageDecodeStatus.Unavailable, decoder.Decode(ImageSamples.Jpeg(8, 8), Cut(Ample), CancellationToken.None).Status);
        }

        // [Constraint] the result of a decode that outlasted its caller is discarded: once it has returned, the slot
        //   frees and the next decode reports its own image's facts, never the earlier one's.
        [Fact]
        public void Decode_DiscardsALateResult_AndFreesTheSlotOnceItReturned()
        {
            byte[] stall;
            TimeSpan measured;
            TimeSpan quarter = Calibrated(out stall, out measured);
            byte[] small = ImageSamples.Jpeg(64, 40);
            var decoder = new DecodedImage(TimeProvider.System);
            try
            {
                Assert.Equal(ImageDecodeStatus.Unfinished, decoder.Decode(stall, Cut(quarter), CancellationToken.None).Status);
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

        // [Constraint] a caller that withdraws while its decode acts gets Unfinished promptly, before the decode ends.
        [Fact]
        public void Decode_AnswersUnfinished_WhenTheCallerWithdrawsWhileItActs()
        {
            byte[] stall;
            TimeSpan measured;
            TimeSpan quarter = Calibrated(out stall, out measured);
            var decoder = new DecodedImage(TimeProvider.System);
            try
            {
                using (var withdraw = new CancellationTokenSource())
                {
                    var watch = Stopwatch.StartNew();
                    withdraw.CancelAfter(quarter);
                    Assert.Equal(ImageDecodeStatus.Unfinished, decoder.Decode(stall, Cut(Ample), withdraw.Token).Status);
                    Assert.True(watch.Elapsed < measured, "Unfinished came after " + watch.Elapsed.TotalMilliseconds + " ms, not before the " + measured.TotalMilliseconds + " ms decode");
                }
            }
            finally
            {
                Assert.Equal(DecodeRetirement.Retired, decoder.Retire(Cut(Ample), CancellationToken.None));
            }
        }

        // [Constraint] the stall image grows with the host: 40, 64 and then 92 megapixels, the last being the stated
        //   ceiling (about 370 MB of decoded pixels). The first size whose quarter decode time reaches MinimumCut is
        //   used; a host that decodes even the ceiling faster fails loudly instead of passing vacuously.
        private static readonly int[][] StallSizes = { new[] { 8000, 5000 }, new[] { 10000, 6400 }, new[] { 12000, 7680 } };

        private static TimeSpan Calibrated(out byte[] stall, out TimeSpan measured)
        {
            stall = null;
            measured = TimeSpan.Zero;
            foreach (int[] size in StallSizes)
            {
                stall = ImageSamples.Jpeg(size[0], size[1]);
                measured = Calibrate(stall);
                TimeSpan quarter = TimeSpan.FromTicks(measured.Ticks / 4);
                if (quarter >= MinimumCut) return quarter;
            }
            Assert.True(false, "the ceiling stall image decodes in " + measured.TotalMilliseconds + " ms on this host; a quarter is below " + MinimumCut.TotalMilliseconds + " ms, so the held-slot margin cannot be established");
            return TimeSpan.Zero;
        }

        // [Constraint] the stopwatch time of one warm decode of the stall image on a separate decoder (its first
        //   decode starts the platform decoder and is not measured); that decoder is retired before returning.
        private static TimeSpan Calibrate(byte[] stall)
        {
            var probe = new DecodedImage(TimeProvider.System);
            try
            {
                Assert.Equal(ImageDecodeStatus.Decoded, probe.Decode(ImageSamples.Jpeg(8, 8), Cut(Ample), CancellationToken.None).Status);
                var watch = Stopwatch.StartNew();
                Assert.Equal(ImageDecodeStatus.Decoded, probe.Decode(stall, Cut(Ample), CancellationToken.None).Status);
                return watch.Elapsed;
            }
            finally
            {
                Assert.Equal(DecodeRetirement.Retired, probe.Retire(Cut(Ample), CancellationToken.None));
            }
        }

        private static int LastMarker(byte[] bytes, int marker)
        {
            for (int i = bytes.Length - 2; i >= 0; i--)
            {
                if (bytes[i] == 0xFF && bytes[i + 1] == marker) return i;
            }
            throw new InvalidOperationException("marker not found");
        }

        private static MonotonicCut Cut(TimeSpan bound)
        {
            return new MonotonicCut(TimeProvider.System.GetTimestamp(), bound);
        }
    }
}
