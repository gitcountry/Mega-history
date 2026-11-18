//◆ Scope: Checks real JPEG and PNG decoding, held-slot custody and decoder retirement.
using System;
using System.Diagnostics;
using System.Runtime.ExceptionServices;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation;
using Xunit;

namespace Mega.Tests.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation
{
    //◆ BoundInference:
    //◆   From:       A calibrated native timing exercise on the current host.
    //◆   Warrants:   The timing cases observe outcomes through the decoder's answers.
    //◆   LeavesOpen: A native call in flight at expiry, a queued-before-start expiry or an unsuccessful native release.
    public sealed class DecodedImageUnitTest
    {
        private static readonly TimeSpan Ample = TimeSpan.FromSeconds(30);

        private static readonly TimeSpan MinimumCut = TimeSpan.FromMilliseconds(15);

        [Fact]
        public void Decode_ReportsMeasuredFacts_ForRealJpegPngAndGarbage()
        {
            var decoder = new DecodedImage(TimeProvider.System);
            try
            {
                ImageDecodeFacts jpeg = Collected(decoder, ImageSamples.Jpeg(64, 40), Cut(Ample), CancellationToken.None);
                Assert.Equal(ImageDecodeStatus.Decoded, jpeg.Status);
                Assert.Equal(64, jpeg.Width);
                Assert.Equal(40, jpeg.Height);
                Assert.Equal("jpeg", jpeg.Format);
                ImageDecodeFacts png = Collected(decoder, ImageSamples.Png(16, 12), Cut(Ample), CancellationToken.None);
                Assert.Equal(ImageDecodeStatus.Decoded, png.Status);
                Assert.Equal(16, png.Width);
                Assert.Equal(12, png.Height);
                Assert.Equal("png", png.Format);
                Assert.Equal(ImageDecodeStatus.Undecodable, Collected(decoder, new byte[] { 0xFF, 0xD8, 0x01, 0x02, 0x03, 0xFF, 0xD9 }, Cut(Ample), CancellationToken.None).Status);
                Assert.Equal(ImageDecodeStatus.Undecodable, Collected(decoder, new byte[0], Cut(Ample), CancellationToken.None).Status);
            }
            finally
            {
                Assert.Equal(DecodeRetirement.Retired, decoder.Retire(Cut(Ample), CancellationToken.None));
            }
        }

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
                    ImageDecodeFacts facts = Collected(decoder, defective[i], Cut(Ample), CancellationToken.None);
                    Assert.True(facts.Status == ImageDecodeStatus.Undecodable, "defect " + i + " answered " + facts.Status);
                }
            }
            finally
            {
                Assert.Equal(DecodeRetirement.Retired, decoder.Retire(Cut(Ample), CancellationToken.None));
            }
        }

        //◆ BoundInference:
        //◆   From:       A JPEG with its start and end markers intact and the latter part of its scan zeroed.
        //◆   Warrants:   GDI+ can report Decoded with dimensions despite damaged scan data.
        //◆   LeavesOpen: Scan integrity.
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
                ImageDecodeFacts facts = Collected(decoder, corrupt, Cut(Ample), CancellationToken.None);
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

        [Fact]
        public void Retire_AnswersRetiredAtOnce_WhenNothingWasDecoded_AndThenRefusesDecodes()
        {
            var decoder = new DecodedImage(TimeProvider.System);
            Assert.Equal(DecodeRetirement.Retired, decoder.Retire(Cut(TimeSpan.Zero), CancellationToken.None));
            Assert.Equal(ImageDecodeStatus.Unavailable, Ask(decoder, ImageSamples.Jpeg(8, 8), Cut(Ample), CancellationToken.None).Status);
            Assert.Equal(DecodeRetirement.Retired, decoder.Retire(Cut(Ample), CancellationToken.None));
        }

        [Fact]
        public void Retire_AnswersExpired_ForAStartedDecoder_WhenItsCutHasLapsed()
        {
            var decoder = new DecodedImage(TimeProvider.System);
            Warmed(decoder, () =>
            {
                Assert.Equal(ImageDecodeStatus.Decoded, Collected(decoder, ImageSamples.Jpeg(8, 8), Cut(Ample), CancellationToken.None).Status);
                Assert.Equal(DecodeRetirement.Expired, decoder.Retire(Cut(TimeSpan.Zero), CancellationToken.None));
            });
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Ask a started decoder to decode again after its retirement observation lapsed.
        //◇   Because:    Expired reports only that this observation could not establish the join. Decoded is the
        //◇               measured answer a still-admitting decoder gives, so it separates closed admission from an
        //◇               observation that merely lapsed.
        //◆ Duty:
        //◆   Actor:      The case.
        //◆   Do:         Retire the warmed decoder on every exit, so a failed discriminator still releases the owner
        //◆               thread and GDI+ custody. Assert that retirement only where no earlier failure is in flight.
        [Fact]
        public void Retire_ClosesAdmission_ForAStartedDecoder_EvenWhenItsOwnCutHasLapsed()
        {
            var decoder = new DecodedImage(TimeProvider.System);
            DecodeRetirement retired = DecodeRetirement.Owed;
            try
            {
                Assert.Equal(ImageDecodeStatus.Decoded, Collected(decoder, ImageSamples.Jpeg(16, 12), Cut(Ample), CancellationToken.None).Status);
                Assert.Equal(DecodeRetirement.Expired, decoder.Retire(Cut(TimeSpan.Zero), CancellationToken.None));
                Assert.Equal(ImageDecodeStatus.Unavailable, Ask(decoder, ImageSamples.Jpeg(8, 8), Cut(Ample), CancellationToken.None).Status);
            }
            finally
            {
                retired = decoder.Retire(Cut(Ample), CancellationToken.None);
            }
            Assert.Equal(DecodeRetirement.Retired, retired);
        }

        //◆ BoundInference:
        //◆   From:       Repeated retirement requests to the same healthy started decoder, before and after an observed
        //◆               join.
        //◆   Warrants:   Each request answers from its own cut and token even when the previous join is established.
        [Fact]
        public void Retire_AnswersEveryCallFromItsOwnBudget_IncludingAfterTheOwnerJoined()
        {
            var decoder = new DecodedImage(TimeProvider.System);
            try
            {
                Assert.Equal(ImageDecodeStatus.Decoded, Collected(decoder, ImageSamples.Jpeg(16, 12), Cut(Ample), CancellationToken.None).Status);
                using (var withdrawn = new CancellationTokenSource())
                {
                    withdrawn.Cancel();
                    Assert.Equal(DecodeRetirement.Owed, decoder.Retire(Cut(Ample), withdrawn.Token));
                }
                Assert.Equal(ImageDecodeStatus.Unavailable, Ask(decoder, ImageSamples.Jpeg(8, 8), Cut(Ample), CancellationToken.None).Status);

                Assert.Equal(DecodeRetirement.Retired, decoder.Retire(Cut(Ample), CancellationToken.None));

                Assert.Equal(DecodeRetirement.Expired, decoder.Retire(Cut(TimeSpan.Zero), CancellationToken.None));
                using (var later = new CancellationTokenSource())
                {
                    later.Cancel();
                    Assert.Equal(DecodeRetirement.Owed, decoder.Retire(Cut(Ample), later.Token));
                }
            }
            finally
            {
                Assert.Equal(DecodeRetirement.Retired, decoder.Retire(Cut(Ample), CancellationToken.None));
            }
        }

        [Fact]
        public void Decode_SubmitsNothing_WhenTheCutLapsedOrTheCallerWithdrew()
        {
            var decoder = new DecodedImage(TimeProvider.System);
            Assert.Equal(ImageDecodeStatus.Expired, Ask(decoder, ImageSamples.Jpeg(8, 8), Cut(TimeSpan.Zero), CancellationToken.None).Status);
            using (var withdrawn = new CancellationTokenSource())
            {
                withdrawn.Cancel();
                Assert.Equal(ImageDecodeStatus.Unavailable, Ask(decoder, ImageSamples.Jpeg(8, 8), Cut(Ample), withdrawn.Token).Status);
            }
            Assert.Equal(DecodeRetirement.Retired, decoder.Retire(Cut(TimeSpan.Zero), CancellationToken.None));
        }

        [Fact]
        public void Decode_HoldsTheSlotPastItsCut_AndRetirementProgressesFromOwedToRetired()
        {
            byte[] stall;
            TimeSpan measured;
            TimeSpan quarter = Calibrated(out stall, out measured);
            var decoder = new DecodedImage(TimeProvider.System);
            Warmed(decoder, () =>
            {
                var watch = Stopwatch.StartNew();
                ImageDecodeFacts first = Ask(decoder, stall, Cut(quarter), CancellationToken.None);
                TimeSpan answered = watch.Elapsed;
                Assert.Equal(ImageDecodeStatus.Unfinished, first.Status);
                Assert.True(answered < measured, "Unfinished came after " + answered.TotalMilliseconds + " ms, not before the " + measured.TotalMilliseconds + " ms decode");
                Assert.Equal(ImageDecodeStatus.Busy, Ask(decoder, ImageSamples.Jpeg(8, 8), Cut(Ample), CancellationToken.None).Status);

                //◆ BoundInference:
                //◆   From:       A retirement request with a cancelled token.
                //◆   Warrants:   Caller withdrawal can produce Owed.
                //◆   LeavesOpen: Whether the earlier decode still held the slot when retirement returned.
                using (var withdrawn = new CancellationTokenSource())
                {
                    withdrawn.Cancel();
                    Assert.Equal(DecodeRetirement.Owed, decoder.Retire(Cut(Ample), withdrawn.Token));
                }
            });
            Assert.Equal(ImageDecodeStatus.Unavailable, Ask(decoder, ImageSamples.Jpeg(8, 8), Cut(Ample), CancellationToken.None).Status);
        }

        //◆ BoundInference:
        //◆   From:       A real JPEG submitted and not collected, other bytes asked until their decode was submitted,
        //◆               which the decoder allows only once the first decode returned, then the first bytes asked once
        //◆               with the first receipt.
        //◆   Warrants:   The native slot freed when the first decode returned, before anyone collected it. The later
        //◆               submission did not drop that result: the first receipt collected it at once.
        [Fact]
        public void Decode_KeepsAFinishedDecodeForItsReceipt_AfterTheFreedSlotTookOtherBytes()
        {
            byte[] first = ImageSamples.Jpeg(64, 40);
            byte[] second = ImageSamples.Jpeg(16, 12);
            var decoder = new DecodedImage(TimeProvider.System);
            try
            {
                ImageDecodeFacts submitted = Ask(decoder, first, Cut(Ample), CancellationToken.None);
                Assert.Equal(ImageDecodeStatus.Unfinished, submitted.Status);
                ImageDecodeFacts next = Ask(decoder, second, Cut(Ample), CancellationToken.None);
                var watch = Stopwatch.StartNew();
                while (next.Status == ImageDecodeStatus.Busy && watch.Elapsed < Ample)
                {
                    Thread.Sleep(1);
                    next = Ask(decoder, second, Cut(Ample), CancellationToken.None);
                }
                Assert.Equal(ImageDecodeStatus.Unfinished, next.Status);
                ImageDecodeFacts kept = Ask(decoder, first, Cut(Ample), CancellationToken.None, submitted.Receipt);
                Assert.Equal(ImageDecodeStatus.Decoded, kept.Status);
                Assert.Equal(64, kept.Width);
                Assert.Equal(40, kept.Height);
                Assert.Equal("jpeg", kept.Format);
                ImageDecodeFacts later = Collected(decoder, second, Cut(Ample), CancellationToken.None, next.Receipt);
                Assert.Equal(ImageDecodeStatus.Decoded, later.Status);
                Assert.Equal(16, later.Width);
                Assert.Equal(12, later.Height);
            }
            finally
            {
                Assert.Equal(DecodeRetirement.Retired, decoder.Retire(Cut(Ample), CancellationToken.None));
            }
        }

        //◆ BoundInference:
        //◆   From:       A real JPEG submitted on a clock that the decoder's owner reads an hour later than the
        //◆               asker does, so the work's own cut has lapsed before it runs, then asked with its receipt until
        //◆               the answer was other than Unfinished on that receipt.
        //◆   Warrants:   The decode whose own cut lapsed kept no result: its receipt was answered as none, and the ask
        //◆               submitted the bytes again under a new receipt rather than receiving Expired as their answer.
        [Fact]
        public void Decode_VoidsTheReceiptOfADecodeWhoseOwnCutLapsed_SoTheNextAskSubmitsAgain()
        {
            byte[] jpeg = ImageSamples.Jpeg(64, 40);
            var clock = new LaterForOtherThreads();
            var decoder = new DecodedImage(clock);
            try
            {
                ImageDecodeFacts submitted = Ask(decoder, jpeg, new MonotonicCut(clock.GetTimestamp(), Ample),
                    CancellationToken.None);
                Assert.Equal(ImageDecodeStatus.Unfinished, submitted.Status);
                ImageDecodeFacts again = submitted;
                var watch = Stopwatch.StartNew();
                while (again.Status == ImageDecodeStatus.Unfinished && ReferenceEquals(again.Receipt, submitted.Receipt)
                    && watch.Elapsed < Ample)
                {
                    Thread.Sleep(1);
                    again = Ask(decoder, jpeg, new MonotonicCut(clock.GetTimestamp(), Ample), CancellationToken.None,
                        submitted.Receipt);
                }
                Assert.Equal(ImageDecodeStatus.Unfinished, again.Status);
                Assert.NotSame(submitted.Receipt, again.Receipt);
            }
            finally
            {
                Assert.Equal(DecodeRetirement.Retired, decoder.Retire(new MonotonicCut(clock.GetTimestamp(), Ample),
                    CancellationToken.None));
            }
        }

        //◆ Scope:
        //◆   Covers:     A clock that every thread but the one that built it reads an hour later and that does not
        //◆               advance, so the decoder's owner finds each submitted cut lapsed while the asker finds it
        //◆               unspent.
        private sealed class LaterForOtherThreads : TimeProvider
        {
            private readonly int _asker = Environment.CurrentManagedThreadId;
            private readonly long _start = TimeProvider.System.GetTimestamp();

            public override long GetTimestamp()
            {
                return Environment.CurrentManagedThreadId == _asker ? _start : _start + TimestampFrequency * 3600;
            }
        }

        //◆ BoundInference:
        //◆   From:       A real JPEG collected with its receipt, then asked with that receipt on a lapsed cut, on a
        //◆               withdrawn token, and on an ample cut.
        //◆   Warrants:   The spent and withdrawn asks answer Expired and Unavailable with the same receipt riding on
        //◆               the answer, and neither consumes it: the ample ask collects the same facts again.
        [Fact]
        public void Decode_CollectsAgainWithTheSameReceipt_AfterAskingItOnASpentOrWithdrawnCut()
        {
            byte[] jpeg = ImageSamples.Jpeg(64, 40);
            var decoder = new DecodedImage(TimeProvider.System);
            try
            {
                ImageDecodeFacts submitted = Ask(decoder, jpeg, Cut(Ample), CancellationToken.None);
                Assert.Equal(ImageDecodeStatus.Decoded, Collected(decoder, jpeg, Cut(Ample), CancellationToken.None,
                    submitted.Receipt).Status);
                ImageDecodeFacts spent = Ask(decoder, jpeg, Cut(TimeSpan.Zero), CancellationToken.None, submitted.Receipt);
                Assert.Equal(ImageDecodeStatus.Expired, spent.Status);
                Assert.Same(submitted.Receipt, spent.Receipt);
                using (var withdrawn = new CancellationTokenSource())
                {
                    withdrawn.Cancel();
                    ImageDecodeFacts left = Ask(decoder, jpeg, Cut(Ample), withdrawn.Token, submitted.Receipt);
                    Assert.Equal(ImageDecodeStatus.Unavailable, left.Status);
                    Assert.Same(submitted.Receipt, left.Receipt);
                }
                ImageDecodeFacts again = Ask(decoder, jpeg, Cut(Ample), CancellationToken.None, submitted.Receipt);
                Assert.Equal(ImageDecodeStatus.Decoded, again.Status);
                Assert.Equal(64, again.Width);
                Assert.Equal(40, again.Height);
            }
            finally
            {
                Assert.Equal(DecodeRetirement.Retired, decoder.Retire(Cut(Ample), CancellationToken.None));
            }
        }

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
                    Assert.Equal(ImageDecodeStatus.Unfinished, Ask(decoder, stall, Cut(Ample), withdraw.Token).Status);
                    Assert.True(watch.Elapsed < measured, "Unfinished came after " + watch.Elapsed.TotalMilliseconds + " ms, not before the " + measured.TotalMilliseconds + " ms decode");
                }
            }
            finally
            {
                Assert.Equal(DecodeRetirement.Retired, decoder.Retire(Cut(Ample), CancellationToken.None));
            }
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Try larger images up to the declared ceiling and use the first adequate warm decode.
        //◇   Because:    The timing cases need a measured margin within a fixed stimulus size limit.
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

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Time one warm decode on a separate decoder.
        //◇   Because:    The measured decode excludes the first call's platform startup.
        private static TimeSpan Calibrate(byte[] stall)
        {
            var probe = new DecodedImage(TimeProvider.System);
            try
            {
                Assert.Equal(ImageDecodeStatus.Decoded, Collected(probe, ImageSamples.Jpeg(8, 8), Cut(Ample), CancellationToken.None).Status);
                var watch = Stopwatch.StartNew();
                Assert.Equal(ImageDecodeStatus.Decoded, Collected(probe, stall, Cut(Ample), CancellationToken.None).Status);
                return watch.Elapsed;
            }
            finally
            {
                Assert.Equal(DecodeRetirement.Retired, probe.Retire(Cut(Ample), CancellationToken.None));
            }
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Submit the calibrated stall image under an ample cut, ask with a copy of the same bytes but
        //◇               no receipt while it acts, collect with its receipt, then ask with the copy and no receipt
        //◇               again.
        //◇   Because:    Only a decode that waits on nothing answers before the measured decode time. Equal bytes
        //◇               without the receipt neither collect nor share the acting decode, and once it returned they
        //◇               submit anew. Mutation: a wait for the owner answers Decoded on the first call.
        [Fact]
        public void Decode_ReturnsOnceSubmitted_AndOnlyItsReceiptCollectsThatDecode()
        {
            byte[] stall;
            TimeSpan measured;
            Calibrated(out stall, out measured);
            var decoder = new DecodedImage(TimeProvider.System);
            try
            {
                var watch = Stopwatch.StartNew();
                ImageDecodeFacts first = Ask(decoder, stall, Cut(Ample), CancellationToken.None);
                TimeSpan answered = watch.Elapsed;
                Assert.Equal(ImageDecodeStatus.Unfinished, first.Status);
                Assert.True(answered < measured, "Unfinished came after " + answered.TotalMilliseconds
                    + " ms, not before the " + measured.TotalMilliseconds + " ms decode");
                Assert.Equal(ImageDecodeStatus.Busy,
                    Ask(decoder, (byte[])stall.Clone(), Cut(Ample), CancellationToken.None).Status);
                ImageDecodeFacts collected = Collected(decoder, (byte[])stall.Clone(), Cut(Ample),
                    CancellationToken.None, first.Receipt);
                Assert.Equal(ImageDecodeStatus.Decoded, collected.Status);
                Assert.Equal("jpeg", collected.Format);
                Assert.True(collected.Width > 0 && collected.Height > 0);
                ImageDecodeFacts anew = Ask(decoder, (byte[])stall.Clone(), Cut(Ample), CancellationToken.None);
                Assert.Equal(ImageDecodeStatus.Unfinished, anew.Status);
                Assert.NotSame(first.Receipt, anew.Receipt);
            }
            finally
            {
                Assert.Equal(DecodeRetirement.Retired, decoder.Retire(Cut(Ample), CancellationToken.None));
            }
        }

        //◆ Scope:
        //◆   Covers:     The waiting caller these cases were written against: the same bytes are asked again under the
        //◆               same cut, presenting each answer's receipt, while the decoder answers Unfinished.
        //◆   Excludes:   Any wait inside the decoder, which answers each call at once.
        private static ImageDecodeFacts Collected(DecodedImage decoder, byte[] bytes, MonotonicCut cut,
            CancellationToken cancellation, QualificationReceipt receipt = null)
        {
            ImageDecodeFacts facts = Ask(decoder, bytes, cut, cancellation, receipt);
            while (facts.Status == ImageDecodeStatus.Unfinished
                && cut.End(TimeProvider.System.GetElapsedTime(cut.EntryTimestamp),
                    cancellation.IsCancellationRequested) == CutEnd.None)
            {
                Thread.Sleep(1);
                facts = Ask(decoder, bytes, cut, cancellation, facts.Receipt);
            }
            return facts;
        }

        //◆ Scope:
        //◆   Covers:     The qualification Protocol's side of the port: these exact bytes with their own verified
        //◆               length and SHA-256.
        private static ImageDecodeFacts Ask(DecodedImage decoder, byte[] bytes, MonotonicCut cut,
            CancellationToken cancellation, QualificationReceipt receipt = null)
        {
            return decoder.Decode(bytes, bytes == null ? null : QualificationSpecimen.BindingOf(bytes), receipt, cut,
                cancellation);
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

        //◆ Duty:
        //◆   Actor:      The case.
        //◆   Do:         Retire the warmed decoder on every exit and observe its actual answer, so a failed
        //◆               discriminator still releases the owner thread and its GDI+ custody. Report a primary
        //◆               failure together with a non-Retired or thrown retirement, never one in place of the other.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Combine the two failures here instead of asserting the retirement in a finally block.
        //◇   Because:    A finally assertion replaces the primary failure with its own, and an assertion after the
        //◇               block is skipped when the body already failed, so an Owed, Expired or Failed cleanup
        //◇               answer would be lost exactly when it matters.
        private static void Warmed(DecodedImage decoder, Action body)
        {
            Exception primary = null;
            try { body(); }
            catch (Exception failure) { primary = failure; }
            string cleanup = null;
            try
            {
                DecodeRetirement retired = decoder.Retire(Cut(Ample), CancellationToken.None);
                if (retired != DecodeRetirement.Retired) cleanup = "the warmed decoder answered " + retired;
            }
            catch (Exception failure)
            { cleanup = "retiring the warmed decoder threw " + failure.GetType().Name + ": " + failure.Message; }
            if (cleanup != null)
            {
                var unconfirmed = new InvalidOperationException(
                    "Owned GDI+ decoder cleanup was not confirmed: " + cleanup);
                if (primary != null)
                    throw new AggregateException("the case failed and its cleanup was not confirmed", primary,
                        unconfirmed);
                throw unconfirmed;
            }
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Rethrow through ExceptionDispatchInfo.
            //◇   Because:    The runner keeps the primary failure's original stack.
            if (primary != null) ExceptionDispatchInfo.Capture(primary).Throw();
        }
    }
}
