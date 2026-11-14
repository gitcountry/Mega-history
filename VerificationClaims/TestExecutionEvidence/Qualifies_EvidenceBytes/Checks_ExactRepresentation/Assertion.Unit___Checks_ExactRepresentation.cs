//◆ Scope: Checks read and decode order, single-snapshot custody, elapsed-first answers and retirement.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation;
using Mega.Tests.TestFacilities.Controls_TestTime;
using Xunit;

namespace Mega.Tests.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation
{
    public sealed class Checks_ExactRepresentationUnitTest
    {
        private static readonly TimeSpan Bound = TimeSpan.FromSeconds(5);
        private static readonly TimeSpan OneTick = TimeSpan.FromTicks(1);
        private static readonly byte[] Sample = Jpeg(64, 40);

        [Fact]
        public void Qualify_DecodesExactlyTheReadSnapshot_ForJpeg()
        {
            using (var root = new OwnedCandidateRoot())
            {
                var clock = new UndeliveredTimerClock();
                var decoder = Decoder();
                byte[] jpeg = Jpeg(64, 40);
                QualificationRequest request = Request(root, "snapshot.jpg", jpeg, clock);
                var framing = new ScriptedJpegFraming();
                var read = new ForwardingCandidateBytes(new CandidateBytes(root.Path, clock));
                QualificationResult result = new RepresentationQualification(read, decoder,
                    framing, clock).QualifyRepresentation(request, CancellationToken.None);
                Assert.Equal(QualificationStatus.Qualified, result.Status);
                Assert.Equal(1, read.Calls);
                Assert.Equal(request.Bounds.MaxBytes, read.LastCeiling);
                Assert.Equal(request.Cut.EntryTimestamp, read.LastCut.EntryTimestamp);
                Assert.Equal(request.Cut.Bound, read.LastCut.Bound);
                Assert.Equal(1, decoder.Decodes);
                Assert.Equal(jpeg, decoder.LastBytes);
                Assert.Equal(1, framing.Calls);
                Assert.Same(framing.LastBytes, decoder.LastBytes);
                Assert.Same(request.Bounds, framing.LastBounds);
                Assert.Equal(request.Cut.EntryTimestamp, decoder.LastCut.EntryTimestamp);
                Assert.Equal(request.Cut.Bound, decoder.LastCut.Bound);
            }
        }

        [Fact]
        public void Qualify_RefusesBeforeReading_WhenTheRequestShapeFails()
        {
            using (var root = new OwnedCandidateRoot())
            {
                var clock = new UndeliveredTimerClock();
                var read = new ForwardingCandidateBytes(new CandidateBytes(root.Path, clock));
                var decoder = Decoder();
                var qualification = new RepresentationQualification(read, decoder, new ScriptedJpegFraming(), clock);
                ContentBinding binding = QualificationSpecimen.BindingOf(Sample);
                string locator = root.Write("shape.jpg", Sample);
                AssertRefused(QualificationRefusal.OverBound, qualification.QualifyRepresentation(Request(locator, clock, binding, null), CancellationToken.None));
                AssertRefused(QualificationRefusal.OverBound, qualification.QualifyRepresentation(Request(locator, clock, binding, new RepresentationBounds(Sample.Length - 1, 0, 0)), CancellationToken.None));
                AssertRefused(QualificationRefusal.BindingMismatch, qualification.QualifyRepresentation(Request(locator, clock, new ContentBinding(Sample.Length, binding.Sha256.ToUpperInvariant()), QualificationSpecimen.Roomy), CancellationToken.None));
                Assert.Equal(0, read.Calls);
                Assert.Equal(0, decoder.Decodes);
            }
        }

        [Fact]
        public void Qualify_AnswersUnavailable_WithoutALocator()
        {
            using (var root = new OwnedCandidateRoot())
            {
                var clock = new UndeliveredTimerClock();
                var read = new ForwardingCandidateBytes(new CandidateBytes(root.Path, clock));
                var request = new QualificationRequest(null, QualificationSpecimen.BindingOf(Sample), QualificationSpecimen.Roomy, Cut(clock));
                AssertAnswer(QualificationStatus.Unavailable, QualificationRefusal.None, new RepresentationQualification(read, Decoder(), new ScriptedJpegFraming(), clock).QualifyRepresentation(request, CancellationToken.None));
                Assert.Equal(0, read.Calls);
            }
        }

        [Fact]
        public void Qualify_DoesNotDecode_WhenTheSnapshotIsRefusedBeforeDecoding()
        {
            using (var root = new OwnedCandidateRoot())
            {
                var clock = new UndeliveredTimerClock();
                var decoder = Decoder();
                var framing = new ScriptedJpegFraming();
                var qualification = new RepresentationQualification(new CandidateBytes(root.Path, clock), decoder, framing, clock);
                byte[] jpeg = Jpeg(64, 40);
                AssertRefused(QualificationRefusal.BindingMismatch, qualification.QualifyRepresentation(Request(root.Write("mismatch.jpg", jpeg), clock, QualificationSpecimen.BindingOf(Jpeg(65, 40)), QualificationSpecimen.Roomy), CancellationToken.None));
                Assert.Equal(0, framing.Calls);
                framing.Answer = new JpegFrameCheck(QualificationRefusal.OverBound, true, 961, 40);
                AssertRefused(QualificationRefusal.OverBound, qualification.QualifyRepresentation(Request(root, "wide.jpg", Jpeg(961, 40), clock), CancellationToken.None));
                Assert.Equal(1, framing.Calls);
                framing.Answer = new JpegFrameCheck(QualificationRefusal.Truncated, false, 0, 0);
                AssertRefused(QualificationRefusal.Truncated, qualification.QualifyRepresentation(Request(root, "short.jpg", ImageSamples.Shortened(jpeg, 1), clock), CancellationToken.None));
                Assert.Equal(2, framing.Calls);
                Assert.Equal(0, decoder.Decodes);
            }
        }

        [Fact]
        public void Qualify_RechecksTheOriginalBudget_AfterSharedFramingBeforeDecode()
        {
            foreach (QualificationRefusal refusal in new[]
                { QualificationRefusal.None, QualificationRefusal.OverBound, QualificationRefusal.Truncated })
            {
                byte[] jpeg = refusal == QualificationRefusal.OverBound ? Jpeg(961, 40) : Jpeg(64, 40);
                if (refusal == QualificationRefusal.Truncated) jpeg = ImageSamples.Shortened(jpeg, 1);
                var facts = new JpegFrameCheck(refusal, refusal != QualificationRefusal.Truncated,
                    refusal == QualificationRefusal.OverBound ? 961 : refusal == QualificationRefusal.None ? 64 : 0,
                    refusal == QualificationRefusal.Truncated ? 0 : 40);
                using (var root = new OwnedCandidateRoot())
                {
                    foreach (bool expire in new[] { false, true })
                    {
                        using (var withdrawal = new CancellationTokenSource())
                        {
                            var clock = new UndeliveredTimerClock();
                            var decoder = Decoder();
                            var framing = new ScriptedJpegFraming
                            {
                                Answer = facts,
                                AfterInspect = () =>
                                {
                                    withdrawal.Cancel();
                                    if (expire) clock.Advance(Bound);
                                }
                            };
                            var qualification = new RepresentationQualification(new CandidateBytes(root.Path, clock), decoder,
                                framing, clock);
                            AssertAnswer(expire ? QualificationStatus.Expired : QualificationStatus.Cancelled,
                                QualificationRefusal.None,
                                qualification.QualifyRepresentation(Request(root, "budget-" + expire + ".jpg", jpeg, clock), withdrawal.Token));
                            Assert.Equal(1, framing.Calls);
                            Assert.Equal(0, decoder.Decodes);
                        }
                    }
                    var twinClock = new UndeliveredTimerClock();
                    var twinDecoder = Decoder();
                    var twinFraming = new ScriptedJpegFraming
                    {
                        Answer = facts,
                        AfterInspect = () => twinClock.Advance(Bound - OneTick)
                    };
                    var twin = new RepresentationQualification(new CandidateBytes(root.Path, twinClock), twinDecoder,
                        twinFraming, twinClock);
                    QualificationResult answer = twin.QualifyRepresentation(
                        Request(root, "budget-twin.jpg", jpeg, twinClock), CancellationToken.None);
                    if (refusal == QualificationRefusal.None) Assert.Equal(QualificationStatus.Qualified, answer.Status);
                    else AssertRefused(refusal, answer);
                    Assert.Equal(1, twinFraming.Calls);
                    Assert.Equal(refusal == QualificationRefusal.None ? 1 : 0, twinDecoder.Decodes);
                }
            }
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use a twin with one less elapsed tick after reading.
        //◇   Because:    It distinguishes the expiry boundary from a general refusal of the candidate.
        [Fact]
        public void Qualify_AnswersExpired_WhenTheCutLapsesExactlyAfterTheRead()
        {
            using (var root = new OwnedCandidateRoot())
            {
                byte[] bytes = Jpeg(64, 40);
                var clock = new UndeliveredTimerClock();
                var read = new ForwardingCandidateBytes(new CandidateBytes(root.Path, clock)) { AfterRead = () => clock.Advance(Bound) };
                var decoder = Decoder();
                AssertAnswer(QualificationStatus.Expired, QualificationRefusal.None, new RepresentationQualification(read, decoder, new ScriptedJpegFraming(), clock).QualifyRepresentation(Request(root, "lapse.jpg", bytes, clock), CancellationToken.None));
                Assert.Equal(0, decoder.Decodes);

                var twinClock = new UndeliveredTimerClock();
                var twinRead = new ForwardingCandidateBytes(new CandidateBytes(root.Path, twinClock)) { AfterRead = () => twinClock.Advance(Bound - OneTick) };
                Assert.Equal(QualificationStatus.Qualified, new RepresentationQualification(twinRead, Decoder(), new ScriptedJpegFraming(), twinClock).QualifyRepresentation(Request(root, "lapse-twin.jpg", bytes, twinClock), CancellationToken.None).Status);
            }
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use a twin with one less elapsed tick after decoding.
        //◇   Because:    It distinguishes the expiry boundary from refusal of the decoder's facts.
        [Fact]
        public void Qualify_AnswersExpired_WhenTheCutLapsesExactlyAfterTheDecode()
        {
            using (var root = new OwnedCandidateRoot())
            {
                byte[] jpeg = Jpeg(64, 40);
                var clock = new UndeliveredTimerClock();
                var decoder = Decoder();
                decoder.AfterDecode = () => clock.Advance(Bound);
                AssertAnswer(QualificationStatus.Expired, QualificationRefusal.None, new RepresentationQualification(new CandidateBytes(root.Path, clock), decoder, new ScriptedJpegFraming(), clock).QualifyRepresentation(Request(root, "decoded.jpg", jpeg, clock), CancellationToken.None));
                Assert.Equal(1, decoder.Decodes);

                var twinClock = new UndeliveredTimerClock();
                var twinDecoder = Decoder();
                twinDecoder.AfterDecode = () => twinClock.Advance(Bound - OneTick);
                Assert.Equal(QualificationStatus.Qualified, new RepresentationQualification(new CandidateBytes(root.Path, twinClock), twinDecoder, new ScriptedJpegFraming(), twinClock).QualifyRepresentation(Request(root, "decoded-twin.jpg", jpeg, twinClock), CancellationToken.None).Status);
            }
        }

        [Fact]
        public void Qualify_AnswersCancelled_WhenWithdrawnAfterAStep_AndExpiredWhenAlsoLapsed()
        {
            using (var root = new OwnedCandidateRoot())
            {
                byte[] jpeg = Jpeg(64, 40);
                using (var afterRead = new CancellationTokenSource())
                {
                    var clock = new UndeliveredTimerClock();
                    var read = new ForwardingCandidateBytes(new CandidateBytes(root.Path, clock)) { AfterRead = () => afterRead.Cancel() };
                    var decoder = Decoder();
                    AssertAnswer(QualificationStatus.Cancelled, QualificationRefusal.None, new RepresentationQualification(read, decoder, new ScriptedJpegFraming(), clock).QualifyRepresentation(Request(root, "withdrawn-read.jpg", jpeg, clock), afterRead.Token));
                    Assert.Equal(0, decoder.Decodes);
                }
                using (var afterDecode = new CancellationTokenSource())
                {
                    var clock = new UndeliveredTimerClock();
                    var decoder = Decoder();
                    decoder.AfterDecode = () => afterDecode.Cancel();
                    AssertAnswer(QualificationStatus.Cancelled, QualificationRefusal.None, new RepresentationQualification(new CandidateBytes(root.Path, clock), decoder, new ScriptedJpegFraming(), clock).QualifyRepresentation(Request(root, "withdrawn-decode.jpg", jpeg, clock), afterDecode.Token));
                }
                using (var both = new CancellationTokenSource())
                {
                    var clock = new UndeliveredTimerClock();
                    var decoder = Decoder();
                    decoder.AfterDecode = () => { both.Cancel(); clock.Advance(Bound); };
                    AssertAnswer(QualificationStatus.Expired, QualificationRefusal.None, new RepresentationQualification(new CandidateBytes(root.Path, clock), decoder, new ScriptedJpegFraming(), clock).QualifyRepresentation(Request(root, "withdrawn-both.jpg", jpeg, clock), both.Token));
                }
            }
        }

        [Fact]
        public void Qualify_KeepsCancellation_OverUnfinished_AndAnswersUnavailableForBusy()
        {
            using (var root = new OwnedCandidateRoot())
            {
                byte[] jpeg = Jpeg(64, 40);
                using (var withdrawn = new CancellationTokenSource())
                {
                    var clock = new UndeliveredTimerClock();
                    var unfinished = new ScriptedDecodedImage(new ImageDecodeFacts(ImageDecodeStatus.Unfinished, 0, 0, null), DecodeRetirement.Owed);
                    unfinished.AfterDecode = () => withdrawn.Cancel();
                    AssertAnswer(QualificationStatus.Cancelled, QualificationRefusal.None, new RepresentationQualification(new CandidateBytes(root.Path, clock), unfinished, new ScriptedJpegFraming(), clock).QualifyRepresentation(Request(root, "unfinished.jpg", jpeg, clock), withdrawn.Token));
                }
                var busyClock = new UndeliveredTimerClock();
                var busy = new ScriptedDecodedImage(new ImageDecodeFacts(ImageDecodeStatus.Busy, 0, 0, null), DecodeRetirement.Owed);
                AssertAnswer(QualificationStatus.Unavailable, QualificationRefusal.None, new RepresentationQualification(new CandidateBytes(root.Path, busyClock), busy, new ScriptedJpegFraming(), busyClock).QualifyRepresentation(Request(root, "busy.jpg", jpeg, busyClock), CancellationToken.None));
            }
        }

        //◆ BoundInference:
        //◆   From:       A scripted decoder answering Unfinished with its own receipt, asked once on an unspent cut and
        //◆               once on a cut that lapses right after the decode, and a read answering Changed, each request
        //◆               presenting a receipt of its own.
        //◆   Warrants:   The decoder is asked with the request's verified binding and presented receipt. The decoder's
        //◆               receipt rides on the Pending answer and on the Expired one, so a spent cut does not lose it.
        //◆               An answer that never reached the decoder carries the presented receipt.
        [Fact]
        public void Qualify_CarriesTheReceiptToPresentNext_OnEachAnswer_IncludingOneWhoseCutLapsedAfterTheDecode()
        {
            using (var root = new OwnedCandidateRoot())
            {
                byte[] jpeg = Jpeg(64, 40);
                var issued = new QualificationReceipt();
                var presented = new QualificationReceipt();
                var clock = new UndeliveredTimerClock();
                var decoder = new ScriptedDecodedImage(new ImageDecodeFacts(ImageDecodeStatus.Unfinished, 0, 0, null, issued), DecodeRetirement.Retired);
                var qualification = new RepresentationQualification(new CandidateBytes(root.Path, clock), decoder, new ScriptedJpegFraming(), clock);
                QualificationRequest request = Presenting(Request(root, "carried.jpg", jpeg, clock), presented);
                QualificationResult pending = qualification.QualifyRepresentation(request, CancellationToken.None);
                AssertAnswer(QualificationStatus.Pending, QualificationRefusal.None, pending);
                Assert.Same(request.Binding, decoder.LastBinding);
                Assert.Same(presented, decoder.LastReceipt);
                Assert.Same(issued, pending.Receipt);
                decoder.AfterDecode = () => clock.Advance(Bound);
                QualificationResult expired = qualification.QualifyRepresentation(Presenting(Request(root, "spent.jpg", jpeg, clock), presented), CancellationToken.None);
                AssertAnswer(QualificationStatus.Expired, QualificationRefusal.None, expired);
                Assert.Same(issued, expired.Receipt);
            }
            var changedClock = new UndeliveredTimerClock();
            var unread = new QualificationReceipt();
            var changed = new ForwardingCandidateBytes(new CandidateRead(CandidateReadStatus.Changed, null, 0));
            QualificationResult carried = new RepresentationQualification(changed, Decoder(), new ScriptedJpegFraming(), changedClock).QualifyRepresentation(new QualificationRequest(QualificationSpecimen.UnreadLocator, QualificationSpecimen.BindingOf(Sample), QualificationSpecimen.Roomy, Cut(changedClock), unread), CancellationToken.None);
            AssertAnswer(QualificationStatus.Unavailable, QualificationRefusal.Changed, carried);
            Assert.Same(unread, carried.Receipt);
        }

        [Fact]
        public void Qualify_CarriesTheReadOutcome_WhenTheReadEstablishedNoBytes()
        {
            var clock = new UndeliveredTimerClock();
            AssertAnswer(QualificationStatus.Unavailable, QualificationRefusal.Changed, Scripted(CandidateReadStatus.Changed, clock));
            AssertAnswer(QualificationStatus.Unavailable, QualificationRefusal.None, Scripted(CandidateReadStatus.Unavailable, clock));
            AssertAnswer(QualificationStatus.Expired, QualificationRefusal.None, Scripted(CandidateReadStatus.Expired, clock));
            AssertRefused(QualificationRefusal.OverBound, Scripted(CandidateReadStatus.OverBound, clock));
        }

        [Fact]
        public void Retire_StopsQualification_AndMapsTheDecoderRetirement()
        {
            using (var root = new OwnedCandidateRoot())
            {
                var clock = new UndeliveredTimerClock();
                var read = new ForwardingCandidateBytes(new CandidateBytes(root.Path, clock));
                var decoder = new ScriptedDecodedImage(Decoded(64, 40), DecodeRetirement.Owed, DecodeRetirement.Retired);
                var qualification = new RepresentationQualification(read, decoder, new ScriptedJpegFraming(), clock);
                MonotonicCut retireCut = new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromSeconds(2));
                Assert.Equal(QualificationRetirement.Owed, qualification.Retire(retireCut, CancellationToken.None));
                Assert.Equal(retireCut.Bound, decoder.LastRetireCut.Bound);
                AssertAnswer(QualificationStatus.Unavailable, QualificationRefusal.None, qualification.QualifyRepresentation(Request(root, "retired.jpg", Jpeg(64, 40), clock), CancellationToken.None));
                Assert.Equal(0, read.Calls);
                Assert.Equal(0, decoder.Decodes);
                Assert.Equal(QualificationRetirement.Retired, qualification.Retire(retireCut, CancellationToken.None));
                Assert.Equal(QualificationRetirement.Retired, qualification.Retire(retireCut, CancellationToken.None));
                var stranded = new ScriptedDecodedImage(Decoded(1, 1), DecodeRetirement.Failed);
                var failed = new RepresentationQualification(read, stranded, new ScriptedJpegFraming(), clock);
                Assert.Equal(QualificationRetirement.Failed, failed.Retire(retireCut, CancellationToken.None));
                Assert.Equal(QualificationRetirement.Failed, failed.Retire(retireCut, CancellationToken.None));
                Assert.Equal(QualificationRetirement.Expired, new RepresentationQualification(read, new ScriptedDecodedImage(Decoded(1, 1), DecodeRetirement.Expired), new ScriptedJpegFraming(), clock).Retire(retireCut, CancellationToken.None));
            }
        }

        [Fact]
        public void Qualify_AnswersUnavailable_WhenRetireLandsBetweenTheReadAndTheDecode()
        {
            using (var root = new OwnedCandidateRoot())
            {
                var clock = new UndeliveredTimerClock();
                var read = new ForwardingCandidateBytes(new CandidateBytes(root.Path, clock));
                var qualification = new RepresentationQualification(read, new DecodedImage(clock), new ScriptedJpegFraming(), clock);
                QualificationRetirement retired = QualificationRetirement.Expired;
                read.AfterRead = () => retired = qualification.Retire(Cut(clock), CancellationToken.None);
                AssertAnswer(QualificationStatus.Unavailable, QualificationRefusal.None, qualification.QualifyRepresentation(Request(root, "between.jpg", Jpeg(64, 40), clock), CancellationToken.None));
                Assert.Equal(1, read.Calls);
                Assert.Equal(QualificationRetirement.Retired, retired);
            }
        }

        //◆ BoundInference:
        //◆   From:       Qualified from the warm call and Unavailable from the next one on the same bytes.
        //◆   Warrants:   The late qualification is refused. Qualified needs measured native facts, so at base this
        //◆               exact call had been accepted after retirement answered.
        //◆   LeavesOpen: Whether native decode work was submitted. A decode with a discarded answer would look the
        //◆               same.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Warm the real decoder, then retire it at the existing after-read seam with a lapsed cut.
        //◇   Because:    Only a started owner makes retirement answer Expired, the one standing that could leave
        //◇               decoder admission open while this qualification is already past its entry check.
        //◆ Duty:
        //◆   Actor:      The case.
        //◆   Do:         Retire on every exit, so a failed discriminator still releases the owner thread and its
        //◆               GDI+ custody.
        [Fact]
        public void Qualify_RefusesTheLateQualification_WhenALapsedRetirementOfTheStartedDecoderLandsAfterTheRead()
        {
            using (var root = new OwnedCandidateRoot())
            {
                var clock = new UndeliveredTimerClock();
                var read = new ForwardingCandidateBytes(new CandidateBytes(root.Path, clock));
                byte[] jpeg = ImageSamples.Jpeg(64, 40);
                var qualification = new RepresentationQualification(read, new DecodedImage(clock), new ScriptedJpegFraming(), clock);
                QualificationRetirement retired = QualificationRetirement.Owed;
                QualificationRetirement settled = QualificationRetirement.Owed;
                try
                {
                    AssertAnswer(QualificationStatus.Qualified, QualificationRefusal.None, Collected(qualification, Request(root, "warm.jpg", jpeg, clock)));
                    int warmed = read.Calls;
                    read.AfterRead = () => retired = qualification.Retire(new MonotonicCut(clock.GetTimestamp(), TimeSpan.Zero), CancellationToken.None);
                    AssertAnswer(QualificationStatus.Unavailable, QualificationRefusal.None, qualification.QualifyRepresentation(Request(root, "lapsed.jpg", jpeg, clock), CancellationToken.None));
                    Assert.Equal(QualificationRetirement.Expired, retired);
                    Assert.Equal(warmed + 1, read.Calls);
                }
                finally
                {
                    read.AfterRead = null;
                    settled = qualification.Retire(Cut(clock), CancellationToken.None);
                }
                Assert.Equal(QualificationRetirement.Retired, settled);
            }
        }

        [Fact]
        public void Qualify_RefusesANullRequest_AsACallerDefect()
        {
            var clock = new UndeliveredTimerClock();
            Assert.Throws<ArgumentNullException>(() => new RepresentationQualification(new CandidateBytes(null, clock), Decoder(), new ScriptedJpegFraming(), clock).QualifyRepresentation(null, CancellationToken.None));
        }

        private static QualificationResult Scripted(CandidateReadStatus status, UndeliveredTimerClock clock)
        {
            var read = new ForwardingCandidateBytes(new CandidateRead(status, null, 0));
            return new RepresentationQualification(read, Decoder(), new ScriptedJpegFraming(), clock).QualifyRepresentation(Request(QualificationSpecimen.UnreadLocator, clock, QualificationSpecimen.BindingOf(Sample), QualificationSpecimen.Roomy), CancellationToken.None);
        }

        private static ScriptedDecodedImage Decoder()
        {
            return new ScriptedDecodedImage(Decoded(64, 40), DecodeRetirement.Retired);
        }

        private static ImageDecodeFacts Decoded(int width, int height)
        {
            return new ImageDecodeFacts(ImageDecodeStatus.Decoded, width, height, "jpeg");
        }

        private static MonotonicCut Cut(TimeProvider clock)
        {
            return new MonotonicCut(clock.GetTimestamp(), Bound);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Write the exact request bytes under the case's root.
        //◇   Because:    The protocol exercises its candidate-reader port over a real file.
        private static QualificationRequest Request(OwnedCandidateRoot root, string name, byte[] bytes, TimeProvider clock)
        {
            return Request(root.Write(name, bytes), clock, QualificationSpecimen.BindingOf(bytes), QualificationSpecimen.Roomy);
        }

        private static QualificationRequest Request(string locator, TimeProvider clock, ContentBinding binding, RepresentationBounds bounds)
        {
            return new QualificationRequest(locator, binding, bounds, Cut(clock));
        }

        //◆ BoundInference:
        //◆   From:       Hand-built SOI, baseline dimensions, one scan byte and EOI.
        //◆   Warrants:   The stimulus supplies framing for cases with a scripted decoder.
        //◆   LeavesOpen: Native decodability.
        private static byte[] Jpeg(int width, int height)
        {
            return QualificationSpecimen.Bytes(
                0xFF, 0xD8,
                0xFF, 0xC0, 0x00, 0x11, 0x08, height >> 8, height & 0xFF, width >> 8, width & 0xFF, 0x03,
                0x01, 0x22, 0x00, 0x02, 0x11, 0x01, 0x03, 0x11, 0x01,
                0xFF, 0xDA, 0x00, 0x0C, 0x03, 0x01, 0x00, 0x02, 0x11, 0x03, 0x11, 0x00, 0x3F, 0x00, 0x55,
                0xFF, 0xD9);
        }

        //◆ Scope:
        //◆   Covers:     The waiting caller this case was written against: the same request is asked again,
        //◆               presenting each answer's receipt, while its decode answers unfinished.
        //◆   Excludes:   Any wait inside the decoder, which answers each call at once.
        private static QualificationResult Collected(RepresentationQualification qualification,
            QualificationRequest request)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            QualificationResult result = qualification.QualifyRepresentation(request, CancellationToken.None);
            while (result != null && result.Status == QualificationStatus.Pending
                && watch.Elapsed < TimeSpan.FromSeconds(30))
            {
                Thread.Sleep(1);
                result = qualification.QualifyRepresentation(Presenting(request, result.Receipt), CancellationToken.None);
            }
            return result;
        }

        private static QualificationRequest Presenting(QualificationRequest request, QualificationReceipt receipt)
        {
            return new QualificationRequest(request.Locator, request.Binding, request.Bounds, request.Cut, receipt);
        }

        private static void AssertRefused(QualificationRefusal refusal, QualificationResult result)
        {
            AssertAnswer(QualificationStatus.Refused, refusal, result);
        }

        private static void AssertAnswer(QualificationStatus status, QualificationRefusal refusal, QualificationResult result)
        {
            Assert.NotNull(result);
            Assert.Equal(status, result.Status);
            Assert.Equal(refusal, result.Refusal);
        }
    }
}
