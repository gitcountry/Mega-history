//◆ Scope: Checks qualification from supplied decoder facts and the request's declared dimension bounds.
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation;
using Xunit;

namespace Mega.Tests.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation
{
    //◆ Scope:
    //◆   Covers:     Translation of measured decoder facts into a qualification answer.
    //◆   Excludes:   Request shape, exact binding and framing admission, judged once at the Protocol's pre-decode
    //◆               boundary and proved there.
    public sealed class JpegFactsUnitTest
    {
        private static readonly byte[] Framed = QualificationSpecimen.Bytes(0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x06, 0x4A, 0x46, 0x49, 0x46, 0xFF, 0xD9);

        [Fact]
        public void Decide_Qualifies_WhenTheDecoderFactsStandWithinTheBounds()
        {
            QualificationResult result = JpegFacts.Decide(QualificationSpecimen.Decoded(960, 600), QualificationSpecimen.Request(Framed));
            Assert.Equal(QualificationStatus.Qualified, result.Status);
            Assert.Equal(QualificationRefusal.None, result.Refusal);
        }

        [Fact]
        public void Decide_RefusesOverBound_OnlyAboveEitherMaximum()
        {
            var bounds = new RepresentationBounds(1024, 960, 600);
            QualificationRequest request = QualificationSpecimen.Request(Framed, bounds);
            Assert.Equal(QualificationStatus.Qualified, JpegFacts.Decide(QualificationSpecimen.Decoded(960, 600), request).Status);
            Assert.Equal(QualificationStatus.Qualified, JpegFacts.Decide(QualificationSpecimen.Decoded(1, 1), request).Status);
            AssertRefused(QualificationRefusal.OverBound, JpegFacts.Decide(QualificationSpecimen.Decoded(961, 600), request));
            AssertRefused(QualificationRefusal.OverBound, JpegFacts.Decide(QualificationSpecimen.Decoded(960, 601), request));
            AssertRefused(QualificationRefusal.OverBound, JpegFacts.Decide(QualificationSpecimen.Decoded(1, 1), QualificationSpecimen.Request(Framed, new RepresentationBounds(1024, 0, 0))));
        }

        [Fact]
        public void Decide_RefusesMalformed_ForZeroDimensionsOrUndecodableBytes()
        {
            QualificationRequest request = QualificationSpecimen.Request(Framed);
            AssertRefused(QualificationRefusal.Malformed, JpegFacts.Decide(QualificationSpecimen.Decoded(0, 600), request));
            AssertRefused(QualificationRefusal.Malformed, JpegFacts.Decide(QualificationSpecimen.Decoded(960, 0), request));
            AssertRefused(QualificationRefusal.Malformed, JpegFacts.Decide(new ImageDecodeFacts(ImageDecodeStatus.Undecodable, 0, 0, null), request));
        }

        [Fact]
        public void Decide_ClaimsNoDefect_WhenTheDecoderEstablishedNoFacts()
        {
            QualificationRequest request = QualificationSpecimen.Request(Framed);
            AssertAnswer(QualificationStatus.Unavailable, JpegFacts.Decide(null, request));
            AssertAnswer(QualificationStatus.Unavailable, JpegFacts.Decide(new ImageDecodeFacts(ImageDecodeStatus.Unavailable, 960, 600, "jpeg"), request));
            AssertAnswer(QualificationStatus.Unavailable, JpegFacts.Decide(new ImageDecodeFacts(ImageDecodeStatus.Busy, 960, 600, "jpeg"), request));
            AssertAnswer(QualificationStatus.Expired, JpegFacts.Decide(new ImageDecodeFacts(ImageDecodeStatus.Expired, 960, 600, "jpeg"), request));
            AssertAnswer(QualificationStatus.Pending, JpegFacts.Decide(new ImageDecodeFacts(ImageDecodeStatus.Unfinished, 960, 600, "jpeg"), request));
        }

        [Fact]
        public void Decide_RefusesUnsupportedLayout_WhenTheDecoderIdentifiedAnotherFormat()
        {
            QualificationRequest request = QualificationSpecimen.Request(Framed);
            AssertRefused(QualificationRefusal.UnsupportedLayout, JpegFacts.Decide(new ImageDecodeFacts(ImageDecodeStatus.Decoded, 960, 600, "png"), request));
            AssertRefused(QualificationRefusal.UnsupportedLayout, JpegFacts.Decide(new ImageDecodeFacts(ImageDecodeStatus.Decoded, 960, 600, "JPEG"), request));
            AssertRefused(QualificationRefusal.UnsupportedLayout, JpegFacts.Decide(new ImageDecodeFacts(ImageDecodeStatus.Decoded, 960, 600, null), request));
        }

        private static void AssertRefused(QualificationRefusal refusal, QualificationResult result)
        {
            Assert.NotNull(result);
            Assert.Equal(QualificationStatus.Refused, result.Status);
            Assert.Equal(refusal, result.Refusal);
        }

        private static void AssertAnswer(QualificationStatus status, QualificationResult result)
        {
            Assert.NotNull(result);
            Assert.Equal(status, result.Status);
            Assert.Equal(QualificationRefusal.None, result.Refusal);
        }
    }
}
