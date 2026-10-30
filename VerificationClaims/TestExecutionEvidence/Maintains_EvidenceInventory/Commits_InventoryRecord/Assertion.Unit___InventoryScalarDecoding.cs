// ◆ Independently placed existing row bytes exercise bounded UTF-16 graphs and typed scalar decoding.
using System;
using System.IO;
using System.Text;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Xunit;

namespace Mega.Tests.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    public sealed class InventoryScalarDecodingUnitTest
    {
        [Fact]
        public void ParentPrefix_HoldsOnlyOriginalHeaderAndCount_WhileChildrenAndTrailerRemainUnqualified()
        {
            byte[] prefix = Bytes(w =>
            {
                Flag(w, true); Flag(w, true); Text(w, "Exec-1"); Text(w, "item-7"); w.Write(9L);
                Text(w, "generation-7"); w.Write(31L); Text(w, new string('a', 64));
                Flag(w, false); Flag(w, false); Flag(w, true); w.Write(1000000000);
            });
            InventoryScalarShape shape;
            InventoryScalarDecoding decoded1 = InventoryFormat.DecodeParentPrefixScalar(prefix, 0, prefix.Length,
                prefix.Length + 1000000000L + 2, 65536, 7);
            shape = decoded1.Shape;
            InventoryParentPrefix actual = decoded1.Parent;
            Assert.Equal(InventoryScalarStatus.Valid, shape.Status);
            Assert.Equal(prefix.Length, shape.EncodedBytes);
            Assert.Equal(1000000000, actual.UseCount);
            Assert.Equal("item-7", actual.Item.ItemId);
            Assert.Null(actual.Producer); Assert.Null(actual.Occurrence);
            Assert.True(shape.DecodeBytes < 65536);
            // [Constraint] no ItemSummary/use-list/complete-parent fact is fabricated from this prefix alone.
            byte[] trailer = { 1, 0 };
            InventoryScalarDecoding decoded2 = InventoryFormat.DecodeItemEndScalar(trailer, 0, 2, 2, 65536, 7);
            shape = decoded2.Shape;
            InventoryItemEnd end = decoded2.ItemEnd;
            Assert.Equal(InventoryScalarStatus.Valid, shape.Status);
            Assert.True(end.RetirementMarked); Assert.False(end.DeletionEstablished);
            byte[] invalid = { 1, 2 };
            InventoryScalarDecoding decoded3 = InventoryFormat.DecodeItemEndScalar(invalid, 0, 2, 2, 65536, 7);
            shape = decoded3.Shape;
            Assert.Null(decoded3.ItemEnd);
            Assert.Equal(InventoryScalarStatus.Corrupt, shape.Status);
        }

        [Fact]
        public void ParentPrefix_MissingAndPresentEmptyCountsRemainDistinct_AndEachOriginalUseDecodesSeparately()
        {
            foreach (bool present in new[] { false, true })
            {
                byte[] prefix = Bytes(w =>
                { Flag(w, true); Flag(w, false); Flag(w, false); Flag(w, false); Flag(w, present); if (present) w.Write(0); });
                InventoryScalarShape shape;
                InventoryScalarDecoding decoded4 = InventoryFormat.DecodeParentPrefixScalar(prefix, 0, prefix.Length,
                    prefix.Length + 2, 65536, 7);
                shape = decoded4.Shape;
                InventoryParentPrefix value = decoded4.Parent;
                Assert.Equal(InventoryScalarStatus.Valid, shape.Status);
                Assert.Equal(present ? 0 : -1, value.UseCount);
            }
            byte[] first = Bytes(w =>
            {
                Flag(w, true); w.Write((int)ItemRole.VideoInput); w.Write((int)EvidenceRequirement.Optional);
                Flag(w, false); Text(w, "window\uD800"); Flag(w, true); w.Write((int)TriggerClass.ContinuedFailure);
            });
            byte[] second = { 0 };
            byte[] children = new byte[first.Length + second.Length];
            Array.Copy(first, children, first.Length); Array.Copy(second, 0, children, first.Length, 1);
            InventoryScalarShape a, b;
            InventoryScalarDecoding decoded5 = InventoryFormat.DecodeUseScalar(children, 0, children.Length, children.Length,
                65536, 7);
            a = decoded5.Shape;
            ItemUse original = decoded5.Use;
            Assert.Equal(InventoryScalarStatus.Valid, a.Status);
            Assert.Equal(first.Length, a.EncodedBytes);
            Assert.Equal("window\uD800", original.WindowId);
            Assert.Equal(EvidenceRequirement.Optional, original.Requirement);
            Assert.Equal(TriggerClass.ContinuedFailure, original.TriggerClass);
            InventoryScalarDecoding decoded6 = InventoryFormat.DecodeUseScalar(children, a.EncodedBytes, 1, 1, 65536, 7);
            b = decoded6.Shape;
            Assert.Null(decoded6.Use);
            Assert.Equal(InventoryScalarStatus.Valid, b.Status);
            Assert.Equal(1, b.EncodedBytes);
        }

        [Fact]
        public void Producer_ThreeMiRawCodeUnitsHaveCapacityThenHealthyTypedProgress_WithExactRetirementOrigin()
        {
            string id = new string('\uD800', 3 * 1024 * 1024);
            byte[] bytes = Bytes(w =>
            {
                Flag(w, true); Producer(w, id); w.Write((int)ProducerStanding.Retired);
                Flag(w, true); w.Write((int)GrantPurpose.Recovery);
            });
            Assert.True(bytes.Length > 6 * 1024 * 1024);
            InventoryScalarShape shape;
            InventoryScalarDecoding decoded7 = InventoryFormat.DecodeProducerScalar(bytes, 0, bytes.Length, bytes.Length,
                1024 * 1024, 7);
            shape = decoded7.Shape;
            Assert.Null(decoded7.Producer);
            Assert.Equal(InventoryScalarStatus.Capacity, shape.Status);
            InventoryScalarDecoding decoded8 = InventoryFormat.DecodeProducerScalar(bytes, 0, bytes.Length, bytes.Length,
                32 * 1024 * 1024, 7);
            shape = decoded8.Shape;
            ProducerSummary actual = decoded8.Producer;
            Assert.Equal(InventoryScalarStatus.Valid, shape.Status);
            Assert.Equal(bytes.Length, shape.EncodedBytes);
            Assert.Equal(id, actual.Producer.ProducerId);
            Assert.Equal("Exec-1", actual.Producer.ExecutionId);
            Assert.Equal(17L, actual.Producer.Generation);
            Assert.Equal(EvidenceSourceKind.ResourceSeries, actual.Producer.Source);
            Assert.Equal(ProducerStanding.Retired, actual.Standing);
            Assert.Equal(GrantPurpose.Recovery, actual.RetiredBy);
            long exact = shape.DecodeBytes;
            InventoryScalarDecoding decoded9 = InventoryFormat.DecodeProducerScalar(bytes, 0, bytes.Length, bytes.Length,
                exact - 1, 7);
            shape = decoded9.Shape;
            Assert.Null(decoded9.Producer);
            Assert.Equal(InventoryScalarStatus.Capacity, shape.Status);
            InventoryScalarDecoding decoded10 = InventoryFormat.DecodeProducerScalar(bytes, 0, bytes.Length, bytes.Length,
                exact, 7);
            shape = decoded10.Shape;
            Assert.NotNull(decoded10.Producer);
        }

        [Fact]
        public void Gap_OneMiStageAndThreeMiDiagnosticsKeepNullEmptyClassAndRequirement_AtAdequateAdmission()
        {
            string stage = new string('\0', 1024 * 1024), diagnostic = new string('\uDC00', 3 * 1024 * 1024);
            byte[] bytes = Bytes(w =>
            {
                Flag(w, true); Text(w, "gap-1"); Flag(w, true);
                w.Write((int)EvidenceSourceKind.BrowserDiagnostics); w.Write((int)EvidenceRequirement.Required);
                Flag(w, true); w.Write((int)TriggerClass.EvidenceDegradation);
                w.Write((int)EvidenceRequirement.Optional); w.Write((int)GapKind.Degraded);
                Text(w, stage); Flag(w, false); Flag(w, false); Text(w, diagnostic);
            });
            InventoryScalarShape shape;
            InventoryScalarDecoding decoded11 = InventoryFormat.DecodeGapScalar(bytes, 0, bytes.Length, bytes.Length, 1024 * 1024,
                7);
            shape = decoded11.Shape;
            Assert.Null(decoded11.Gap);
            Assert.Equal(InventoryScalarStatus.Capacity, shape.Status);
            InventoryScalarDecoding decoded12 = InventoryFormat.DecodeGapScalar(bytes, 0, bytes.Length, bytes.Length,
                64 * 1024 * 1024, 7);
            shape = decoded12.Shape;
            EvidenceGap actual = decoded12.Gap;
            Assert.Equal(InventoryScalarStatus.Valid, shape.Status);
            Assert.Equal(stage, actual.Stage);
            Assert.Equal(diagnostic, actual.Diagnostics);
            Assert.Null(actual.From); Assert.Null(actual.To);
            Assert.Equal(EvidenceRequirement.Optional, actual.Requirement);
            Assert.Equal(EvidenceRequirement.Required, actual.Obligation.Requirement);
            Assert.Equal(TriggerClass.EvidenceDegradation, actual.Obligation.TriggerClass);
            Assert.Equal(bytes.Length, shape.EncodedBytes);
        }

        [Fact]
        public void Job_SpecificationExtentAndAttemptCountersAreNotShortenedOrReadAsAnAdjacentField()
        {
            byte[] bytes = Bytes(w =>
            {
                Flag(w, true);
                Flag(w, true); Text(w, "Exec-1"); Text(w, "job-1"); Text(w, "trigger-1"); w.Write(9L);
                Producer(w, "producer"); w.Write((int)TriggerClass.BlockingFailure);
                w.Write((int)JobDisposition.Pending); w.Write((int)PendingReason.Paused);
                // [Constraint] an absent verified output and failure, then present empty windows.
                Flag(w, false); Flag(w, false);
                Flag(w, true); w.Write(0);
                Flag(w, true); w.Write(640); w.Write(480); w.Write(30); w.Write(700000);
                w.Write(9000000L); w.Write(3); w.Write(6000000L); w.Write(7);
                Flag(w, true); w.Write(0); w.Write(0); w.Write(int.MaxValue); Flag(w, false); Flag(w, false);
            });
            InventoryScalarShape shape;
            InventoryScalarDecoding decoded13 = InventoryFormat.DecodeJobScalar(bytes, 0, bytes.Length, bytes.Length, 65536,
                7);
            shape = decoded13.Shape;
            JobSummary actual = decoded13.Job;
            Assert.Equal(InventoryScalarStatus.Valid, shape.Status);
            Assert.Equal(bytes.Length, shape.EncodedBytes);
            Assert.Equal("job-1", actual.Job.JobId);
            Assert.Equal(640, actual.Specification.Width);
            Assert.Equal(6000000L, actual.Specification.QueueBytes);
            Assert.Equal(7, actual.Specification.MaxVideoJobs);
            Assert.Equal(int.MaxValue, actual.Attempts.DeferralsBeforeFirstAttempt);
            Assert.Empty(actual.Windows);
            Assert.False(actual.Windows.IsDefault);
            Assert.Null(actual.Attempts.Latest);
        }

        [Fact]
        public void Scalar_FragmentsAreNotFacts_NullStillNeedsControlAdmission_AndTheLastQualificationKindSurvives()
        {
            byte[] bytes = Bytes(w =>
            { Flag(w, true); Text(w, "item-1"); w.Write((int)CandidateKind.Utf8Text); Text(w, ""); });
            InventoryScalarShape shape;
            for (int count = 0; count < bytes.Length; count++)
            {
                InventoryScalarDecoding decoded14 = InventoryFormat.DecodeQualificationScalar(bytes, 0, count, bytes.Length,
                    65536, 7);
                shape = decoded14.Shape;
                Assert.Null(decoded14.Qualification);
                Assert.Equal(InventoryScalarStatus.NeedMore, shape.Status);
                Assert.InRange(shape.NeededBytes, count + 1L, bytes.Length);
            }
            InventoryScalarDecoding decoded15 = InventoryFormat.DecodeQualificationScalar(bytes, 0, bytes.Length,
                bytes.Length, 65536, 7);
            shape = decoded15.Shape;
            ItemQualification actual = decoded15.Qualification;
            Assert.Equal(InventoryScalarStatus.Valid, shape.Status);
            Assert.Equal(CandidateKind.Utf8Text, actual.Kind);
            Assert.Equal("", actual.RuleId);
            byte[] absent = { 0 };
            InventoryScalarDecoding decoded16 = InventoryFormat.DecodeProducerScalar(absent, 0, 1, 1, 0, 7);
            shape = decoded16.Shape;
            Assert.Null(decoded16.Producer);
            Assert.Equal(InventoryScalarStatus.Capacity, shape.Status);
            InventoryScalarDecoding decoded17 = InventoryFormat.DecodeProducerScalar(absent, 0, 1, 1, 65536, 7);
            shape = decoded17.Shape;
            Assert.Null(decoded17.Producer);
            Assert.Equal(InventoryScalarStatus.Valid, shape.Status);
            byte[] bad = { 2 };
            InventoryScalarDecoding decoded18 = InventoryFormat.DecodeProducerScalar(bad, 0, 1, 1, 65536, 7);
            shape = decoded18.Shape;
            Assert.Null(decoded18.Producer);
            Assert.Equal(InventoryScalarStatus.Corrupt, shape.Status);
        }

        // [Constraint] field placements follow this unit's original private row grammar. Expected DTO fields above
        //   are independent inputs, not decoded values fed back into an oracle or a replacement subject.
        private static byte[] Bytes(Action<BinaryWriter> write)
        {
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream, new UTF8Encoding(false, true), true))
            { write(writer); writer.Flush(); return stream.ToArray(); }
        }
        private static void Flag(BinaryWriter writer, bool value) { writer.Write(value ? (byte)1 : (byte)0); }
        private static void Text(BinaryWriter writer, string text)
        {
            Flag(writer, text != null);
            if (text == null) return;
            writer.Write(text.Length);
            for (int i = 0; i < text.Length; i++) writer.Write((ushort)text[i]);
        }
        private static void Producer(BinaryWriter writer, string id)
        { Flag(writer, true); Text(writer, "Exec-1"); Text(writer, id); writer.Write((int)EvidenceSourceKind.ResourceSeries); writer.Write(17L); }
    }
}
