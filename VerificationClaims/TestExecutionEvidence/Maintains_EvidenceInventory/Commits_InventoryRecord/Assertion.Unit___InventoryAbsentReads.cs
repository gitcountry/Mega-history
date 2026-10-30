// ◆ An uncreated inventory answers Absent only when nothing recorded is expected; its payload read stays Missing.
using System;
using System.Threading;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Xunit;

namespace Mega.Tests.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    public sealed class InventoryAbsentReadsUnitTest
    {
        [Fact]
        public void AnUncreatedInventory_IsAbsentOnlyWithoutAnExpectedRecord_AndItsPayloadReadStaysMissing()
        {
            using (var p = new InventoryCodecProbe())
            {
                var reader = new InventoryCommitter(null, null, null, null, null, null, p.Store, p.Clock,
                    new SourceReadAdmissionLimits(4, 16L << 20, 80L << 20, 4L << 20, TimeSpan.FromSeconds(30)));
                var item = new EvidenceReference(p.Binding.ExecutionId, "item-1", 2, "item-1-r2", 10, new string('a', 64));
                var job = new JobRef(p.Binding.ExecutionId, "job-1", "trigger-1", 3);
                var genesis = new InventoryReadExpectation(new InventoryReadPin(p.Binding, 0, 0, InventoryFormat.GenesisDigest), 0);
                foreach (EvidenceReadSelection open in new[] { EvidenceReadSelection.ForSummary(), EvidenceReadSelection.ForProducers(),
                    EvidenceReadSelection.ForItems(), EvidenceReadSelection.ForJobs(), EvidenceReadSelection.ForGaps(),
                    EvidenceReadSelection.ForOpenCleanup(), EvidenceReadSelection.ForJobCleanup(job) })
                    foreach (InventoryReadExpectation nothing in new[] { null, new InventoryReadExpectation(null, 0), genesis })
                    {
                        EvidenceAnswer absent = Read(reader, p, open, nothing);
                        Assert.Equal(EvidenceReadStatus.Absent, absent.Status); Assert.Null(absent.Page); Assert.Null(absent.Progress);
                    }
                foreach (EvidenceReadSelection named in new[] { EvidenceReadSelection.ForItem(item), EvidenceReadSelection.ForItemUses(item),
                    EvidenceReadSelection.ForJob(job) })
                    Expected(Read(reader, p, named, null));
                Expected(Read(reader, p, EvidenceReadSelection.ForSummary(), new InventoryReadExpectation(null, 1)));
                Expected(Read(reader, p, EvidenceReadSelection.ForSummary(),
                    new InventoryReadExpectation(new InventoryReadPin(p.Binding, 1, 64, new string('b', 64)), 0)));
                // A payload's own law keeps an unrecorded item Missing, as on a present inventory whose items are known.
                PayloadAnswer payload = reader.ReadPayload(new PayloadRequest(p.Binding, item, 0, 10, p.Cut), CancellationToken.None);
                Assert.Equal(PayloadStatus.Missing, payload.Status); Assert.Equal(RetainedDataUnavailableReason.None, payload.Unavailable);
                Assert.True(payload.Bytes.IsDefaultOrEmpty);
                Assert.False(System.IO.File.Exists(p.Log));
            }
        }

        private static EvidenceAnswer Read(InventoryCommitter reader, InventoryCodecProbe p, EvidenceReadSelection selection,
            InventoryReadExpectation expected)
        {
            return reader.ReadEvidence(new ReadEvidenceRequest(p.Binding, expected, selection, 0, new SourceReadPageBudget(1, 1L << 20),
                new SourceReadWorkBudget(16L << 20), null, p.Cut), CancellationToken.None);
        }

        private static void Expected(EvidenceAnswer answer)
        {
            Assert.Equal(EvidenceReadStatus.Unavailable, answer.Status); Assert.Equal(SourceReadIssue.ExpectedDataMissing, answer.Issue);
            Assert.Null(answer.Page); Assert.Null(answer.Progress);
        }
    }
}
