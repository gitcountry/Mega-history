//◆ Scope: Checks qualification request shape and the declared representation-rule identity.
//◆ Best-known arts: pure precondition tests; closed-value examples.
//◇ Minimal sufficiency: no byte I/O or decoder required.
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation;
using Xunit;

namespace Mega.Tests.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation
{
    public sealed class RequestShapeUnitTest
    {
        private const string Digest = "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad";

        //◆ BoundInference:
        //◆   From:       A literal comparison with the approved representation rule identifier.
        //◆   Warrants:   A change to the published identifier fails this test.
        //◆   LeavesOpen: A rule behavior change that keeps the same identifier.
        [Fact]
        public void RepresentationRules_DeclaresTheApprovedIdentity()
        {
            Assert.Equal("jpeg-decoded-facts-v1", RepresentationRules.JpegV1RuleId);
        }

        [Fact]
        public void Check_JudgesBoundsThenBinding()
        {
            AssertRefused(QualificationRefusal.OverBound, RequestShape.Check(Request(null, null)));
            AssertRefused(QualificationRefusal.BindingMismatch, RequestShape.Check(Request(null, QualificationSpecimen.Roomy)));
        }

        [Fact]
        public void Check_RefusesOverBound_ForImpossibleCeilingsAndImageBounds()
        {
            ContentBinding three = new ContentBinding(3, Digest);
            AssertRefused(QualificationRefusal.OverBound, RequestShape.Check(Request(three, new RepresentationBounds(-1, 1, 1))));
            AssertRefused(QualificationRefusal.OverBound, RequestShape.Check(Request(three, new RepresentationBounds(2, 1, 1))));
            Assert.Null(RequestShape.Check(Request(three, new RepresentationBounds(3, 1, 1))));
            Assert.Null(RequestShape.Check(Request(new ContentBinding(0, "e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"), new RepresentationBounds(0, 1, 1))));
            AssertRefused(QualificationRefusal.OverBound, RequestShape.Check(Request(three, new RepresentationBounds(3, 0, 600))));
            AssertRefused(QualificationRefusal.OverBound, RequestShape.Check(Request(three, new RepresentationBounds(3, 960, 0))));
            AssertRefused(QualificationRefusal.OverBound, RequestShape.Check(Request(three, new RepresentationBounds(3, -1, -1))));
        }

        [Fact]
        public void Check_RefusesBindingMismatch_ForAMissingOrNoncanonicalBinding()
        {
            ContentBinding[] wrong =
            {
                null,
                new ContentBinding(-1, Digest),
                new ContentBinding(3, null),
                new ContentBinding(3, ""),
                new ContentBinding(3, Digest.ToUpperInvariant()),
                new ContentBinding(3, Digest.Substring(1)),
                new ContentBinding(3, Digest + "0"),
                new ContentBinding(3, "g" + Digest.Substring(1)),
                new ContentBinding(3, " " + Digest.Substring(1)),
            };
            foreach (ContentBinding binding in wrong)
            {
                AssertRefused(QualificationRefusal.BindingMismatch, RequestShape.Check(Request(binding, QualificationSpecimen.Roomy)));
            }
        }

        private static QualificationRequest Request(ContentBinding binding, RepresentationBounds bounds)
        {
            return QualificationSpecimen.Request(binding, bounds);
        }

        private static void AssertRefused(QualificationRefusal refusal, QualificationResult result)
        {
            Assert.NotNull(result);
            Assert.Equal(QualificationStatus.Refused, result.Status);
            Assert.Equal(refusal, result.Refusal);
        }
    }
}
