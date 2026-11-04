//◆ Checks read/decode order, one snapshot, elapsed-first answers and retirement.
//◆ Best-known arts: controlled-time protocol tests; real reader where named.
//◇ Minimal sufficiency: scripted decoder facts do not establish native decode behavior.
using System;
using System.Collections.Immutable;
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
        private static readonly byte[] Sample = MediaFoundationMp4.OneFrame();

        [Fact]
        public void Qualify_Qualifies_TheRealMp4WithoutDecoding()
        {
            var clock = new UndeliveredTimerClock();
            var decoder = Decoder();
            byte[] mp4 = MediaFoundationMp4.OneFrame();
            var framing = new ScriptedJpegFraming();
            var read = new ForwardingCandidateBytes(new CandidateBytes(null, clock));
            QualificationRequest request = Request(RepresentationKind.Mp4, mp4, clock);
            QualificationResult result = new RepresentationQualification(read, decoder, framing, clock)
                .QualifyRepresentation(request, CancellationToken.None);
            Assert.Equal(QualificationStatus.Qualified, result.Status);
            Assert.Equal(960, result.Qualified.Width);
            Assert.Equal(1, read.Calls);
            Assert.Equal(request.Bounds.MaxBytes, read.LastCeiling);
            Assert.Equal(request.Cut.EntryTimestamp, read.LastCut.EntryTimestamp);
            Assert.Equal(request.Cut.Bound, read.LastCut.Bound);
            Assert.Equal(0, framing.Calls);
            Assert.Equal(0, decoder.Decodes);
        }

        [Fact]
        public void Qualify_DecodesExactlyTheReadSnapshot_ForJpeg()
        {
            var clock = new UndeliveredTimerClock();
            var decoder = Decoder();
            byte[] jpeg = Jpeg(64, 40);
            QualificationRequest request = Request(RepresentationKind.Jpeg, jpeg, clock);
            var framing = new ScriptedJpegFraming();
            QualificationResult result = new RepresentationQualification(new CandidateBytes(null, clock), decoder,
                framing, clock).QualifyRepresentation(request, CancellationToken.None);
            Assert.Equal(QualificationStatus.Qualified, result.Status);
            Assert.Equal(64, result.Qualified.Width);
            Assert.Equal(40, result.Qualified.Height);
            Assert.Equal(1, decoder.Decodes);
            Assert.Equal(jpeg, decoder.LastBytes);
            Assert.Equal(1, framing.Calls);
            Assert.Same(framing.LastBytes, decoder.LastBytes);
            Assert.Same(request.Bounds, framing.LastBounds);
            Assert.Equal(request.Cut.EntryTimestamp, decoder.LastCut.EntryTimestamp);
            Assert.Equal(request.Cut.Bound, decoder.LastCut.Bound);
        }

        [Fact]
        public void Qualify_RefusesBeforeReading_WhenTheRequestShapeFails()
        {
            var clock = new UndeliveredTimerClock();
            var read = new ForwardingCandidateBytes(new CandidateBytes(null, clock));
            var decoder = Decoder();
            var qualification = new RepresentationQualification(read, decoder, new ScriptedJpegFraming(), clock);
            ContentBinding binding = QualificationSpecimen.BindingOf(Sample);
            AssertRefused(QualificationRefusal.UnsupportedRule, qualification.QualifyRepresentation(Request(RepresentationKind.Mp4, Sample, clock, "1", "mp4-mega-encoder-layout", binding, QualificationSpecimen.Roomy), CancellationToken.None));
            AssertRefused(QualificationRefusal.UnsupportedRule, qualification.QualifyRepresentation(Request((RepresentationKind)9, Sample, clock, "1", "mp4-mega-encoder-layout-v1", binding, QualificationSpecimen.Roomy), CancellationToken.None));
            AssertRefused(QualificationRefusal.OverBound, qualification.QualifyRepresentation(Request(RepresentationKind.Mp4, Sample, clock, "1", "mp4-mega-encoder-layout-v1", binding, null), CancellationToken.None));
            AssertRefused(QualificationRefusal.OverBound, qualification.QualifyRepresentation(Request(RepresentationKind.Mp4, Sample, clock, "1", "mp4-mega-encoder-layout-v1", binding, new RepresentationBounds(Sample.Length - 1, 0, 0)), CancellationToken.None));
            AssertRefused(QualificationRefusal.BindingMismatch, qualification.QualifyRepresentation(Request(RepresentationKind.Mp4, Sample, clock, "1", "mp4-mega-encoder-layout-v1", new ContentBinding(Sample.Length, binding.Sha256.ToUpperInvariant()), QualificationSpecimen.Roomy), CancellationToken.None));
            Assert.Equal(0, read.Calls);
            Assert.Equal(0, decoder.Decodes);
        }

        [Fact]
        public void Qualify_AnswersUnavailable_WithoutASource()
        {
            var clock = new UndeliveredTimerClock();
            var read = new ForwardingCandidateBytes(new CandidateBytes(null, clock));
            var request = new QualificationRequest(null, RepresentationKind.Mp4, "1", "mp4-mega-encoder-layout-v1", QualificationSpecimen.BindingOf(Sample), QualificationSpecimen.Roomy, Cut(clock));
            AssertAnswer(QualificationStatus.Unavailable, QualificationRefusal.None, new RepresentationQualification(read, Decoder(), new ScriptedJpegFraming(), clock).QualifyRepresentation(request, CancellationToken.None));
            Assert.Equal(0, read.Calls);
        }

        [Fact]
        public void Qualify_DoesNotDecode_WhenTheSnapshotIsRefusedBeforeDecoding()
        {
            var clock = new UndeliveredTimerClock();
            var decoder = Decoder();
            var framing = new ScriptedJpegFraming();
            var qualification = new RepresentationQualification(new CandidateBytes(null, clock), decoder, framing, clock);
            byte[] jpeg = Jpeg(64, 40);
            AssertRefused(QualificationRefusal.BindingMismatch, qualification.QualifyRepresentation(Request(RepresentationKind.Jpeg, jpeg, clock, "1", "jpeg-decoded-facts-v1", QualificationSpecimen.BindingOf(Sample), QualificationSpecimen.Roomy), CancellationToken.None));
            Assert.Equal(0, framing.Calls);
            framing.Answer = new JpegFrameCheck(QualificationRefusal.OverBound, true, 961, 40);
            AssertRefused(QualificationRefusal.OverBound, qualification.QualifyRepresentation(Request(RepresentationKind.Jpeg, Jpeg(961, 40), clock), CancellationToken.None));
            Assert.Equal(1, framing.Calls);
            framing.Answer = new JpegFrameCheck(QualificationRefusal.Truncated, false, 0, 0);
            AssertRefused(QualificationRefusal.Truncated, qualification.QualifyRepresentation(Request(RepresentationKind.Jpeg, ImageSamples.Shortened(jpeg, 1), clock), CancellationToken.None));
            Assert.Equal(2, framing.Calls);
            Assert.Equal(0, decoder.Decodes);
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
                        var qualification = new RepresentationQualification(new CandidateBytes(null, clock), decoder,
                            framing, clock);
                        AssertAnswer(expire ? QualificationStatus.Expired : QualificationStatus.Cancelled,
                            QualificationRefusal.None,
                            qualification.QualifyRepresentation(Request(RepresentationKind.Jpeg, jpeg, clock), withdrawal.Token));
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
                var twin = new RepresentationQualification(new CandidateBytes(null, twinClock), twinDecoder,
                    twinFraming, twinClock);
                QualificationResult answer = twin.QualifyRepresentation(
                    Request(RepresentationKind.Jpeg, jpeg, twinClock), CancellationToken.None);
                if (refusal == QualificationRefusal.None) Assert.Equal(QualificationStatus.Qualified, answer.Status);
                else AssertRefused(refusal, answer);
                Assert.Equal(1, twinFraming.Calls);
                Assert.Equal(refusal == QualificationRefusal.None ? 1 : 0, twinDecoder.Decodes);
            }
        }

        //◇ one tick less is the exactly sufficient twin.
        [Fact]
        public void Qualify_AnswersExpired_WhenTheCutLapsesExactlyAfterTheRead()
        {
            foreach (RepresentationKind kind in new[] { RepresentationKind.Mp4, RepresentationKind.Jpeg })
            {
                byte[] bytes = kind == RepresentationKind.Jpeg ? Jpeg(64, 40) : Sample;
                var clock = new UndeliveredTimerClock();
                var read = new ForwardingCandidateBytes(new CandidateBytes(null, clock)) { AfterRead = () => clock.Advance(Bound) };
                var decoder = Decoder();
                AssertAnswer(QualificationStatus.Expired, QualificationRefusal.None, new RepresentationQualification(read, decoder, new ScriptedJpegFraming(), clock).QualifyRepresentation(Request(kind, bytes, clock), CancellationToken.None));
                Assert.Equal(0, decoder.Decodes);

                var twinClock = new UndeliveredTimerClock();
                var twinRead = new ForwardingCandidateBytes(new CandidateBytes(null, twinClock)) { AfterRead = () => twinClock.Advance(Bound - OneTick) };
                Assert.Equal(QualificationStatus.Qualified, new RepresentationQualification(twinRead, Decoder(), new ScriptedJpegFraming(), twinClock).QualifyRepresentation(Request(kind, bytes, twinClock), CancellationToken.None).Status);
            }
        }

        //◇ one tick less qualifies.
        [Fact]
        public void Qualify_AnswersExpired_WhenTheCutLapsesExactlyAfterTheDecode()
        {
            byte[] jpeg = Jpeg(64, 40);
            var clock = new UndeliveredTimerClock();
            var decoder = Decoder();
            decoder.AfterDecode = () => clock.Advance(Bound);
            AssertAnswer(QualificationStatus.Expired, QualificationRefusal.None, new RepresentationQualification(new CandidateBytes(null, clock), decoder, new ScriptedJpegFraming(), clock).QualifyRepresentation(Request(RepresentationKind.Jpeg, jpeg, clock), CancellationToken.None));
            Assert.Equal(1, decoder.Decodes);

            var twinClock = new UndeliveredTimerClock();
            var twinDecoder = Decoder();
            twinDecoder.AfterDecode = () => twinClock.Advance(Bound - OneTick);
            Assert.Equal(QualificationStatus.Qualified, new RepresentationQualification(new CandidateBytes(null, twinClock), twinDecoder, new ScriptedJpegFraming(), twinClock).QualifyRepresentation(Request(RepresentationKind.Jpeg, jpeg, twinClock), CancellationToken.None).Status);
        }

        [Fact]
        public void Qualify_AnswersCancelled_WhenWithdrawnAfterAStep_AndExpiredWhenAlsoLapsed()
        {
            byte[] jpeg = Jpeg(64, 40);
            using (var afterRead = new CancellationTokenSource())
            {
                var clock = new UndeliveredTimerClock();
                var read = new ForwardingCandidateBytes(new CandidateBytes(null, clock)) { AfterRead = () => afterRead.Cancel() };
                var decoder = Decoder();
                AssertAnswer(QualificationStatus.Cancelled, QualificationRefusal.None, new RepresentationQualification(read, decoder, new ScriptedJpegFraming(), clock).QualifyRepresentation(Request(RepresentationKind.Jpeg, jpeg, clock), afterRead.Token));
                Assert.Equal(0, decoder.Decodes);
            }
            using (var afterDecode = new CancellationTokenSource())
            {
                var clock = new UndeliveredTimerClock();
                var decoder = Decoder();
                decoder.AfterDecode = () => afterDecode.Cancel();
                AssertAnswer(QualificationStatus.Cancelled, QualificationRefusal.None, new RepresentationQualification(new CandidateBytes(null, clock), decoder, new ScriptedJpegFraming(), clock).QualifyRepresentation(Request(RepresentationKind.Jpeg, jpeg, clock), afterDecode.Token));
            }
            using (var both = new CancellationTokenSource())
            {
                var clock = new UndeliveredTimerClock();
                var decoder = Decoder();
                decoder.AfterDecode = () => { both.Cancel(); clock.Advance(Bound); };
                AssertAnswer(QualificationStatus.Expired, QualificationRefusal.None, new RepresentationQualification(new CandidateBytes(null, clock), decoder, new ScriptedJpegFraming(), clock).QualifyRepresentation(Request(RepresentationKind.Jpeg, jpeg, clock), both.Token));
            }
        }

        [Fact]
        public void Qualify_KeepsCancellation_OverUnfinished_AndAnswersUnavailableForBusy()
        {
            byte[] jpeg = Jpeg(64, 40);
            using (var withdrawn = new CancellationTokenSource())
            {
                var clock = new UndeliveredTimerClock();
                var unfinished = new ScriptedDecodedImage(new ImageDecodeFacts(ImageDecodeStatus.Unfinished, 0, 0, null), DecodeRetirement.Owed);
                unfinished.AfterDecode = () => withdrawn.Cancel();
                AssertAnswer(QualificationStatus.Cancelled, QualificationRefusal.None, new RepresentationQualification(new CandidateBytes(null, clock), unfinished, new ScriptedJpegFraming(), clock).QualifyRepresentation(Request(RepresentationKind.Jpeg, jpeg, clock), withdrawn.Token));
            }
            var busyClock = new UndeliveredTimerClock();
            var busy = new ScriptedDecodedImage(new ImageDecodeFacts(ImageDecodeStatus.Busy, 0, 0, null), DecodeRetirement.Owed);
            AssertAnswer(QualificationStatus.Unavailable, QualificationRefusal.None, new RepresentationQualification(new CandidateBytes(null, busyClock), busy, new ScriptedJpegFraming(), busyClock).QualifyRepresentation(Request(RepresentationKind.Jpeg, jpeg, busyClock), CancellationToken.None));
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
            var clock = new UndeliveredTimerClock();
            var read = new ForwardingCandidateBytes(new CandidateBytes(null, clock));
            var decoder = new ScriptedDecodedImage(Decoded(64, 40), DecodeRetirement.Owed, DecodeRetirement.Retired);
            var qualification = new RepresentationQualification(read, decoder, new ScriptedJpegFraming(), clock);
            MonotonicCut retireCut = new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromSeconds(2));
            Assert.Equal(QualificationRetirement.Owed, qualification.Retire(retireCut, CancellationToken.None));
            Assert.Equal(retireCut.Bound, decoder.LastRetireCut.Bound);
            AssertAnswer(QualificationStatus.Unavailable, QualificationRefusal.None, qualification.QualifyRepresentation(Request(RepresentationKind.Jpeg, Jpeg(64, 40), clock), CancellationToken.None));
            AssertAnswer(QualificationStatus.Unavailable, QualificationRefusal.None, qualification.QualifyRepresentation(Request(RepresentationKind.Mp4, Sample, clock), CancellationToken.None));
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

        [Fact]
        public void Qualify_AnswersUnavailable_WhenRetireLandsBetweenTheReadAndTheDecode()
        {
            var clock = new UndeliveredTimerClock();
            var read = new ForwardingCandidateBytes(new CandidateBytes(null, clock));
            var qualification = new RepresentationQualification(read, new DecodedImage(clock), new ScriptedJpegFraming(), clock);
            QualificationRetirement retired = QualificationRetirement.Expired;
            read.AfterRead = () => retired = qualification.Retire(Cut(clock), CancellationToken.None);
            AssertAnswer(QualificationStatus.Unavailable, QualificationRefusal.None, qualification.QualifyRepresentation(Request(RepresentationKind.Jpeg, Jpeg(64, 40), clock), CancellationToken.None));
            Assert.Equal(1, read.Calls);
            Assert.Equal(QualificationRetirement.Retired, retired);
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
            return new RepresentationQualification(read, Decoder(), new ScriptedJpegFraming(), clock).QualifyRepresentation(Request(RepresentationKind.Mp4, Sample, clock), CancellationToken.None);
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

        private static QualificationRequest Request(RepresentationKind kind, byte[] bytes, TimeProvider clock)
        {
            return Request(kind, bytes, clock, QualificationSpecimen.Version, QualificationSpecimen.RuleOf(kind), QualificationSpecimen.BindingOf(bytes), QualificationSpecimen.Roomy);
        }

        private static QualificationRequest Request(RepresentationKind kind, byte[] bytes, TimeProvider clock, string version, string rule, ContentBinding binding, RepresentationBounds bounds)
        {
            var source = new CandidateSource(CandidateSourceKind.InlineBytes, ImmutableArray.Create(bytes), null);
            return new QualificationRequest(source, kind, version, rule, binding, bounds, Cut(clock));
        }

        //◆ SOI, one baseline frame header declaring width x height, SOS with one scan byte, EOI;
        //◆  hand-built, not decodable: the scripted decoder supplies the facts.
        private static byte[] Jpeg(int width, int height)
        {
            return QualificationSpecimen.Bytes(
                0xFF, 0xD8,
                0xFF, 0xC0, 0x00, 0x11, 0x08, height >> 8, height & 0xFF, width >> 8, width & 0xFF, 0x03,
                0x01, 0x22, 0x00, 0x02, 0x11, 0x01, 0x03, 0x11, 0x01,
                0xFF, 0xDA, 0x00, 0x0C, 0x03, 0x01, 0x00, 0x02, 0x11, 0x03, 0x11, 0x00, 0x3F, 0x00, 0x55,
                0xFF, 0xD9);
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
            Assert.Null(result.Qualified);
        }
    }
}
