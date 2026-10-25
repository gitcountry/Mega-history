// ◆ Unit cases for JpegFacts: the SOI/EOI frame, every decoder answer and the dimension bounds over supplied facts;
//   pure, no decoder runs here.
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation;
using Xunit;

namespace Mega.Tests.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation
{
    public sealed class JpegFactsUnitTest
    {
        private static readonly byte[] Framed = QualificationSpecimen.Bytes(0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46, 0x49, 0x46, 0xFF, 0xD9);

        [Fact]
        public void Decide_Qualifies_WithTheDecoderDimensionsAndTheBoundDigest()
        {
            QualificationResult result = JpegFacts.Decide(QualificationSpecimen.Read(Framed), QualificationSpecimen.Decoded(960, 600), QualificationSpecimen.Request(RepresentationKind.Jpeg, Framed));
            Assert.Equal(QualificationStatus.Qualified, result.Status);
            Assert.Equal(QualificationRefusal.None, result.Refusal);
            Assert.Equal(RepresentationKind.Jpeg, result.Qualified.Kind);
            Assert.Equal(12, result.Qualified.Length);
            Assert.Equal(QualificationSpecimen.Sha256Hex(Framed), result.Qualified.Sha256);
            Assert.Equal(960, result.Qualified.Width);
            Assert.Equal(600, result.Qualified.Height);
            Assert.Equal("jpeg-decoded-facts-v1", result.Qualified.RuleId);
        }

        // [Constraint] the bounds are inclusive maxima; one pixel more on either side is OverBound.
        [Fact]
        public void Decide_RefusesOverBound_OnlyAboveEitherMaximum()
        {
            var bounds = new RepresentationBounds(1024, 960, 600);
            QualificationRequest request = QualificationSpecimen.Request(RepresentationKind.Jpeg, Framed, bounds);
            Assert.Equal(QualificationStatus.Qualified, JpegFacts.Decide(QualificationSpecimen.Read(Framed), QualificationSpecimen.Decoded(960, 600), request).Status);
            Assert.Equal(QualificationStatus.Qualified, JpegFacts.Decide(QualificationSpecimen.Read(Framed), QualificationSpecimen.Decoded(1, 1), request).Status);
            AssertRefused(QualificationRefusal.OverBound, JpegFacts.Decide(QualificationSpecimen.Read(Framed), QualificationSpecimen.Decoded(961, 600), request));
            AssertRefused(QualificationRefusal.OverBound, JpegFacts.Decide(QualificationSpecimen.Read(Framed), QualificationSpecimen.Decoded(960, 601), request));
            AssertRefused(QualificationRefusal.OverBound, JpegFacts.Decide(QualificationSpecimen.Read(Framed), QualificationSpecimen.Decoded(1, 1), QualificationSpecimen.Request(RepresentationKind.Jpeg, Framed, new RepresentationBounds(1024, 0, 0))));
        }

        [Fact]
        public void Decide_RefusesMalformed_ForZeroDimensionsOrUndecodableBytes()
        {
            QualificationRequest request = QualificationSpecimen.Request(RepresentationKind.Jpeg, Framed);
            AssertRefused(QualificationRefusal.Malformed, JpegFacts.Decide(QualificationSpecimen.Read(Framed), QualificationSpecimen.Decoded(0, 600), request));
            AssertRefused(QualificationRefusal.Malformed, JpegFacts.Decide(QualificationSpecimen.Read(Framed), QualificationSpecimen.Decoded(960, 0), request));
            AssertRefused(QualificationRefusal.Malformed, JpegFacts.Decide(QualificationSpecimen.Read(Framed), new ImageDecodeFacts(ImageDecodeStatus.Undecodable, 0, 0, null), request));
        }

        // [Constraint] a lenient decoder renders a JPEG without its EOI; the frame refuses it whatever the facts say.
        [Fact]
        public void Decide_RefusesTheFrame_EvenWhenTheDecoderReportsAnImage()
        {
            AssertFrame(QualificationRefusal.Truncated);
            AssertFrame(QualificationRefusal.Malformed, 0x00);
            AssertFrame(QualificationRefusal.Malformed, 0xFF);
            AssertFrame(QualificationRefusal.Malformed, 0xD8, 0xFF, 0xFF, 0xD9);
            AssertFrame(QualificationRefusal.Malformed, 0x89, 0x50, 0x4E, 0x47, 0xFF, 0xD9);
            AssertFrame(QualificationRefusal.Truncated, 0xFF, 0xD8);
            AssertFrame(QualificationRefusal.Truncated, 0xFF, 0xD8, 0xFF);
            AssertFrame(QualificationRefusal.Truncated, 0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10);
            Assert.Equal(QualificationStatus.Qualified, Frame(0xFF, 0xD8, 0xFF, 0xD9).Status);
        }

        // [Constraint] answers that did not measure the image claim no defect and no qualification.
        [Fact]
        public void Decide_ClaimsNoDefect_WhenTheDecoderEstablishedNoFacts()
        {
            QualificationRequest request = QualificationSpecimen.Request(RepresentationKind.Jpeg, Framed);
            CandidateRead read = QualificationSpecimen.Read(Framed);
            AssertAnswer(QualificationStatus.Unavailable, JpegFacts.Decide(read, null, request));
            AssertAnswer(QualificationStatus.Unavailable, JpegFacts.Decide(read, new ImageDecodeFacts(ImageDecodeStatus.Unavailable, 960, 600, "jpeg"), request));
            AssertAnswer(QualificationStatus.Unavailable, JpegFacts.Decide(read, new ImageDecodeFacts(ImageDecodeStatus.Busy, 960, 600, "jpeg"), request));
            AssertAnswer(QualificationStatus.Expired, JpegFacts.Decide(read, new ImageDecodeFacts(ImageDecodeStatus.Expired, 960, 600, "jpeg"), request));
            AssertAnswer(QualificationStatus.Expired, JpegFacts.Decide(read, new ImageDecodeFacts(ImageDecodeStatus.Unfinished, 960, 600, "jpeg"), request));
        }

        [Fact]
        public void Decide_RefusesUnsupportedLayout_WhenTheDecoderIdentifiedAnotherFormat()
        {
            QualificationRequest request = QualificationSpecimen.Request(RepresentationKind.Jpeg, Framed);
            AssertRefused(QualificationRefusal.UnsupportedLayout, JpegFacts.Decide(QualificationSpecimen.Read(Framed), new ImageDecodeFacts(ImageDecodeStatus.Decoded, 960, 600, "png"), request));
            AssertRefused(QualificationRefusal.UnsupportedLayout, JpegFacts.Decide(QualificationSpecimen.Read(Framed), new ImageDecodeFacts(ImageDecodeStatus.Decoded, 960, 600, "JPEG"), request));
            AssertRefused(QualificationRefusal.UnsupportedLayout, JpegFacts.Decide(QualificationSpecimen.Read(Framed), new ImageDecodeFacts(ImageDecodeStatus.Decoded, 960, 600, null), request));
        }

        // [Constraint] decoder facts never override the producer binding or the rule.
        [Fact]
        public void Decide_JudgesRuleAndBindingBeforeDecoderFacts()
        {
            ImageDecodeFacts image = QualificationSpecimen.Decoded(960, 600);
            QualificationRequest other = QualificationSpecimen.Request(RepresentationKind.Jpeg, QualificationSpecimen.Version, QualificationSpecimen.JpegRule, QualificationSpecimen.BindingOf(QualificationSpecimen.Bytes(0xFF, 0xD8, 0xFF, 0xD9)), QualificationSpecimen.Roomy);
            AssertRefused(QualificationRefusal.BindingMismatch, JpegFacts.Decide(QualificationSpecimen.Read(Framed), image, other));
            ProducerBinding binding = QualificationSpecimen.BindingOf(Framed);
            AssertRefused(QualificationRefusal.UnsupportedRule, JpegFacts.Decide(QualificationSpecimen.Read(Framed), image, QualificationSpecimen.Request(RepresentationKind.Jpeg, "1", "mp4-mega-encoder-layout-v1", binding, QualificationSpecimen.Roomy)));
            AssertRefused(QualificationRefusal.UnsupportedRule, JpegFacts.Decide(QualificationSpecimen.Read(Framed), image, QualificationSpecimen.Request(RepresentationKind.Mp4, "1", "jpeg-decoded-facts-v1", binding, QualificationSpecimen.Roomy)));
            AssertRefused(QualificationRefusal.UnsupportedRule, JpegFacts.Decide(QualificationSpecimen.Read(Framed), image, QualificationSpecimen.Request(RepresentationKind.Jpeg, "0", "jpeg-decoded-facts-v1", binding, QualificationSpecimen.Roomy)));
        }

        // [Constraint] a frame header that declares more pixels than the bounds is refused before any decode, even
        //   when the facts handed to Decide claim a small image; a header within bounds, or none, defers to the
        //   decoder.
        [Fact]
        public void BeforeDecode_RefusesOverBound_FromTheDeclaredFrameHeader()
        {
            var bounds = new RepresentationBounds(1024, 960, 600);
            byte[] wide = Declaring(0xC0, 961, 600);
            byte[] tall = Declaring(0xC2, 960, 601);
            byte[] within = Declaring(0xC0, 960, 600);
            AssertRefused(QualificationRefusal.OverBound, JpegFacts.BeforeDecode(QualificationSpecimen.Read(wide), QualificationSpecimen.Request(RepresentationKind.Jpeg, wide, bounds)));
            AssertRefused(QualificationRefusal.OverBound, JpegFacts.BeforeDecode(QualificationSpecimen.Read(tall), QualificationSpecimen.Request(RepresentationKind.Jpeg, tall, bounds)));
            AssertRefused(QualificationRefusal.OverBound, JpegFacts.Decide(QualificationSpecimen.Read(wide), QualificationSpecimen.Decoded(10, 10), QualificationSpecimen.Request(RepresentationKind.Jpeg, wide, bounds)));
            Assert.Null(JpegFacts.BeforeDecode(QualificationSpecimen.Read(within), QualificationSpecimen.Request(RepresentationKind.Jpeg, within, bounds)));
            Assert.Null(JpegFacts.BeforeDecode(QualificationSpecimen.Read(Framed), QualificationSpecimen.Request(RepresentationKind.Jpeg, Framed, bounds)));
            byte[] huffmanOnly = Declaring(0xC4, 4000, 4000);
            Assert.Null(JpegFacts.BeforeDecode(QualificationSpecimen.Read(huffmanOnly), QualificationSpecimen.Request(RepresentationKind.Jpeg, huffmanOnly, bounds)));
        }

        [Fact]
        public void BeforeDecode_JudgesShapeBindingAndFrame_LikeDecide()
        {
            byte[] within = Declaring(0xC0, 960, 600);
            AssertRefused(QualificationRefusal.UnsupportedRule, JpegFacts.BeforeDecode(null, QualificationSpecimen.Request(RepresentationKind.Jpeg, "1", "jpeg-decoded-facts", QualificationSpecimen.BindingOf(within), QualificationSpecimen.Roomy)));
            AssertRefused(QualificationRefusal.BindingMismatch, JpegFacts.BeforeDecode(QualificationSpecimen.Read(within), QualificationSpecimen.Request(RepresentationKind.Jpeg, Framed)));
            byte[] open = QualificationSpecimen.Bytes(0xFF, 0xD8, 0xFF, 0xE0);
            AssertRefused(QualificationRefusal.Truncated, JpegFacts.BeforeDecode(QualificationSpecimen.Read(open), QualificationSpecimen.Request(RepresentationKind.Jpeg, open)));
        }

        // [Constraint] JpegFacts.BeforeDecode's frame-header set and segment walk, marker by marker: SOF0-SOF15 bound
        //   the size except DHT (C4), JPG (C8) and DAC (CC); fill bytes and the standalone TEM and RST markers are
        //   stepped over; the walk stops at SOS; the frame needs both SOI bytes.
        [Fact]
        public void BeforeDecode_ReadsTheDeclaredSize_FromEveryFrameHeaderMarkerOnly()
        {
            var bounds = new RepresentationBounds(4096, 960, 600);
            for (int marker = 0xC0; marker <= 0xCF; marker++)
            {
                bool frameHeader = marker != 0xC4 && marker != 0xC8 && marker != 0xCC;
                byte[] over = Declaring(marker, 961, 600);
                byte[] within = Declaring(marker, 960, 600);
                QualificationResult overAnswer = JpegFacts.BeforeDecode(QualificationSpecimen.Read(over), QualificationSpecimen.Request(RepresentationKind.Jpeg, over, bounds));
                Assert.Null(JpegFacts.BeforeDecode(QualificationSpecimen.Read(within), QualificationSpecimen.Request(RepresentationKind.Jpeg, within, bounds)));
                if (frameHeader) Assert.True(overAnswer != null && overAnswer.Refusal == QualificationRefusal.OverBound, "marker " + marker.ToString("X2") + " is a frame header");
                else Assert.True(overAnswer == null, "marker " + marker.ToString("X2") + " is not a frame header");
            }

            int[] header = { 0xFF, 0xC0, 0x00, 0x11, 0x08, 0x02, 0x58, 0x03, 0xC1, 0x03, 0x01, 0x22, 0x00, 0x02, 0x11, 0x01, 0x03, 0x11, 0x01 };
            int[] scan = { 0xFF, 0xDA, 0x00, 0x0C, 0x03, 0x01, 0x00, 0x02, 0x11, 0x03, 0x11, 0x00, 0x3F, 0x00 };
            AssertDeclaredOverBound(true, bounds, new[] { 0xFF, 0xFF, 0xFF }, header, scan);
            AssertDeclaredOverBound(true, bounds, new[] { 0xFF, 0xD0, 0xFF, 0x01 }, header, scan);
            AssertDeclaredOverBound(false, bounds, scan, header);
            AssertDeclaredOverBound(true, bounds, header, scan);
            byte[] noSoi = QualificationSpecimen.Bytes(0xFF, 0x00, 0xFF, 0xE0, 0x00, 0x02, 0xFF, 0xD9);
            AssertRefused(QualificationRefusal.Malformed, JpegFacts.BeforeDecode(QualificationSpecimen.Read(noSoi), QualificationSpecimen.Request(RepresentationKind.Jpeg, noSoi)));
        }

        // [Constraint] SOI, the given byte groups in order, EOI; overBound says whether BeforeDecode refuses OverBound.
        private static void AssertDeclaredOverBound(bool overBound, RepresentationBounds bounds, params int[][] groups)
        {
            var values = new System.Collections.Generic.List<int> { 0xFF, 0xD8 };
            foreach (int[] group in groups) values.AddRange(group);
            values.Add(0xFF);
            values.Add(0xD9);
            byte[] bytes = QualificationSpecimen.Bytes(values.ToArray());
            QualificationResult answer = JpegFacts.BeforeDecode(QualificationSpecimen.Read(bytes), QualificationSpecimen.Request(RepresentationKind.Jpeg, bytes, bounds));
            if (overBound) AssertRefused(QualificationRefusal.OverBound, answer);
            else Assert.Null(answer);
        }

        // [Constraint] SOI, an APP0 segment, one frame header (marker, length 17, precision 8, height, width, three
        //   components), SOS with one scan byte, EOI. Hand-built, not decodable; only the declared size matters.
        private static byte[] Declaring(int marker, int width, int height)
        {
            return QualificationSpecimen.Bytes(
                0xFF, 0xD8,
                0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46, 0x49, 0x46, 0x00, 0x01, 0x01, 0x00, 0x00, 0x01, 0x00, 0x01, 0x00, 0x00,
                0xFF, marker, 0x00, 0x11, 0x08, height >> 8, height & 0xFF, width >> 8, width & 0xFF, 0x03,
                0x01, 0x22, 0x00, 0x02, 0x11, 0x01, 0x03, 0x11, 0x01,
                0xFF, 0xDA, 0x00, 0x0C, 0x03, 0x01, 0x00, 0x02, 0x11, 0x03, 0x11, 0x00, 0x3F, 0x00, 0x55,
                0xFF, 0xD9);
        }

        private static QualificationResult Frame(params int[] values)
        {
            byte[] bytes = QualificationSpecimen.Bytes(values);
            return JpegFacts.Decide(QualificationSpecimen.Read(bytes), QualificationSpecimen.Decoded(960, 600), QualificationSpecimen.Request(RepresentationKind.Jpeg, bytes));
        }

        private static void AssertFrame(QualificationRefusal refusal, params int[] values)
        {
            AssertRefused(refusal, Frame(values));
        }

        private static void AssertRefused(QualificationRefusal refusal, QualificationResult result)
        {
            Assert.NotNull(result);
            Assert.Equal(QualificationStatus.Refused, result.Status);
            Assert.Equal(refusal, result.Refusal);
            Assert.Null(result.Qualified);
        }

        private static void AssertAnswer(QualificationStatus status, QualificationResult result)
        {
            Assert.NotNull(result);
            Assert.Equal(status, result.Status);
            Assert.Equal(QualificationRefusal.None, result.Refusal);
            Assert.Null(result.Qualified);
        }
    }
}
