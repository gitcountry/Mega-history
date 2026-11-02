//◆ Checks qualification request shape and declared representation-rule identities before reads.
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

        //◇ the published identities are fixed literals, so a rename or a rule edit under the same id fails.
        [Fact]
        public void RepresentationRules_DeclareTheApprovedIdentities()
        {
            Assert.Equal("1", RepresentationRules.JpegV1Version);
            Assert.Equal("jpeg-decoded-facts-v1", RepresentationRules.JpegV1RuleId);
            Assert.Equal("1", RepresentationRules.Mp4V1Version);
            Assert.Equal("mp4-mega-encoder-layout-v1", RepresentationRules.Mp4V1RuleId);
        }

        [Fact]
        public void Check_AdmitsEachKind_OnlyUnderItsOwnIdentity()
        {
            RepresentationKind[] kinds = { RepresentationKind.Jpeg, RepresentationKind.Mp4 };
            foreach (RepresentationKind kind in kinds)
            {
                Assert.Null(RequestShape.Check(Request(kind, "1", QualificationSpecimen.RuleOf(kind), new ContentBinding(3, Digest), QualificationSpecimen.Roomy), kind));
                foreach (RepresentationKind other in kinds)
                {
                    if (other == kind) continue;
                    AssertRefused(QualificationRefusal.UnsupportedRule, RequestShape.Check(Request(kind, "1", QualificationSpecimen.RuleOf(other), new ContentBinding(3, Digest), QualificationSpecimen.Roomy), kind));
                    AssertRefused(QualificationRefusal.UnsupportedRule, RequestShape.Check(Request(other, "1", QualificationSpecimen.RuleOf(kind), new ContentBinding(3, Digest), QualificationSpecimen.Roomy), kind));
                }
                AssertRefused(QualificationRefusal.UnsupportedRule, RequestShape.Check(Request(kind, "2", QualificationSpecimen.RuleOf(kind), new ContentBinding(3, Digest), QualificationSpecimen.Roomy), kind));
                AssertRefused(QualificationRefusal.UnsupportedRule, RequestShape.Check(Request(kind, null, QualificationSpecimen.RuleOf(kind), new ContentBinding(3, Digest), QualificationSpecimen.Roomy), kind));
                AssertRefused(QualificationRefusal.UnsupportedRule, RequestShape.Check(Request(kind, "1", null, new ContentBinding(3, Digest), QualificationSpecimen.Roomy), kind));
                AssertRefused(QualificationRefusal.UnsupportedRule, RequestShape.Check(Request(kind, "1", QualificationSpecimen.RuleOf(kind).Replace("-v1", ""), new ContentBinding(3, Digest), QualificationSpecimen.Roomy), kind));
                AssertRefused(QualificationRefusal.UnsupportedRule, RequestShape.Check(Request(kind, "1", QualificationSpecimen.RuleOf(kind).ToUpperInvariant(), new ContentBinding(3, Digest), QualificationSpecimen.Roomy), kind));
            }
        }

        [Fact]
        public void Check_JudgesRuleThenBoundsThenBinding()
        {
            AssertRefused(QualificationRefusal.UnsupportedRule, RequestShape.Check(Request(RepresentationKind.Jpeg, "9", "x", null, null), RepresentationKind.Jpeg));
            AssertRefused(QualificationRefusal.OverBound, RequestShape.Check(Request(RepresentationKind.Jpeg, "1", "jpeg-decoded-facts-v1", null, null), RepresentationKind.Jpeg));
            AssertRefused(QualificationRefusal.BindingMismatch, RequestShape.Check(Request(RepresentationKind.Jpeg, "1", "jpeg-decoded-facts-v1", null, QualificationSpecimen.Roomy), RepresentationKind.Jpeg));
        }

        [Fact]
        public void Check_RefusesEveryUnsupportedKind_BeforeBoundsOrBinding()
        {
            foreach (RepresentationKind kind in new[] { (RepresentationKind)(-1), (RepresentationKind)2, (RepresentationKind)9 })
            {
                AssertRefused(QualificationRefusal.UnsupportedRule,
                    RequestShape.Check(Request(kind, "1", "jpeg-decoded-facts-v1", null, null), kind));
            }
        }

        [Fact]
        public void Check_RefusesOverBound_ForImpossibleCeilingsAndImageBounds()
        {
            ContentBinding three = new ContentBinding(3, Digest);
            AssertRefused(QualificationRefusal.OverBound, RequestShape.Check(Request(RepresentationKind.Jpeg, "1", "jpeg-decoded-facts-v1", three, new RepresentationBounds(-1, 1, 1)), RepresentationKind.Jpeg));
            AssertRefused(QualificationRefusal.OverBound, RequestShape.Check(Request(RepresentationKind.Jpeg, "1", "jpeg-decoded-facts-v1", three, new RepresentationBounds(2, 1, 1)), RepresentationKind.Jpeg));
            Assert.Null(RequestShape.Check(Request(RepresentationKind.Jpeg, "1", "jpeg-decoded-facts-v1", three, new RepresentationBounds(3, 1, 1)), RepresentationKind.Jpeg));
            Assert.Null(RequestShape.Check(Request(RepresentationKind.Jpeg, "1", "jpeg-decoded-facts-v1", new ContentBinding(0, "e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"), new RepresentationBounds(0, 1, 1)), RepresentationKind.Jpeg));
            RepresentationKind[] images = { RepresentationKind.Jpeg, RepresentationKind.Mp4 };
            foreach (RepresentationKind kind in images)
            {
                string rule = QualificationSpecimen.RuleOf(kind);
                Assert.Null(RequestShape.Check(Request(kind, "1", rule, three, new RepresentationBounds(3, 1, 1)), kind));
                AssertRefused(QualificationRefusal.OverBound, RequestShape.Check(Request(kind, "1", rule, three, new RepresentationBounds(3, 0, 600)), kind));
                AssertRefused(QualificationRefusal.OverBound, RequestShape.Check(Request(kind, "1", rule, three, new RepresentationBounds(3, 960, 0)), kind));
                AssertRefused(QualificationRefusal.OverBound, RequestShape.Check(Request(kind, "1", rule, three, new RepresentationBounds(3, -1, -1)), kind));
            }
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
                AssertRefused(QualificationRefusal.BindingMismatch, RequestShape.Check(Request(RepresentationKind.Jpeg, "1", "jpeg-decoded-facts-v1", binding, QualificationSpecimen.Roomy), RepresentationKind.Jpeg));
            }
        }

        private static QualificationRequest Request(RepresentationKind kind, string version, string rule, ContentBinding binding, RepresentationBounds bounds)
        {
            return QualificationSpecimen.Request(kind, version, rule, binding, bounds);
        }

        private static void AssertRefused(QualificationRefusal refusal, QualificationResult result)
        {
            Assert.NotNull(result);
            Assert.Equal(QualificationStatus.Refused, result.Status);
            Assert.Equal(refusal, result.Refusal);
            Assert.Null(result.Qualified);
        }
    }
}
