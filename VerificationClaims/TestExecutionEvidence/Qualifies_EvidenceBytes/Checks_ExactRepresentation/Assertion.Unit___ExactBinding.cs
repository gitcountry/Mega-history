//◆ Checks read outcomes, byte bounds, producer length and digest binding.
//◆ Best-known arts: pure-function boundary tests; independent expected values.
//◇ Minimal sufficiency: no storage mechanism needed.
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation;
using Xunit;

namespace Mega.Tests.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation
{
    public sealed class ExactBindingUnitTest
    {
        //◇ the FIPS 180-2 SHA-256 test vector for "abc", written out, so the digest and its lowercase
        //◇  hex form are checked against an independent value.
        private const string AbcSha256 = "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad";
        private static readonly byte[] Abc = { 0x61, 0x62, 0x63 };

        [Fact]
        public void Check_EstablishesBytes_WhenLengthAndPublishedDigestMatch()
        {
            QualificationRequest request = BoundRequest(new ContentBinding(3, AbcSha256), QualificationSpecimen.Roomy);
            Assert.Null(ExactBinding.Check(QualificationSpecimen.Read(Abc), request));
        }

        [Fact]
        public void Check_RefusesBindingMismatch_ForAnotherDigestFormLengthOrNoBinding()
        {
            ContentBinding[] wrong =
            {
                new ContentBinding(3, AbcSha256.ToUpperInvariant()),
                new ContentBinding(3, "ca7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad"),
                new ContentBinding(3, AbcSha256 + " "),
                new ContentBinding(3, null),
                new ContentBinding(2, AbcSha256),
                new ContentBinding(4, AbcSha256),
                null,
            };
            foreach (ContentBinding binding in wrong)
            {
                AssertRefused(QualificationRefusal.BindingMismatch, ExactBinding.Check(QualificationSpecimen.Read(Abc), BoundRequest(binding, QualificationSpecimen.Roomy)));
            }
        }

        [Fact]
        public void Check_RefusesBindingMismatch_WhenOneByteOfTheCandidateDiffers()
        {
            byte[] candidate = { 0x61, 0x62, 0x64 };
            AssertRefused(QualificationRefusal.BindingMismatch, ExactBinding.Check(QualificationSpecimen.Read(candidate), BoundRequest(new ContentBinding(3, AbcSha256), QualificationSpecimen.Roomy)));
        }

        [Fact]
        public void Check_RefusesOverBound_OnlyAboveMaxBytes_AndBeforeTheBinding()
        {
            ContentBinding binding = new ContentBinding(3, AbcSha256);
            Assert.Null(ExactBinding.Check(QualificationSpecimen.Read(Abc), BoundRequest(binding, new RepresentationBounds(3, 0, 0))));
            AssertRefused(QualificationRefusal.OverBound, ExactBinding.Check(QualificationSpecimen.Read(Abc), BoundRequest(binding, new RepresentationBounds(2, 0, 0))));
            AssertRefused(QualificationRefusal.OverBound, ExactBinding.Check(QualificationSpecimen.Read(Abc), BoundRequest(new ContentBinding(9, "00"), new RepresentationBounds(2, 0, 0))));
            AssertRefused(QualificationRefusal.OverBound, ExactBinding.Check(QualificationSpecimen.Read(Abc), BoundRequest(binding, null)));
        }

        [Fact]
        public void Check_MapsEveryReadOutcome_WithoutClaimingADefect()
        {
            QualificationRequest request = BoundRequest(new ContentBinding(3, AbcSha256), QualificationSpecimen.Roomy);
            AssertAnswer(QualificationStatus.Refused, QualificationRefusal.OverBound, ExactBinding.Check(new CandidateRead(CandidateReadStatus.OverBound, null, 0), request));
            AssertAnswer(QualificationStatus.Unavailable, QualificationRefusal.Changed, ExactBinding.Check(new CandidateRead(CandidateReadStatus.Changed, Abc, 3), request));
            AssertAnswer(QualificationStatus.Expired, QualificationRefusal.None, ExactBinding.Check(new CandidateRead(CandidateReadStatus.Expired, Abc, 3), request));
            AssertAnswer(QualificationStatus.Unavailable, QualificationRefusal.None, ExactBinding.Check(new CandidateRead(CandidateReadStatus.Unavailable, null, 0), request));
            AssertAnswer(QualificationStatus.Unavailable, QualificationRefusal.None, ExactBinding.Check(null, request));
            AssertAnswer(QualificationStatus.Unavailable, QualificationRefusal.None, ExactBinding.Check(new CandidateRead(CandidateReadStatus.Read, null, 3), request));
            AssertAnswer(QualificationStatus.Unavailable, QualificationRefusal.None, ExactBinding.Check(new CandidateRead(CandidateReadStatus.Read, Abc, 4), request));
        }

        private static QualificationRequest BoundRequest(ContentBinding binding, RepresentationBounds bounds)
        {
            return QualificationSpecimen.Request(RepresentationKind.Jpeg, QualificationSpecimen.Version, QualificationSpecimen.JpegRule, binding, bounds);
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
