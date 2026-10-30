// ◆ The committer's resource-series exact retry: recognized from the committed series alone and classified Expired
//   by the original cut, whether its qualified batch lookup returned or itself lapsed, writing nothing.
using System;
using System.Collections.Generic;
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
    // [Constraint] each attempt is a fresh committer over a fresh store on the same owned root, with no rule units: an
    //   exact retry is decided before IIntakeRules, so any rule call fails the case. One lapse lands after the real lookup
    //   has returned Found with the exact batch; the other makes the lookup itself answer Expired. Neither separates the
    //   answer check from the post-lookup check: only pure computation lies between them, so the answer check's own
    //   necessity is accepted from source, not executed.
    public sealed class InventorySampleWritesUnitTest
    {
        private static readonly TimeSpan Span = TimeSpan.FromSeconds(30);

        // Explicit experimental own-unit composition; no shipping/physical heap claim.
        private static InventoryCommitter Committer(IInventoryStore store, TimeProvider clock)
        {
            return new InventoryCommitter(null, null, null, null, null, null, store, clock,
                new SourceReadAdmissionLimits(4, 16L << 20, 80L << 20, 4L << 20, Span));
        }

        private static InventoryDelta Delta(ImmutableArray<ProducerSummary> producers, int samples, SeriesStep step)
        {
            return new InventoryDelta(producers, ImmutableArray<ItemSummary>.Empty, ImmutableArray<ItemQualification>.Empty,
                ImmutableArray<EvidenceGap>.Empty, samples, ImmutableArray<JobSummary>.Empty, null, null,
                ImmutableArray<CleanupDuty>.Empty, step);
        }

        // [Constraint] the durable record the committer itself commits for one accepted batch: a registered series
        //   producer, then its one record appended at the series start and pinned by the next revision.
        private static void Accepted(InventoryStore store, WriterGrant grant, ImmutableArray<MachineSample> batch, MonotonicCut cut)
        {
            ExecutionBinding binding = grant.Binding;
            ProducerRef producer = SeriesSpecimen.Producer();
            var genesis = new InventoryHead(0, 0, InventoryFormat.GenesisDigest);
            InventoryCommit registered = store.Commit(grant, binding, genesis, InventoryFormat.EncodeFrame(binding, 1,
                Delta(ImmutableArray.Create(new ProducerSummary(producer, ProducerStanding.Registered, null)), 0, null),
                genesis.TailDigest), cut, CancellationToken.None);
            Assert.Equal(InventoryCommitStatus.Committed, registered.Status);
            InventoryHead head = registered.Head;
            byte[] record = InventoryFormat.EncodeSeriesRecord(head.Revision + 1, 0, 0, batch.Length,
                InventoryFormat.SeriesGenesis(binding), InventoryFormat.EncodeSeriesBody(producer, 0, batch));
            Assert.Equal(InventoryCommitStatus.Committed, store.AppendSeries(grant, binding, head, 0, record, cut, CancellationToken.None));
            InventoryCommit pinned = store.Commit(grant, binding, head, InventoryFormat.EncodeFrame(binding, head.Revision + 1,
                Delta(ImmutableArray<ProducerSummary>.Empty, batch.Length, new SeriesStep(record.Length, InventoryFormat.SeriesRecordDigest(record))),
                head.TailDigest), cut, CancellationToken.None);
            Assert.Equal(InventoryCommitStatus.Committed, pinned.Status);
        }

        private static SortedDictionary<string, string> Files(string root)
        {
            var files = new SortedDictionary<string, string>(StringComparer.Ordinal);
            foreach (string path in Directory.GetFiles(root, "*", SearchOption.AllDirectories))
                files.Add(path.Substring(root.Length), Convert.ToBase64String(File.ReadAllBytes(path)));
            return files;
        }

        [Fact]
        public void RecordSamples_AnExactRetryFromAFreshCommitter_IsExpiredWithoutWriting_WhenTheCutLapsesAfterItsQualifiedBatchLookupReturned()
        {
            using (var root = new OwnedInventoryRoot())
            {
                var clock = new UndeliveredTimerClock();
                var tail = new ScriptedWriteTail();
                ExecutionBinding binding = InventorySpecimen.Binding(root.Path);
                var grant = new WriterGrant(binding, "holder", 1, "fence", GrantPurpose.Live);
                ImmutableArray<MachineSample> batch = SeriesSpecimen.Batch(1, 3);
                Accepted(new InventoryStore(root.Root, tail, clock), grant, batch, new MonotonicCut(clock.GetTimestamp(), Span));
                SortedDictionary<string, string> before = Files(root.Path);
                int begun = tail.Begun;

                var lapsing = new ObservedInventoryStore(new InventoryStore(root.Root, tail, clock));
                var cut = new MonotonicCut(clock.GetTimestamp(), Span);
                var returned = new List<StoredSeriesPage>();
                TimeSpan elapsedAtReturn = TimeSpan.MinValue;
                lapsing.SeriesPageReturned = page =>
                {
                    returned.Add(page);
                    elapsedAtReturn = clock.GetElapsedTime(cut.EntryTimestamp);
                    clock.Advance(Span + TimeSpan.FromSeconds(1));
                };
                SamplesAnswer lapsed = Committer(lapsing, clock).RecordSamples(
                    new SamplesRequest(grant, SeriesSpecimen.Producer(), 0, batch, cut), CancellationToken.None);
                SortedDictionary<string, string> afterLapse = Files(root.Path);

                var healthy = new ObservedInventoryStore(new InventoryStore(root.Root, tail, clock));
                int lookups = 0;
                healthy.SeriesPageReturned = page => lookups++;
                SamplesAnswer timely = Committer(healthy, clock).RecordSamples(
                    new SamplesRequest(grant, SeriesSpecimen.Producer(), 0, batch, new MonotonicCut(clock.GetTimestamp(), Span)),
                    CancellationToken.None);

                StoredSeriesPage lookup = Assert.Single(returned);
                Assert.Equal(StoredSeriesPageStatus.Found, lookup.Status);
                Assert.NotNull(lookup.Batch);
                Assert.Equal(3, lookup.Batch.Count);
                Assert.Equal(TimeSpan.Zero, elapsedAtReturn);
                Assert.Equal(AcceptStatus.Expired, lapsed.Status);
                Assert.Equal(0, lapsed.Recorded);
                Assert.Equal(before, afterLapse);
                Assert.Equal(1, lookups);
                Assert.Equal(AcceptStatus.Existing, timely.Status);
                Assert.Equal(3, timely.Recorded);
                Assert.Equal(EvidenceRefusal.None, timely.Refusal);
                Assert.Equal(before, Files(root.Path));
                Assert.Equal(begun, tail.Begun);
                Assert.Equal(0, tail.Held);
            }
        }

        [Fact]
        public void RecordSamples_AnExactRetryFromAFreshCommitter_IsExpiredWithoutWriting_WhenItsBatchLookupItselfAnswersExpired()
        {
            using (var root = new OwnedInventoryRoot())
            {
                var clock = new UndeliveredTimerClock();
                var tail = new ScriptedWriteTail();
                ExecutionBinding binding = InventorySpecimen.Binding(root.Path);
                var grant = new WriterGrant(binding, "holder", 1, "fence", GrantPurpose.Live);
                ImmutableArray<MachineSample> batch = SeriesSpecimen.Batch(1, 3);
                Accepted(new InventoryStore(root.Root, tail, clock), grant, batch, new MonotonicCut(clock.GetTimestamp(), Span));
                SortedDictionary<string, string> before = Files(root.Path);
                int begun = tail.Begun;

                var lapsing = new ObservedInventoryStore(new InventoryStore(root.Root, tail, clock));
                var cut = new MonotonicCut(clock.GetTimestamp(), Span);
                var returned = new List<StoredSeriesPage>();
                TimeSpan elapsedAtCall = TimeSpan.MinValue;
                lapsing.SeriesPageReading = () =>
                {
                    elapsedAtCall = clock.GetElapsedTime(cut.EntryTimestamp);
                    clock.Advance(Span + TimeSpan.FromSeconds(1));
                };
                lapsing.SeriesPageReturned = page => returned.Add(page);
                SamplesAnswer lapsed = Committer(lapsing, clock).RecordSamples(
                    new SamplesRequest(grant, SeriesSpecimen.Producer(), 0, batch, cut), CancellationToken.None);
                SortedDictionary<string, string> afterLapse = Files(root.Path);

                var healthy = new ObservedInventoryStore(new InventoryStore(root.Root, tail, clock));
                int lookups = 0;
                healthy.SeriesPageReturned = page => lookups++;
                SamplesAnswer timely = Committer(healthy, clock).RecordSamples(
                    new SamplesRequest(grant, SeriesSpecimen.Producer(), 0, batch, new MonotonicCut(clock.GetTimestamp(), Span)),
                    CancellationToken.None);

                StoredSeriesPage lookup = Assert.Single(returned);
                Assert.Equal(StoredSeriesPageStatus.Expired, lookup.Status);
                Assert.Equal(TimeSpan.Zero, elapsedAtCall);
                Assert.Equal(AcceptStatus.Expired, lapsed.Status);
                Assert.Equal(0, lapsed.Recorded);
                Assert.Equal(before, afterLapse);
                Assert.Equal(1, lookups);
                Assert.Equal(AcceptStatus.Existing, timely.Status);
                Assert.Equal(3, timely.Recorded);
                Assert.Equal(EvidenceRefusal.None, timely.Refusal);
                Assert.Equal(before, Files(root.Path));
                Assert.Equal(begun, tail.Begun);
                Assert.Equal(0, tail.Held);
            }
        }
    }
}
