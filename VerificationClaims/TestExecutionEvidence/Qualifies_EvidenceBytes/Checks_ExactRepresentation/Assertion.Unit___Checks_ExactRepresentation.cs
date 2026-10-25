// ◆ Unit cases for RepresentationQualification's protocol over the real CandidateBytes or a scripted read and a
//   scripted decoder, on controlled time: order, one snapshot, the final elapsed-first answer and retirement.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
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
        private static readonly byte[] Text = { 0x6F, 0x6B, 0x20, 0xC3, 0xA9 };

        [Fact]
        public void Qualify_Qualifies_TextThroughOneBoundedRead_WithoutDecoding()
        {
            var clock = new UndeliveredTimerClock();
            var read = new ForwardingCandidateBytes(new CandidateBytes(null, clock));
            var decoder = Decoder();
            QualificationRequest request = Request(RepresentationKind.Utf8Text, Text, clock);
            QualificationResult result = new RepresentationQualification(read, decoder, clock).QualifyRepresentation(request, CancellationToken.None);
            Assert.Equal(QualificationStatus.Qualified, result.Status);
            Assert.Equal(Text.Length, result.Qualified.Length);
            Assert.Equal(1, read.Calls);
            Assert.Equal(request.Bounds.MaxBytes, read.LastCeiling);
            Assert.Equal(request.Cut.EntryTimestamp, read.LastCut.EntryTimestamp);
            Assert.Equal(request.Cut.Bound, read.LastCut.Bound);
            Assert.Equal(0, decoder.Decodes);
        }

        [Fact]
        public void Qualify_Qualifies_TheRealMp4WithoutDecoding()
        {
            var clock = new UndeliveredTimerClock();
            var decoder = Decoder();
            byte[] mp4 = MediaFoundationMp4.OneFrame();
            QualificationResult result = new RepresentationQualification(new CandidateBytes(null, clock), decoder, clock).QualifyRepresentation(Request(RepresentationKind.Mp4, mp4, clock), CancellationToken.None);
            Assert.Equal(QualificationStatus.Qualified, result.Status);
            Assert.Equal(960, result.Qualified.Width);
            Assert.Equal(0, decoder.Decodes);
        }

        // [Constraint] the decoder receives exactly the bytes of the one read, under the request's own cut, and its
        //   measured dimensions are the qualified ones.
        [Fact]
        public void Qualify_DecodesExactlyTheReadSnapshot_ForJpeg()
        {
            var clock = new UndeliveredTimerClock();
            var decoder = Decoder();
            byte[] jpeg = Jpeg(64, 40);
            QualificationRequest request = Request(RepresentationKind.Jpeg, jpeg, clock);
            QualificationResult result = new RepresentationQualification(new CandidateBytes(null, clock), decoder, clock).QualifyRepresentation(request, CancellationToken.None);
            Assert.Equal(QualificationStatus.Qualified, result.Status);
            Assert.Equal(64, result.Qualified.Width);
            Assert.Equal(40, result.Qualified.Height);
            Assert.Equal(1, decoder.Decodes);
            Assert.Equal(jpeg, decoder.LastBytes);
            Assert.Equal(request.Cut.EntryTimestamp, decoder.LastCut.EntryTimestamp);
            Assert.Equal(request.Cut.Bound, decoder.LastCut.Bound);
        }

        // [Constraint] a request that RequestShape refuses is answered before any read or decode.
        [Fact]
        public void Qualify_RefusesBeforeReading_WhenTheRequestShapeFails()
        {
            var clock = new UndeliveredTimerClock();
            var read = new ForwardingCandidateBytes(new CandidateBytes(null, clock));
            var decoder = Decoder();
            var qualification = new RepresentationQualification(read, decoder, clock);
            ProducerBinding binding = QualificationSpecimen.BindingOf(Text);
            AssertRefused(QualificationRefusal.UnsupportedRule, qualification.QualifyRepresentation(Request(RepresentationKind.Utf8Text, Text, clock, "1", "utf8-strict", binding, QualificationSpecimen.Roomy), CancellationToken.None));
            AssertRefused(QualificationRefusal.UnsupportedRule, qualification.QualifyRepresentation(Request((RepresentationKind)9, Text, clock, "1", "utf8-strict-v1", binding, QualificationSpecimen.Roomy), CancellationToken.None));
            AssertRefused(QualificationRefusal.OverBound, qualification.QualifyRepresentation(Request(RepresentationKind.Utf8Text, Text, clock, "1", "utf8-strict-v1", binding, null), CancellationToken.None));
            AssertRefused(QualificationRefusal.OverBound, qualification.QualifyRepresentation(Request(RepresentationKind.Utf8Text, Text, clock, "1", "utf8-strict-v1", binding, new RepresentationBounds(Text.Length - 1, 0, 0)), CancellationToken.None));
            AssertRefused(QualificationRefusal.BindingMismatch, qualification.QualifyRepresentation(Request(RepresentationKind.Utf8Text, Text, clock, "1", "utf8-strict-v1", new ProducerBinding(Text.Length, binding.Sha256.ToUpperInvariant()), QualificationSpecimen.Roomy), CancellationToken.None));
            Assert.Equal(0, read.Calls);
            Assert.Equal(0, decoder.Decodes);
        }

        [Fact]
        public void Qualify_AnswersUnavailable_WithoutASource()
        {
            var clock = new UndeliveredTimerClock();
            var read = new ForwardingCandidateBytes(new CandidateBytes(null, clock));
            var request = new QualificationRequest(null, RepresentationKind.Utf8Text, "1", "utf8-strict-v1", QualificationSpecimen.BindingOf(Text), QualificationSpecimen.Roomy, Cut(clock));
            AssertAnswer(QualificationStatus.Unavailable, QualificationRefusal.None, new RepresentationQualification(read, Decoder(), clock).QualifyRepresentation(request, CancellationToken.None));
            Assert.Equal(0, read.Calls);
        }

        // [Constraint] bytes refused by the binding, the declared size or the frame never reach the decoder.
        [Fact]
        public void Qualify_DoesNotDecode_WhenTheSnapshotIsRefusedBeforeDecoding()
        {
            var clock = new UndeliveredTimerClock();
            var decoder = Decoder();
            var qualification = new RepresentationQualification(new CandidateBytes(null, clock), decoder, clock);
            byte[] jpeg = Jpeg(64, 40);
            AssertRefused(QualificationRefusal.BindingMismatch, qualification.QualifyRepresentation(Request(RepresentationKind.Jpeg, jpeg, clock, "1", "jpeg-decoded-facts-v1", QualificationSpecimen.BindingOf(Text), QualificationSpecimen.Roomy), CancellationToken.None));
            AssertRefused(QualificationRefusal.OverBound, qualification.QualifyRepresentation(Request(RepresentationKind.Jpeg, Jpeg(961, 40), clock), CancellationToken.None));
            AssertRefused(QualificationRefusal.Truncated, qualification.QualifyRepresentation(Request(RepresentationKind.Jpeg, ImageSamples.Shortened(jpeg, 1), clock), CancellationToken.None));
            Assert.Equal(0, decoder.Decodes);
        }

        // [Constraint] the elapsed check after the read: a lapse exactly at the bound once the read returned is
        //   Expired and submits no decode; one tick less is the exactly sufficient twin.
        [Fact]
        public void Qualify_AnswersExpired_WhenTheCutLapsesExactlyAfterTheRead()
        {
            foreach (RepresentationKind kind in new[] { RepresentationKind.Utf8Text, RepresentationKind.Jpeg })
            {
                byte[] bytes = kind == RepresentationKind.Jpeg ? Jpeg(64, 40) : Text;
                var clock = new UndeliveredTimerClock();
                var read = new ForwardingCandidateBytes(new CandidateBytes(null, clock)) { AfterRead = () => clock.Advance(Bound) };
                var decoder = Decoder();
                AssertAnswer(QualificationStatus.Expired, QualificationRefusal.None, new RepresentationQualification(read, decoder, clock).QualifyRepresentation(Request(kind, bytes, clock), CancellationToken.None));
                Assert.Equal(0, decoder.Decodes);

                var twinClock = new UndeliveredTimerClock();
                var twinRead = new ForwardingCandidateBytes(new CandidateBytes(null, twinClock)) { AfterRead = () => twinClock.Advance(Bound - OneTick) };
                Assert.Equal(QualificationStatus.Qualified, new RepresentationQualification(twinRead, Decoder(), twinClock).QualifyRepresentation(Request(kind, bytes, twinClock), CancellationToken.None).Status);
            }
        }

        // [Constraint] the final elapsed check after the decode: a lapse exactly at the bound once the decode returned
        //   is Expired even with Decoded facts; one tick less qualifies.
        [Fact]
        public void Qualify_AnswersExpired_WhenTheCutLapsesExactlyAfterTheDecode()
        {
            byte[] jpeg = Jpeg(64, 40);
            var clock = new UndeliveredTimerClock();
            var decoder = Decoder();
            decoder.AfterDecode = () => clock.Advance(Bound);
            AssertAnswer(QualificationStatus.Expired, QualificationRefusal.None, new RepresentationQualification(new CandidateBytes(null, clock), decoder, clock).QualifyRepresentation(Request(RepresentationKind.Jpeg, jpeg, clock), CancellationToken.None));
            Assert.Equal(1, decoder.Decodes);

            var twinClock = new UndeliveredTimerClock();
            var twinDecoder = Decoder();
            twinDecoder.AfterDecode = () => twinClock.Advance(Bound - OneTick);
            Assert.Equal(QualificationStatus.Qualified, new RepresentationQualification(new CandidateBytes(null, twinClock), twinDecoder, twinClock).QualifyRepresentation(Request(RepresentationKind.Jpeg, jpeg, twinClock), CancellationToken.None).Status);
        }

        // [Constraint] a withdrawal after the read submits no decode and answers Cancelled; after the decode it answers
        //   Cancelled over Decoded facts; withdrawn and lapsed together is Expired (elapsed first).
        [Fact]
        public void Qualify_AnswersCancelled_WhenWithdrawnAfterAStep_AndExpiredWhenAlsoLapsed()
        {
            byte[] jpeg = Jpeg(64, 40);
            using (var afterRead = new CancellationTokenSource())
            {
                var clock = new UndeliveredTimerClock();
                var read = new ForwardingCandidateBytes(new CandidateBytes(null, clock)) { AfterRead = () => afterRead.Cancel() };
                var decoder = Decoder();
                AssertAnswer(QualificationStatus.Cancelled, QualificationRefusal.None, new RepresentationQualification(read, decoder, clock).QualifyRepresentation(Request(RepresentationKind.Jpeg, jpeg, clock), afterRead.Token));
                Assert.Equal(0, decoder.Decodes);
            }
            using (var afterDecode = new CancellationTokenSource())
            {
                var clock = new UndeliveredTimerClock();
                var decoder = Decoder();
                decoder.AfterDecode = () => afterDecode.Cancel();
                AssertAnswer(QualificationStatus.Cancelled, QualificationRefusal.None, new RepresentationQualification(new CandidateBytes(null, clock), decoder, clock).QualifyRepresentation(Request(RepresentationKind.Jpeg, jpeg, clock), afterDecode.Token));
            }
            using (var both = new CancellationTokenSource())
            {
                var clock = new UndeliveredTimerClock();
                var decoder = Decoder();
                decoder.AfterDecode = () => { both.Cancel(); clock.Advance(Bound); };
                AssertAnswer(QualificationStatus.Expired, QualificationRefusal.None, new RepresentationQualification(new CandidateBytes(null, clock), decoder, clock).QualifyRepresentation(Request(RepresentationKind.Jpeg, jpeg, clock), both.Token));
            }
        }

        // [Constraint] an Unfinished decode never erases the caller's withdrawal (Cancelled), and Busy (no decode ran)
        //   is Unavailable, never a defect.
        [Fact]
        public void Qualify_KeepsCancellation_OverUnfinished_AndAnswersUnavailableForBusy()
        {
            byte[] jpeg = Jpeg(64, 40);
            using (var withdrawn = new CancellationTokenSource())
            {
                var clock = new UndeliveredTimerClock();
                var unfinished = new ScriptedDecodedImage(new ImageDecodeFacts(ImageDecodeStatus.Unfinished, 0, 0, null), DecodeRetirement.Owed);
                unfinished.AfterDecode = () => withdrawn.Cancel();
                AssertAnswer(QualificationStatus.Cancelled, QualificationRefusal.None, new RepresentationQualification(new CandidateBytes(null, clock), unfinished, clock).QualifyRepresentation(Request(RepresentationKind.Jpeg, jpeg, clock), withdrawn.Token));
            }
            var busyClock = new UndeliveredTimerClock();
            var busy = new ScriptedDecodedImage(new ImageDecodeFacts(ImageDecodeStatus.Busy, 0, 0, null), DecodeRetirement.Owed);
            AssertAnswer(QualificationStatus.Unavailable, QualificationRefusal.None, new RepresentationQualification(new CandidateBytes(null, busyClock), busy, busyClock).QualifyRepresentation(Request(RepresentationKind.Jpeg, jpeg, busyClock), CancellationToken.None));
        }

        // [Constraint] a read that did not establish exact bytes is never a qualification or a defect.
        [Fact]
        public void Qualify_CarriesTheReadOutcome_WhenTheReadEstablishedNoBytes()
        {
            var clock = new UndeliveredTimerClock();
            AssertAnswer(QualificationStatus.Unavailable, QualificationRefusal.Changed, Scripted(CandidateReadStatus.Changed, clock));
            AssertAnswer(QualificationStatus.Unavailable, QualificationRefusal.None, Scripted(CandidateReadStatus.Unavailable, clock));
            AssertAnswer(QualificationStatus.Expired, QualificationRefusal.None, Scripted(CandidateReadStatus.Expired, clock));
            AssertRefused(QualificationRefusal.OverBound, Scripted(CandidateReadStatus.OverBound, clock));
        }

        // [Constraint] from the first Retire nothing is read or decoded (Unavailable); Retire passes its cut to the
        //   decoder and maps Retired, Owed and Expired; Owed then Retired is the healthy progression.
        [Fact]
        public void Retire_StopsQualification_AndMapsTheDecoderRetirement()
        {
            var clock = new UndeliveredTimerClock();
            var read = new ForwardingCandidateBytes(new CandidateBytes(null, clock));
            var decoder = new ScriptedDecodedImage(Decoded(64, 40), DecodeRetirement.Owed, DecodeRetirement.Retired);
            var qualification = new RepresentationQualification(read, decoder, clock);
            MonotonicCut retireCut = new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromSeconds(2));
            Assert.Equal(QualificationRetirement.Owed, qualification.Retire(retireCut, CancellationToken.None));
            Assert.Equal(retireCut.Bound, decoder.LastRetireCut.Bound);
            AssertAnswer(QualificationStatus.Unavailable, QualificationRefusal.None, qualification.QualifyRepresentation(Request(RepresentationKind.Jpeg, Jpeg(64, 40), clock), CancellationToken.None));
            AssertAnswer(QualificationStatus.Unavailable, QualificationRefusal.None, qualification.QualifyRepresentation(Request(RepresentationKind.Utf8Text, Text, clock), CancellationToken.None));
            Assert.Equal(0, read.Calls);
            Assert.Equal(0, decoder.Decodes);
            Assert.Equal(QualificationRetirement.Retired, qualification.Retire(retireCut, CancellationToken.None));
            Assert.Equal(QualificationRetirement.Retired, qualification.Retire(retireCut, CancellationToken.None));
            Assert.Equal(QualificationRetirement.Expired, new RepresentationQualification(read, new ScriptedDecodedImage(Decoded(1, 1), DecodeRetirement.Expired), clock).Retire(retireCut, CancellationToken.None));
        }

        // [Constraint] a Retire that lands after the read and before the decode: the real decoder refuses the decode
        //   it would have started (Unavailable, never Qualified), and since none started it retired at once.
        [Fact]
        public void Qualify_AnswersUnavailable_WhenRetireLandsBetweenTheReadAndTheDecode()
        {
            var clock = new UndeliveredTimerClock();
            var read = new ForwardingCandidateBytes(new CandidateBytes(null, clock));
            var qualification = new RepresentationQualification(read, new DecodedImage(clock), clock);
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
            Assert.Throws<ArgumentNullException>(() => new RepresentationQualification(new CandidateBytes(null, clock), Decoder(), clock).QualifyRepresentation(null, CancellationToken.None));
        }

        private static QualificationResult Scripted(CandidateReadStatus status, UndeliveredTimerClock clock)
        {
            var read = new ForwardingCandidateBytes(new CandidateRead(status, null, 0));
            return new RepresentationQualification(read, Decoder(), clock).QualifyRepresentation(Request(RepresentationKind.Utf8Text, Text, clock), CancellationToken.None);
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

        private static QualificationRequest Request(RepresentationKind kind, byte[] bytes, TimeProvider clock, string version, string rule, ProducerBinding binding, RepresentationBounds bounds)
        {
            var source = new CandidateSource(CandidateSourceKind.InlineBytes, ImmutableArray.Create(bytes), null);
            return new QualificationRequest(source, kind, version, rule, binding, bounds, Cut(clock));
        }

        // [Constraint] SOI, one baseline frame header declaring width x height, SOS with one scan byte, EOI;
        //   hand-built, not decodable: the scripted decoder supplies the facts.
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
