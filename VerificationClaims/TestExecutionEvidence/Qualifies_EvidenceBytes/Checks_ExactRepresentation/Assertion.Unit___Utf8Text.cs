// ◆ Unit cases for Utf8Text: strict well-formedness at every Unicode Table 3-7 boundary, rule and binding first;
//   pure.
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation;
using Xunit;

namespace Mega.Tests.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation
{
    public sealed class Utf8TextUnitTest
    {
        // [Constraint] each specimen sits on one edge of Table 3-7: the lowest and highest byte of every lead range
        //   and of the narrowed second-byte ranges after E0, ED, F0 and F4; a BOM and empty text are well formed.
        [Fact]
        public void Decide_Qualifies_WellFormedTextAtEveryBoundary()
        {
            int[][] wellFormed =
            {
                new int[0],
                new[] { 0x00 }, new[] { 0x41, 0x7F },
                new[] { 0xC2, 0x80 }, new[] { 0xDF, 0xBF },
                new[] { 0xE0, 0xA0, 0x80 }, new[] { 0xE0, 0xBF, 0xBF },
                new[] { 0xE1, 0x80, 0x80 }, new[] { 0xEC, 0xBF, 0xBF },
                new[] { 0xED, 0x80, 0x80 }, new[] { 0xED, 0x9F, 0xBF },
                new[] { 0xEE, 0x80, 0x80 }, new[] { 0xEF, 0xBF, 0xBF },
                new[] { 0xEF, 0xBB, 0xBF, 0x41 },
                new[] { 0xF0, 0x90, 0x80, 0x80 }, new[] { 0xF0, 0xBF, 0xBF, 0xBF },
                new[] { 0xF1, 0x80, 0x80, 0x80 }, new[] { 0xF3, 0xBF, 0xBF, 0xBF },
                new[] { 0xF4, 0x80, 0x80, 0x80 }, new[] { 0xF4, 0x8F, 0xBF, 0xBF },
                new[] { 0x61, 0xC3, 0xA9, 0xE2, 0x82, 0xAC, 0xF0, 0x9F, 0x98, 0x80, 0x7A },
            };
            foreach (int[] values in wellFormed)
            {
                byte[] bytes = QualificationSpecimen.Bytes(values);
                QualificationResult result = Utf8Text.Decide(QualificationSpecimen.Read(bytes), QualificationSpecimen.Request(RepresentationKind.Utf8Text, bytes));
                Assert.Equal(QualificationStatus.Qualified, result.Status);
                Assert.Equal(QualificationRefusal.None, result.Refusal);
                Assert.Equal(RepresentationKind.Utf8Text, result.Qualified.Kind);
                Assert.Equal(bytes.Length, result.Qualified.Length);
                Assert.Equal(QualificationSpecimen.Sha256Hex(bytes), result.Qualified.Sha256);
                Assert.Equal(0, result.Qualified.Width);
                Assert.Equal(0, result.Qualified.Height);
                Assert.Equal("utf8-strict-v1", result.Qualified.RuleId);
            }
        }

        // [Constraint] text has no dimensions, so zero image bounds do not refuse it; empty text fits a zero ceiling.
        [Fact]
        public void Decide_Qualifies_UnderZeroImageBounds_AndEmptyTextUnderAZeroCeiling()
        {
            byte[] bytes = QualificationSpecimen.Bytes(0x61);
            QualificationResult result = Utf8Text.Decide(QualificationSpecimen.Read(bytes), QualificationSpecimen.Request(RepresentationKind.Utf8Text, bytes, new RepresentationBounds(1, 0, 0)));
            Assert.Equal(QualificationStatus.Qualified, result.Status);
            byte[] empty = new byte[0];
            QualificationResult nothing = Utf8Text.Decide(QualificationSpecimen.Read(empty), QualificationSpecimen.Request(RepresentationKind.Utf8Text, empty, new RepresentationBounds(0, 0, 0)));
            Assert.Equal(QualificationStatus.Qualified, nothing.Status);
            Assert.Equal(0, nothing.Qualified.Length);
        }

        [Fact]
        public void Decide_RefusesMalformed_ForEveryIllFormedEdge()
        {
            int[][] malformed =
            {
                new[] { 0x80 }, new[] { 0xBF }, new[] { 0x41, 0x80, 0x41 },
                new[] { 0xC0, 0x80 }, new[] { 0xC1, 0xBF },
                new[] { 0xE0, 0x80, 0x80 }, new[] { 0xE0, 0x9F, 0xBF },
                new[] { 0xED, 0xA0, 0x80 }, new[] { 0xED, 0xBF, 0xBF },
                new[] { 0xF0, 0x80, 0x80, 0x80 }, new[] { 0xF0, 0x8F, 0xBF, 0xBF },
                new[] { 0xF4, 0x90, 0x80, 0x80 }, new[] { 0xF5, 0x80, 0x80, 0x80 },
                new[] { 0xF8, 0x88, 0x80, 0x80, 0x80 }, new[] { 0xFE }, new[] { 0xFF },
                new[] { 0xC2, 0x41 }, new[] { 0xE1, 0x80, 0x41 }, new[] { 0xF1, 0x80, 0x80, 0xC0 },
                new[] { 0xC2, 0xC2, 0x80 },
                new[] { 0xE0, 0x80 },
            };
            foreach (int[] values in malformed)
            {
                byte[] bytes = QualificationSpecimen.Bytes(values);
                AssertRefused(QualificationRefusal.Malformed, Utf8Text.Decide(QualificationSpecimen.Read(bytes), QualificationSpecimen.Request(RepresentationKind.Utf8Text, bytes)));
            }
        }

        // [Constraint] Truncated only when every byte present so far is valid and the bytes end inside a sequence.
        [Fact]
        public void Decide_RefusesTruncated_WhenTheBytesEndInsideASequence()
        {
            int[][] truncated =
            {
                new[] { 0xC2 }, new[] { 0xE0, 0xA0 }, new[] { 0xE1 }, new[] { 0xED, 0x9F },
                new[] { 0xF0, 0x90, 0x80 }, new[] { 0xF4, 0x8F }, new[] { 0x61, 0x62, 0x63, 0xE2, 0x82 },
            };
            foreach (int[] values in truncated)
            {
                byte[] bytes = QualificationSpecimen.Bytes(values);
                AssertRefused(QualificationRefusal.Truncated, Utf8Text.Decide(QualificationSpecimen.Read(bytes), QualificationSpecimen.Request(RepresentationKind.Utf8Text, bytes)));
            }
        }

        [Fact]
        public void Decide_RefusesUnsupportedRule_BeforeLookingAtTheRead()
        {
            byte[] bytes = QualificationSpecimen.Bytes(0x61);
            ProducerBinding binding = QualificationSpecimen.BindingOf(bytes);
            QualificationRequest[] unsupported =
            {
                QualificationSpecimen.Request(RepresentationKind.Utf8Text, "2", "utf8-strict-v1", binding, QualificationSpecimen.Roomy),
                QualificationSpecimen.Request(RepresentationKind.Utf8Text, null, "utf8-strict-v1", binding, QualificationSpecimen.Roomy),
                QualificationSpecimen.Request(RepresentationKind.Utf8Text, "1", "utf8-lenient", binding, QualificationSpecimen.Roomy),
                QualificationSpecimen.Request(RepresentationKind.Utf8Text, "1", "utf8-strict", binding, QualificationSpecimen.Roomy),
                QualificationSpecimen.Request(RepresentationKind.Utf8Text, "1", null, binding, QualificationSpecimen.Roomy),
                QualificationSpecimen.Request(RepresentationKind.Utf8Text, "1", "jpeg-decoded-facts-v1", binding, QualificationSpecimen.Roomy),
                QualificationSpecimen.Request(RepresentationKind.Jpeg, "1", "utf8-strict-v1", binding, QualificationSpecimen.Roomy),
            };
            foreach (QualificationRequest request in unsupported)
            {
                AssertRefused(QualificationRefusal.UnsupportedRule, Utf8Text.Decide(QualificationSpecimen.Read(bytes), request));
                AssertRefused(QualificationRefusal.UnsupportedRule, Utf8Text.Decide(null, request));
            }
        }

        // [Constraint] broken bytes the producer did not bind are a binding mismatch, not a text defect.
        [Fact]
        public void Decide_JudgesTheBindingBeforeTheText()
        {
            byte[] broken = QualificationSpecimen.Bytes(0xC0, 0x80);
            QualificationRequest request = QualificationSpecimen.Request(RepresentationKind.Utf8Text, QualificationSpecimen.Version, QualificationSpecimen.Utf8TextRule, QualificationSpecimen.BindingOf(QualificationSpecimen.Bytes(0x41, 0x42)), QualificationSpecimen.Roomy);
            AssertRefused(QualificationRefusal.BindingMismatch, Utf8Text.Decide(QualificationSpecimen.Read(broken), request));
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
