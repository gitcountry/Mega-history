//◆ Checks exact qualification from supplied JPEG framing, decoder facts and dimension bounds.
//◆ Best-known arts: decision-table tests; literal image facts.
//◇ Minimal sufficiency: no decoder runs in these pure cases.
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation;
using Xunit;

namespace Mega.Tests.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation
{
    public sealed class JpegFactsUnitTest
    {
        private static readonly byte[] Framed = QualificationSpecimen.Bytes(0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x06, 0x4A, 0x46, 0x49, 0x46, 0xFF, 0xD9);

        [Fact]
        public void Decide_Qualifies_WithTheDecoderDimensionsAndTheBoundDigest()
        {
            QualificationResult result = JpegFacts.Decide(QualificationSpecimen.Read(Framed), QualificationSpecimen.Decoded(960, 600), QualificationSpecimen.Request(RepresentationKind.Jpeg, Framed), AdmittedFraming());
            Assert.Equal(QualificationStatus.Qualified, result.Status);
            Assert.Equal(QualificationRefusal.None, result.Refusal);
            Assert.Equal(RepresentationKind.Jpeg, result.Qualified.Kind);
            Assert.Equal(12, result.Qualified.Length);
            Assert.Equal(QualificationSpecimen.Sha256Hex(Framed), result.Qualified.Sha256);
            Assert.Equal(960, result.Qualified.Width);
            Assert.Equal(600, result.Qualified.Height);
            Assert.Equal("jpeg-decoded-facts-v1", result.Qualified.RuleId);
        }

        [Fact]
        public void Decide_RefusesOverBound_OnlyAboveEitherMaximum()
        {
            var bounds = new RepresentationBounds(1024, 960, 600);
            QualificationRequest request = QualificationSpecimen.Request(RepresentationKind.Jpeg, Framed, bounds);
            Assert.Equal(QualificationStatus.Qualified, JpegFacts.Decide(QualificationSpecimen.Read(Framed), QualificationSpecimen.Decoded(960, 600), request, AdmittedFraming()).Status);
            Assert.Equal(QualificationStatus.Qualified, JpegFacts.Decide(QualificationSpecimen.Read(Framed), QualificationSpecimen.Decoded(1, 1), request, AdmittedFraming()).Status);
            AssertRefused(QualificationRefusal.OverBound, JpegFacts.Decide(QualificationSpecimen.Read(Framed), QualificationSpecimen.Decoded(961, 600), request, AdmittedFraming()));
            AssertRefused(QualificationRefusal.OverBound, JpegFacts.Decide(QualificationSpecimen.Read(Framed), QualificationSpecimen.Decoded(960, 601), request, AdmittedFraming()));
            AssertRefused(QualificationRefusal.OverBound, JpegFacts.Decide(QualificationSpecimen.Read(Framed), QualificationSpecimen.Decoded(1, 1), QualificationSpecimen.Request(RepresentationKind.Jpeg, Framed, new RepresentationBounds(1024, 0, 0)), AdmittedFraming()));
        }

        [Fact]
        public void Decide_RefusesMalformed_ForZeroDimensionsOrUndecodableBytes()
        {
            QualificationRequest request = QualificationSpecimen.Request(RepresentationKind.Jpeg, Framed);
            AssertRefused(QualificationRefusal.Malformed, JpegFacts.Decide(QualificationSpecimen.Read(Framed), QualificationSpecimen.Decoded(0, 600), request, AdmittedFraming()));
            AssertRefused(QualificationRefusal.Malformed, JpegFacts.Decide(QualificationSpecimen.Read(Framed), QualificationSpecimen.Decoded(960, 0), request, AdmittedFraming()));
            AssertRefused(QualificationRefusal.Malformed, JpegFacts.Decide(QualificationSpecimen.Read(Framed), new ImageDecodeFacts(ImageDecodeStatus.Undecodable, 0, 0, null), request, AdmittedFraming()));
        }

        [Fact]
        public void Decide_ClaimsNoDefect_WhenTheDecoderEstablishedNoFacts()
        {
            QualificationRequest request = QualificationSpecimen.Request(RepresentationKind.Jpeg, Framed);
            CandidateRead read = QualificationSpecimen.Read(Framed);
            AssertAnswer(QualificationStatus.Unavailable, JpegFacts.Decide(read, null, request, AdmittedFraming()));
            AssertAnswer(QualificationStatus.Unavailable, JpegFacts.Decide(read, new ImageDecodeFacts(ImageDecodeStatus.Unavailable, 960, 600, "jpeg"), request, AdmittedFraming()));
            AssertAnswer(QualificationStatus.Unavailable, JpegFacts.Decide(read, new ImageDecodeFacts(ImageDecodeStatus.Busy, 960, 600, "jpeg"), request, AdmittedFraming()));
            AssertAnswer(QualificationStatus.Expired, JpegFacts.Decide(read, new ImageDecodeFacts(ImageDecodeStatus.Expired, 960, 600, "jpeg"), request, AdmittedFraming()));
            AssertAnswer(QualificationStatus.Expired, JpegFacts.Decide(read, new ImageDecodeFacts(ImageDecodeStatus.Unfinished, 960, 600, "jpeg"), request, AdmittedFraming()));
        }

        [Fact]
        public void Decide_RefusesUnsupportedLayout_WhenTheDecoderIdentifiedAnotherFormat()
        {
            QualificationRequest request = QualificationSpecimen.Request(RepresentationKind.Jpeg, Framed);
            AssertRefused(QualificationRefusal.UnsupportedLayout, JpegFacts.Decide(QualificationSpecimen.Read(Framed), new ImageDecodeFacts(ImageDecodeStatus.Decoded, 960, 600, "png"), request, AdmittedFraming()));
            AssertRefused(QualificationRefusal.UnsupportedLayout, JpegFacts.Decide(QualificationSpecimen.Read(Framed), new ImageDecodeFacts(ImageDecodeStatus.Decoded, 960, 600, "JPEG"), request, AdmittedFraming()));
            AssertRefused(QualificationRefusal.UnsupportedLayout, JpegFacts.Decide(QualificationSpecimen.Read(Framed), new ImageDecodeFacts(ImageDecodeStatus.Decoded, 960, 600, null), request, AdmittedFraming()));
        }

        [Fact]
        public void Decide_JudgesRuleAndBindingBeforeDecoderFacts()
        {
            ImageDecodeFacts image = QualificationSpecimen.Decoded(960, 600);
            QualificationRequest other = QualificationSpecimen.Request(RepresentationKind.Jpeg, QualificationSpecimen.Version, QualificationSpecimen.JpegRule, QualificationSpecimen.BindingOf(QualificationSpecimen.Bytes(0xFF, 0xD8, 0xFF, 0xD9)), QualificationSpecimen.Roomy);
            AssertRefused(QualificationRefusal.BindingMismatch, JpegFacts.Decide(QualificationSpecimen.Read(Framed), image, other, AdmittedFraming()));
            ContentBinding binding = QualificationSpecimen.BindingOf(Framed);
            AssertRefused(QualificationRefusal.UnsupportedRule, JpegFacts.Decide(QualificationSpecimen.Read(Framed), image, QualificationSpecimen.Request(RepresentationKind.Jpeg, "1", "mp4-mega-encoder-layout-v1", binding, QualificationSpecimen.Roomy), AdmittedFraming()));
            AssertRefused(QualificationRefusal.UnsupportedRule, JpegFacts.Decide(QualificationSpecimen.Read(Framed), image, QualificationSpecimen.Request(RepresentationKind.Mp4, "1", "jpeg-decoded-facts-v1", binding, QualificationSpecimen.Roomy), AdmittedFraming()));
            AssertRefused(QualificationRefusal.UnsupportedRule, JpegFacts.Decide(QualificationSpecimen.Read(Framed), image, QualificationSpecimen.Request(RepresentationKind.Jpeg, "0", "jpeg-decoded-facts-v1", binding, QualificationSpecimen.Roomy), AdmittedFraming()));
        }

        [Fact]
        public void BeforeDecode_JudgesShapeBindingAndFrame_LikeDecide()
        {
            byte[] within = Framed;
            AssertRefused(QualificationRefusal.UnsupportedRule, JpegFacts.BeforeDecode(null, QualificationSpecimen.Request(RepresentationKind.Jpeg, "1", "jpeg-decoded-facts", QualificationSpecimen.BindingOf(within), QualificationSpecimen.Roomy), AdmittedFraming()));
            AssertRefused(QualificationRefusal.BindingMismatch, JpegFacts.BeforeDecode(QualificationSpecimen.Read(within), QualificationSpecimen.Request(RepresentationKind.Jpeg, QualificationSpecimen.Bytes(0xFF, 0xD8, 0xFF, 0xD9)), AdmittedFraming()));
            byte[] open = QualificationSpecimen.Bytes(0xFF, 0xD8, 0xFF, 0xE0);
            AssertRefused(QualificationRefusal.Truncated, JpegFacts.BeforeDecode(QualificationSpecimen.Read(open), QualificationSpecimen.Request(RepresentationKind.Jpeg, open), new JpegFrameCheck(QualificationRefusal.Truncated, false, 0, 0)));
        }

        [Fact]
        public void Decide_CarriesTheSharedFramingRefusal_BeforeDecoderSuccess()
        {
            byte[][] candidates =
            {
                QualificationSpecimen.Bytes(0x00),
                QualificationSpecimen.Bytes(0xFF, 0xD8),
                QualificationSpecimen.Bytes(
                    0xFF, 0xD8, 0xFF, 0xC0, 0x00, 0x11, 0x08, 0x00, 0x28, 0x03, 0xC1, 0x03,
                    0x01, 0x22, 0x00, 0x02, 0x11, 0x01, 0x03, 0x11, 0x01,
                    0xFF, 0xDA, 0x00, 0x0C, 0x03, 0x01, 0x00, 0x02, 0x11, 0x03, 0x11, 0x00, 0x3F, 0x00,
                    0x55, 0xFF, 0xD9)
            };
            JpegFrameCheck[] checks =
            {
                new JpegFrameCheck(QualificationRefusal.Malformed, false, 0, 0),
                new JpegFrameCheck(QualificationRefusal.Truncated, false, 0, 0),
                new JpegFrameCheck(QualificationRefusal.OverBound, true, 961, 40)
            };
            for (int i = 0; i < candidates.Length; i++)
            {
                byte[] bytes = candidates[i];
                JpegFrameCheck framing = checks[i];
                QualificationRequest request = QualificationSpecimen.Request(RepresentationKind.Jpeg, bytes);
                AssertRefused(framing.Refusal,
                    JpegFacts.BeforeDecode(QualificationSpecimen.Read(bytes), request, framing));
                AssertRefused(framing.Refusal,
                    JpegFacts.Decide(QualificationSpecimen.Read(bytes), QualificationSpecimen.Decoded(961, 40),
                        request, framing));
            }
        }

        private static JpegFrameCheck AdmittedFraming()
        {
            return new JpegFrameCheck(QualificationRefusal.None, false, 0, 0);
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
