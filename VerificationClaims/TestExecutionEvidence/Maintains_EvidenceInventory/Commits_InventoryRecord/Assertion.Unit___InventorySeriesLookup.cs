// ◆ Exact batch retry facts from the same bounded series scanner, after all pinned bytes have qualified.
using System;
using System.Collections.Immutable;
using System.IO;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord;
using Mega.Tests.TestFacilities.Controls_TestTime;
using Xunit;

namespace Mega.Tests.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    public sealed class InventorySeriesLookupUnitTest
    {
        private static InventoryDelta Delta(ProducerRef producer, int count, SeriesStep step)
        {
            return new InventoryDelta(producer == null ? ImmutableArray<ProducerSummary>.Empty :
                ImmutableArray.Create(new ProducerSummary(producer, ProducerStanding.Registered, null)),
                ImmutableArray<ItemSummary>.Empty, ImmutableArray<ItemQualification>.Empty, ImmutableArray<EvidenceGap>.Empty,
                count, ImmutableArray<JobSummary>.Empty, null, null, ImmutableArray<CleanupDuty>.Empty, step);
        }
        private static SeriesTail Populate(InventoryStore store, WriterGrant grant, MonotonicCut cut, out byte[] firstBody)
        {
            ExecutionBinding binding = grant.Binding;
            ProducerRef producer = SeriesSpecimen.Producer();
            var empty = new InventoryHead(0, 0, InventoryFormat.GenesisDigest);
            InventoryCommit committed = store.Commit(grant, binding, empty,
                InventoryFormat.EncodeFrame(binding, 1, Delta(producer, 0, null), empty.TailDigest), cut, CancellationToken.None);
            Assert.Equal(InventoryCommitStatus.Committed, committed.Status);
            InventoryHead head = committed.Head;
            string previous = InventoryFormat.SeriesGenesis(binding);
            long end = 0;
            firstBody = null;
            for (int batch = 0; batch < 2; batch++)
            {
                ImmutableArray<MachineSample> samples = ImmutableArray.Create(batch == 0 ? SeriesSpecimen.Bare() : SeriesSpecimen.Sample(2));
                byte[] body = InventoryFormat.EncodeSeriesBody(producer, 4 + batch, samples);
                if (batch == 0) firstBody = body;
                byte[] record = InventoryFormat.EncodeSeriesRecord(head.Revision + 1, batch, batch, 1, previous, body);
                Assert.Equal(InventoryCommitStatus.Committed, store.AppendSeries(grant, binding, head, end, record, cut, CancellationToken.None));
                end += record.Length; previous = InventoryFormat.SeriesRecordDigest(record);
                committed = store.Commit(grant, binding, head, InventoryFormat.EncodeFrame(binding, head.Revision + 1,
                    Delta(null, 1, new SeriesStep(end, previous)), head.TailDigest), cut, CancellationToken.None);
                Assert.Equal(InventoryCommitStatus.Committed, committed.Status);
                head = committed.Head;
            }
            return new SeriesTail(end, 2, previous, head.Revision);
        }

        [Fact]
        public void BatchLookup_WithholdsEarlyMatchUntilTheCompletePinnedPrefix_AndDistinguishesExactAbsenceAfterRestoration()
        {
            using (var root = new OwnedInventoryRoot())
            {
                var clock = new UndeliveredTimerClock(); var tail = new ScriptedWriteTail();
                var store = new InventoryStore(root.Root, tail, clock);
                ExecutionBinding binding = InventorySpecimen.Binding(root.Path);
                var grant = new WriterGrant(binding, "holder", 1, "fence", GrantPurpose.Live);
                var cut = new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromSeconds(30));
                byte[] firstBody;
                SeriesTail accepted = Populate(store, grant, cut, out firstBody);
                var pin = new SampleSeriesReference(2, accepted.Digest, accepted.Revision);
                var query = new SeriesBatchQuery(SeriesSpecimen.Producer(execution: "EXEC-1"), 4);
                // [Constraint] experimental small native fixture allowances, independent of any shipping profile.
                StoredSeriesPage healthy = store.ReadSeriesPage(binding, accepted.End, pin, true, 0, 0,
                    1L << 20, 256L << 10, cut, CancellationToken.None, query);
                Assert.Equal(StoredSeriesPageStatus.Found, healthy.Status);
                Assert.Equal(2, healthy.Total); Assert.Equal(2L, healthy.Batches);
                Assert.Empty(healthy.Samples); Assert.NotNull(healthy.Batch);
                Assert.Equal(1, healthy.Batch.Count);
                Assert.Equal(InventoryFormat.Sha256Hex(firstBody), healthy.Batch.BodyDigest);
                string path = Path.Combine(root.Path, binding.ExecutionId, "inventory", "series");
                byte[] original = File.ReadAllBytes(path);
                byte[] corrupt = (byte[])original.Clone(); corrupt[corrupt.Length - 1] ^= 1;
                try
                {
                    File.WriteAllBytes(path, corrupt);
                    StoredSeriesPage damaged = store.ReadSeriesPage(binding, accepted.End, pin, true, 0, 0,
                        1L << 20, 256L << 10, cut, CancellationToken.None, query);
                    Assert.Equal(StoredSeriesPageStatus.Corrupt, damaged.Status);
                    Assert.Null(damaged.Batch); Assert.Null(damaged.Batches);
                }
                finally { File.WriteAllBytes(path, original); }
                StoredSeriesPage restored = store.ReadSeriesPage(binding, accepted.End, pin, true, 0, 0,
                    1L << 20, 256L << 10, cut, CancellationToken.None, query);
                Assert.Equal(StoredSeriesPageStatus.Found, restored.Status);
                Assert.Equal(healthy.Batch.BodyDigest, restored.Batch.BodyDigest);
                StoredSeriesPage absent = store.ReadSeriesPage(binding, accepted.End, pin, true, 0, 0,
                    1L << 20, 256L << 10, cut, CancellationToken.None,
                    new SeriesBatchQuery(SeriesSpecimen.Producer(), 99));
                Assert.Equal(StoredSeriesPageStatus.Found, absent.Status); Assert.Null(absent.Batch);
                StoredSeriesPage differentProducer = store.ReadSeriesPage(binding, accepted.End, pin, true, 0, 0,
                    1L << 20, 256L << 10, cut, CancellationToken.None,
                    new SeriesBatchQuery(new ProducerRef("exec-1", "Sampler", SeriesSpecimen.Producer().Source, 1), 4));
                Assert.Equal(StoredSeriesPageStatus.Found, differentProducer.Status); Assert.Null(differentProducer.Batch);
                StoredSeriesPage pressure = store.ReadSeriesPage(binding, accepted.End, pin, true, 0, 0,
                    1, 256L << 10, cut, CancellationToken.None, query);
                Assert.Equal(StoredSeriesPageStatus.Capacity, pressure.Status); Assert.Null(pressure.Batch);
                Assert.Equal(original, File.ReadAllBytes(path)); Assert.Equal(0, tail.Held);
            }
        }
    }
}
