// ◆ Real-file unit cases for InventoryStore on an owned root: commits published by the head, restart reads, absence,
//   unpublished and damaged bytes, admission, payload writes, adoption, deletion, listing, unreferenced removal and
//   reads, lapses at each check, stalls and independence.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.Tests.TestFacilities.Controls_FileOplocks;
using Mega.Tests.TestFacilities.Controls_TestTime;
using Xunit;

namespace Mega.Tests.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    // [Constraint] the inventory folder's file names (log, head, head.tmp, payloads\<generation>[.tmp]) are this unit's
    //   private layout, named only here to place damage, leftovers and stalls; they change with the store. The write
    //   tail is scripted (the real authority join is the box Pair). Only a controlled clock moves a cut; fixture
    //   watchdogs bound real waits. The lapse tables name the store's elapsed checks in their order: a check removed,
    //   added or moved changes which native effect a lapse leaves, and the table then fails.
    public sealed class InventoryStoreUnitTest : IDisposable
    {
        private static readonly TimeSpan Watchdog = TimeSpan.FromSeconds(20);
        private readonly OwnedInventoryRoot _root = new OwnedInventoryRoot();
        private readonly UndeliveredTimerClock _clock = new UndeliveredTimerClock();
        private readonly ScriptedWriteTail _tail = new ScriptedWriteTail();

        public void Dispose() { _root.Dispose(); }

        private InventoryStore NewStore(TimeProvider time = null) { return new InventoryStore(_root.Root, _tail, time ?? _clock); }
        private MonotonicCut Cut(double seconds = 30) { return new MonotonicCut(_clock.GetTimestamp(), TimeSpan.FromSeconds(seconds)); }
        private static MonotonicCut ZeroCut() { return new MonotonicCut(0, TimeSpan.FromSeconds(30)); }
        private ExecutionBinding Binding(string id = "exec-1") { return InventorySpecimen.Binding(_root.Path, id); }
        private static WriterGrant Grant(ExecutionBinding binding) { return new WriterGrant(binding, "holder-1", 3, "fence-3", GrantPurpose.Live); }
        private string Folder(ExecutionBinding b) { return Path.Combine(_root.Path, b.ExecutionId, "inventory"); }
        private string LogPath(ExecutionBinding b) { return Path.Combine(Folder(b), "log"); }
        private string HeadPath(ExecutionBinding b) { return Path.Combine(Folder(b), "head"); }
        private string TempHeadPath(ExecutionBinding b) { return Path.Combine(Folder(b), "head.tmp"); }
        private string PayloadPath(ExecutionBinding b, string generation) { return Path.Combine(Folder(b), "payloads", generation); }

        private static readonly InventoryHead Genesis = new InventoryHead(0, 0, InventoryFormat.GenesisDigest);

        private static byte[] FrameAfter(ExecutionBinding binding, InventoryHead head, int index)
        {
            return InventoryFormat.EncodeFrame(binding, head.Revision + 1, InventorySpecimen.Sequence()[index], head.TailDigest);
        }

        private InventoryHead CommitAll(InventoryStore store, ExecutionBinding binding, int count)
        {
            InventoryHead head = Genesis;
            for (int i = 0; i < count; i++)
            {
                InventoryCommit commit = store.Commit(Grant(binding), binding, head, FrameAfter(binding, head, i), Cut(), CancellationToken.None);
                Assert.Equal(InventoryCommitStatus.Committed, commit.Status);
                head = commit.Head;
            }
            return head;
        }

        // [Constraint] physical rows remain provisional until Complete. Assertions inspect one row at a time;
        //   the real read-only committer separately establishes logical replacement/census facts below.
        private InventoryRowScanStatus ObserveRows(InventoryStore store, ExecutionBinding binding, InventoryHead head,
            Action<InventoryLogRow> observe = null)
        {
            MonotonicCut cut = Cut();
            IInventoryRowScan scan = store.BeginRowScan(binding, head, 8L << 20, 1L << 20, cut, CancellationToken.None);
            Assert.NotNull(scan);
            var watchdog = Stopwatch.StartNew();
            try
            {
                InventoryRowScanStep step = null;
                while (true)
                {
                    Assert.True(watchdog.Elapsed < Watchdog, "the original-prefix row scan did not join");
                    step = scan.Advance(8L << 20, 0, cut, CancellationToken.None);
                    Assert.NotNull(step);
                    if (step.Status == InventoryRowScanStatus.Row)
                    {
                        Assert.NotNull(step.Row);
                        if (observe != null) observe(step.Row);
                    }
                    else if (step.Status == InventoryRowScanStatus.Scanning)
                    {
                        Assert.Null(step.Row);
                        Assert.True(step.BytesExamined > 0, "scanning must consume its original input quantum");
                    }
                    else { Assert.Null(step.Row); return step.Status; }
                    step = null;
                }
            }
            finally { scan.Close(); }
        }

        private static SourceReadAdmissionLimits ReadLimits()
        { return new SourceReadAdmissionLimits(4, 8L << 20, 40L << 20, 1L << 20, TimeSpan.FromSeconds(30)); }

        // [Constraint] the caller owns the complete course, including a returned More token. Capture before any
        //   assertion and release in the caller's finally; every resumed call retains this exact pin/cut/page bound
        //   and original FromIndex, distinct from the returned page's current interval start.
        private EvidenceAnswer ReadReady(InventoryCommitter reader, ExecutionBinding binding, InventoryReadPin pin,
            EvidenceReadSelection selection, long from, MonotonicCut cut, ref EvidenceReadCursor cursor)
        {
            long pass = -1, offset = -1;
            var watchdog = Stopwatch.StartNew();
            while (true)
            {
                Assert.True(watchdog.Elapsed < Watchdog, "the original evidence read course did not join");
                EvidenceAnswer answer = reader.ReadEvidence(new ReadEvidenceRequest(binding,
                    new InventoryReadExpectation(pin, 0), selection, from, new SourceReadPageBudget(1, 1L << 20),
                    new SourceReadWorkBudget(8L << 20), cursor, cut), CancellationToken.None);
                if (answer != null)
                {
                    if (answer.Progress != null && answer.Progress.Continuation != null) cursor = answer.Progress.Continuation;
                    if (answer.Page != null && answer.Page.Continuation != null) cursor = answer.Page.Continuation;
                }
                Assert.NotNull(answer);
                if (answer.Status == EvidenceReadStatus.Ready)
                {
                    Assert.NotNull(answer.Page); Assert.Null(answer.Progress); Assert.Null(answer.Conclusion);
                    Assert.Equal(SourceReadIssue.None, answer.Issue);
                }
                if (answer.Status != EvidenceReadStatus.Scanning) return answer;
                Assert.Null(answer.Page); Assert.Null(answer.Conclusion);
                Assert.NotNull(answer.Progress); Assert.NotNull(cursor);
                Assert.True(answer.Progress.CompletedPasses > pass || answer.Progress.CompletedPasses == pass &&
                    answer.Progress.NextInputOffset > offset, "the original read prefix did not advance");
                pass = answer.Progress.CompletedPasses; offset = answer.Progress.NextInputOffset;
            }
        }

        private EvidenceAnswer ReadSummary(InventoryStore store, ExecutionBinding binding)
        {
            MonotonicCut cut = Cut();
            InventoryHeadRead head = store.ReadHead(binding, cut, CancellationToken.None);
            Assert.Equal(InventoryHeadStatus.Found, head.Status);
            var reader = new InventoryCommitter(null, null, null, null, null, null, store, _clock, ReadLimits());
            EvidenceReadCursor cursor = null;
            try
            {
                EvidenceAnswer answer = ReadReady(reader, binding,
                    new InventoryReadPin(binding, head.Head.Revision, head.Head.EndOffset, head.Head.TailDigest),
                    EvidenceReadSelection.ForSummary(), 0, cut, ref cursor);
                Assert.Equal(EvidenceReadStatus.Ready, answer.Status);
                Assert.NotNull(answer.Page); Assert.NotNull(answer.Page.Summary);
                Assert.Equal(head.Head.Revision, answer.Page.Pin.Revision);
                Assert.Equal(head.Head.EndOffset, answer.Page.Pin.CommittedEndOffset);
                Assert.Equal(head.Head.TailDigest, answer.Page.Pin.TailDigest);
                Assert.Equal(binding.Root.Identity, answer.Page.Pin.Binding.Root.Identity);
                Assert.Equal(binding.ExecutionId, answer.Page.Pin.Binding.ExecutionId);
                Assert.Equal(binding.ActivationId, answer.Page.Pin.Binding.ActivationId);
                return answer;
            }
            finally { if (cursor != null) reader.ReleaseEvidenceRead(cursor); }
        }

        private static long Length(string path) { return File.Exists(path) ? new FileInfo(path).Length : -1; }

        [Fact]
        public void Commit_ThenAFreshStoreReadsFrameByFrame_FoldsEveryFieldUnchanged_AndGivesEveryTailBack()
        {
            ExecutionBinding binding = Binding();
            InventoryHead head = CommitAll(NewStore(), binding, 3);

            MonotonicCut frameCut = Cut();
            InventoryHead previous = Genesis;
            InventoryStore fresh = NewStore();
            for (int index = 0; index < 3; index++)
            {
                byte[] written = FrameAfter(binding, previous, index);
                InventoryRegion frame = fresh.ReadRegion(binding, head, previous.EndOffset, 1, frameCut, CancellationToken.None);
                Assert.Equal(InventoryRegionStatus.Found, frame.Status);
                Assert.Equal(written, frame.Content);
                Assert.Equal(previous.EndOffset + written.Length, frame.NextOffset);
                previous = new InventoryHead(index + 1, frame.NextOffset, InventoryFormat.FrameDigest(frame.Content));
            }
            Assert.True(InventoryFormat.SameHead(head, previous));

            int producers = 0, items = 0, qualifications = 0, gaps = 0, uses = 0, duties = 0, frames = 0;
            InventoryRowScanStatus scanned = ObserveRows(NewStore(), binding, head, row =>
            {
                switch (row.Kind)
                {
                    case InventoryLogRowKind.Producer:
                        Assert.Equal(producers + 1, row.Revision);
                        AssertProducer(row.Producer.Producer);
                        Assert.Equal(producers == 0 ? ProducerStanding.Registered : ProducerStanding.Retired, row.Producer.Standing);
                        Assert.Equal(producers == 0 ? (GrantPurpose?)null : GrantPurpose.Recovery, row.Producer.RetiredBy);
                        producers++; break;
                    case InventoryLogRowKind.Item:
                        Assert.NotNull(row.Item);
                        if (items < 2)
                        {
                            Assert.Equal(items + 1, row.Revision); AssertItemOne(row.Item.Item);
                            AssertProducer(row.Item.Producer);
                            SourceOccurrence occurrence = row.Item.Occurrence;
                            Assert.Equal("frame-item-1", occurrence.OccurrenceId);
                            Assert.Equal("", occurrence.Session.SessionId); Assert.Equal(2, occurrence.Session.Occurrence);
                            AssertTime(10, true, occurrence.Captured); Assert.True(occurrence.Held);
                            Assert.Equal(100, occurrence.Binding.Length); Assert.Equal("ab12", occurrence.Binding.Sha256);
                            AssertItemOne(row.Item.UseSummary.Item);
                            Assert.Equal(ItemUseSetStanding.Present, row.Item.UseSummary.Standing);
                            Assert.Equal(items + 1L, row.Item.UseSummary.Count);
                            Assert.Equal(false, row.Item.UseSummary.HasAdmittedStill);
                            Assert.Equal(items == 0, row.Item.UseSummary.AllVideoInput);
                            Assert.Equal(items == 1, row.Item.RetirementMarked);
                            Assert.Equal(items == 1, row.Item.DeletionEstablished);
                        }
                        else
                        {
                            Assert.Equal(2, row.Revision); Assert.Equal("item-2", row.Item.Item.ItemId);
                            Assert.Null(row.Item.Item.ExecutionId); Assert.Equal(0, row.Item.Item.InventoryRevision);
                            Assert.Null(row.Item.Item.Generation); Assert.Equal(0, row.Item.Item.Length); Assert.Null(row.Item.Item.Sha256);
                            Assert.Null(row.Item.Producer); Assert.NotNull(row.Item.Occurrence);
                            Assert.Null(row.Item.Occurrence.OccurrenceId); Assert.Null(row.Item.Occurrence.Session);
                            Assert.Null(row.Item.Occurrence.Captured); Assert.False(row.Item.Occurrence.Held); Assert.Null(row.Item.Occurrence.Binding);
                            Assert.NotNull(row.Item.UseSummary.Item); Assert.Equal("item-2", row.Item.UseSummary.Item.ItemId);
                            Assert.Null(row.Item.UseSummary.Item.ExecutionId); Assert.Equal(0, row.Item.UseSummary.Item.InventoryRevision);
                            Assert.Null(row.Item.UseSummary.Item.Generation); Assert.Equal(0, row.Item.UseSummary.Item.Length); Assert.Null(row.Item.UseSummary.Item.Sha256);
                            Assert.Equal(ItemUseSetStanding.Missing, row.Item.UseSummary.Standing);
                            Assert.Null(row.Item.UseSummary.Count); Assert.Null(row.Item.UseSummary.HasAdmittedStill); Assert.Null(row.Item.UseSummary.AllVideoInput);
                            Assert.False(row.Item.RetirementMarked); Assert.False(row.Item.DeletionEstablished);
                        }
                        items++; break;
                    case InventoryLogRowKind.Qualification:
                        Assert.Equal(1, row.Revision); Assert.Equal("item-1", row.Qualification.ItemId);
                        Assert.Equal(CandidateKind.Utf8Text, row.Qualification.Kind); Assert.Equal("rule-\uDC00", row.Qualification.RuleId);
                        qualifications++; break;
                    case InventoryLogRowKind.Gap:
                        Assert.Equal(1, row.Revision); Assert.Equal("gap-" + (gaps + 1), row.Gap.GapId);
                        Assert.Equal(EvidenceSourceKind.ResourceSeries, row.Gap.Obligation.Source);
                        Assert.Equal(EvidenceRequirement.Optional, row.Gap.Obligation.Requirement);
                        Assert.Equal(TriggerClass.InterruptionOrBoundaryLoss, row.Gap.Obligation.TriggerClass);
                        Assert.Equal(EvidenceRequirement.Required, row.Gap.Requirement); Assert.Equal(GapKind.ProducerLost, row.Gap.Kind);
                        Assert.Null(row.Gap.Stage); AssertTime(20, false, row.Gap.From); Assert.Null(row.Gap.To);
                        Assert.Equal(gaps == 0 ? "lost" : null, row.Gap.Diagnostics); gaps++; break;
                    case InventoryLogRowKind.ItemUse:
                        Assert.False(row.LegacyUses); Assert.Equal(uses + 1, row.Revision); Assert.Equal(uses, row.Index);
                        AssertItemOne(row.Parent);
                        Assert.Equal(uses == 0 ? ItemRole.VideoInput : ItemRole.VideoOutput, row.Use.Role);
                        Assert.Equal(uses == 0 ? EvidenceRequirement.Required : EvidenceRequirement.Optional, row.Use.Requirement);
                        Assert.Equal(uses == 0 ? "w-1" : "", row.Use.WindowId);
                        Assert.Equal(uses == 0 ? (TriggerClass?)TriggerClass.EvidenceDegradation : null, row.Use.TriggerClass);
                        if (uses == 0)
                        { Assert.Equal("exec-1", row.Use.Command.ExecutionId); Assert.Equal("adm-3", row.Use.Command.AdmissionId); Assert.Equal(3, row.Use.Command.Sequence); }
                        else Assert.Null(row.Use.Command);
                        uses++; break;
                    case InventoryLogRowKind.Cleanup:
                        Assert.Equal(duties == 0 ? 1 : 3, row.Revision); Assert.Equal("duty-1", row.Cleanup.DutyId);
                        Assert.Equal(CleanupKind.EncoderScratch, row.Cleanup.Kind);
                        Assert.Equal("exec-1", row.Cleanup.Job.ExecutionId); Assert.Equal("job-1", row.Cleanup.Job.JobId);
                        Assert.Equal("trig-1", row.Cleanup.Job.TriggerId); Assert.Equal(4, row.Cleanup.Job.AcceptedRevision);
                        Assert.Equal("scratch\\job-1", row.Cleanup.Locator); Assert.Equal(duties == 1, row.Cleanup.Done);
                        duties++; break;
                    case InventoryLogRowKind.FrameEnd:
                        frames++; Assert.Equal(frames, row.Revision); Assert.Equal(frames, row.Head.Revision);
                        Assert.Equal(frames == 1 ? 0 : frames == 2 ? 5 : 2, row.Samples);
                        if (frames == 1) Assert.Null(row.Series);
                        else
                        { long end = frames == 2 ? 100 : 160; Assert.Equal(end, row.Series.End); Assert.Equal(end.ToString("x").PadLeft(64, '0'), row.Series.Digest); }
                        if (frames == 3) Assert.True(InventoryFormat.SameHead(head, row.Head));
                        break;
                    default: Assert.True(false, "unexpected sequence row " + row.Kind); break;
                }
            });
            Assert.Equal(InventoryRowScanStatus.Complete, scanned);
            Assert.Equal(2, producers); Assert.Equal(3, items); Assert.Equal(1, qualifications);
            Assert.Equal(2, gaps); Assert.Equal(2, uses); Assert.Equal(2, duties); Assert.Equal(3, frames);

            EvidenceSummary summary = ReadSummary(NewStore(), binding).Page.Summary;
            Assert.Equal(EvidenceStage.Open, summary.Stage); Assert.Null(summary.Handoff); Assert.Null(summary.SealedManifestDigest);
            Assert.Equal(Completeness.Unknown, summary.Completeness);
            Assert.Equal(1L, summary.Counts.Producers); Assert.Equal(2L, summary.Counts.Items); Assert.Equal(2L, summary.Counts.Gaps);
            Assert.Equal(0L, summary.Counts.Jobs); Assert.Equal(0L, summary.Counts.PendingJobs); Assert.Equal(0L, summary.Counts.OpenCleanup);
            Assert.NotNull(summary.Series); Assert.Equal(7, summary.Series.Count);
            Assert.Equal(InventorySpecimen.Step(160).Digest, summary.Series.Sha256); Assert.Equal(3, summary.Series.Revision);
            ReadLatestSequenceRows(binding, head);
            Assert.Equal(head.EndOffset, Length(LogPath(binding)));
            Assert.False(File.Exists(TempHeadPath(binding)));
            Assert.Equal(3, _tail.Begun);
            Assert.Equal(0, _tail.Held);
            ReadValidReferenceUsesInOriginalOrder();
        }

        private static void AssertProducer(ProducerRef producer)
        {
            Assert.NotNull(producer); Assert.Equal("exec-1", producer.ExecutionId); Assert.Equal("capture", producer.ProducerId);
            Assert.Equal(EvidenceSourceKind.FailureVideo, producer.Source); Assert.Equal(1, producer.Generation);
        }

        private static void AssertItemOne(EvidenceReference item)
        {
            Assert.NotNull(item); Assert.Equal("exec-1", item.ExecutionId); Assert.Equal("item-1", item.ItemId);
            Assert.Equal(1, item.InventoryRevision); Assert.Equal("item-1-r1", item.Generation);
            Assert.Equal(100, item.Length); Assert.Equal("ab12", item.Sha256);
        }

        private static void AssertTime(long tick, bool known, ObservationTime actual)
        {
            ObservationTime expected = InventorySpecimen.Time(tick, known);
            Assert.NotNull(actual); Assert.Equal(expected.ClockDomain, actual.ClockDomain);
            Assert.Equal(known, actual.SourceKnown); Assert.Equal(tick, actual.SourceTick); Assert.Equal(tick + 3, actual.ReceiptTick);
            Assert.Equal(expected.UtcDisposition, actual.UtcDisposition);
            Assert.Equal(expected.UtcBefore.Ticks, actual.UtcBefore.Ticks); Assert.Equal(expected.UtcBefore.Offset, actual.UtcBefore.Offset);
            Assert.Equal(expected.UtcAfter.Ticks, actual.UtcAfter.Ticks); Assert.Equal(expected.UtcAfter.Offset, actual.UtcAfter.Offset);
            Assert.Equal(expected.Shape, actual.Shape); Assert.Equal(expected.Precision.Ticks, actual.Precision.Ticks);
        }

        private void ReadLatestSequenceRows(ExecutionBinding binding, InventoryHead head)
        {
            var reader = new InventoryCommitter(null, null, null, null, null, null, NewStore(), _clock, ReadLimits());
            var pin = new InventoryReadPin(binding, head.Revision, head.EndOffset, head.TailDigest);
            MonotonicCut cut = Cut();
            EvidenceReadCursor cursor = null;
            try
            {
                EvidenceAnswer answer = ReadReady(reader, binding, pin, EvidenceReadSelection.ForProducers(), 0, cut, ref cursor);
                Assert.Equal(EvidenceReadStatus.Ready, answer.Status); Assert.Equal(SourcePageEnd.Complete, answer.Page.End);
                ProducerSummary producer = Assert.Single(answer.Page.Producers);
                AssertProducer(producer.Producer); Assert.Equal(ProducerStanding.Retired, producer.Standing);
                Assert.Equal(GrantPurpose.Recovery, producer.RetiredBy);
            }
            finally { if (cursor != null) reader.ReleaseEvidenceRead(cursor); cursor = null; }
            try
            {
                EvidenceAnswer answer = ReadReady(reader, binding, pin, EvidenceReadSelection.ForItems(), 0, cut, ref cursor);
                Assert.Equal(EvidenceReadStatus.Ready, answer.Status); Assert.Equal(SourcePageEnd.More, answer.Page.End);
                ItemSummary item = Assert.Single(answer.Page.Items);
                AssertItemOne(item.Item); Assert.True(item.RetirementMarked); Assert.True(item.DeletionEstablished);
                Assert.Equal(2L, item.UseSummary.Count); Assert.Equal(false, item.UseSummary.HasAdmittedStill);
                Assert.Equal(false, item.UseSummary.AllVideoInput);
                answer = null; item = null;
                answer = ReadReady(reader, binding, pin, EvidenceReadSelection.ForItems(), 0, cut, ref cursor);
                Assert.Equal(EvidenceReadStatus.Ready, answer.Status); Assert.Equal(SourcePageEnd.Complete, answer.Page.End);
                Assert.Equal(1, answer.Page.FromIndex);
                item = Assert.Single(answer.Page.Items);
                Assert.Equal("item-2", item.Item.ItemId); Assert.Null(item.Item.ExecutionId); Assert.Null(item.Item.Sha256);
                Assert.Equal(ItemUseSetStanding.Missing, item.UseSummary.Standing); Assert.Null(item.UseSummary.Count);
            }
            finally { if (cursor != null) reader.ReleaseEvidenceRead(cursor); cursor = null; }
            try
            {
                EvidenceAnswer answer = ReadReady(reader, binding, pin, EvidenceReadSelection.ForGaps(), 0, cut, ref cursor);
                Assert.Equal(EvidenceReadStatus.Ready, answer.Status); Assert.Equal(SourcePageEnd.More, answer.Page.End);
                EvidenceGap gap = Assert.Single(answer.Page.Gaps);
                Assert.Equal("gap-1", gap.GapId); Assert.Equal("lost", gap.Diagnostics);
                answer = null; gap = null;
                answer = ReadReady(reader, binding, pin, EvidenceReadSelection.ForGaps(), 0, cut, ref cursor);
                Assert.Equal(EvidenceReadStatus.Ready, answer.Status); Assert.Equal(SourcePageEnd.Complete, answer.Page.End);
                Assert.Equal(1, answer.Page.FromIndex);
                gap = Assert.Single(answer.Page.Gaps); Assert.Equal("gap-2", gap.GapId); Assert.Null(gap.Diagnostics);
            }
            finally { if (cursor != null) reader.ReleaseEvidenceRead(cursor); }
        }

        // [Constraint] the original ab12 wire value above remains original. This separate native fixture has a
        //   valid full item identity, so exact ItemUses pagination proves logical retained ordinals without
        //   respelling it.
        private void ReadValidReferenceUsesInOriginalOrder()
        {
            ExecutionBinding binding = Binding("exec-uses");
            var tail = new ScriptedWriteTail();
            var store = new InventoryStore(_root.Root, tail, _clock);
            MonotonicCut cut = Cut();
            byte[] raw = { 1, 2, 3 };
            var bytes = ImmutableArray.Create(raw);
            var item = new EvidenceReference(binding.ExecutionId, "known-item", 1, "known-item-r1", bytes.Length,
                InventoryFormat.Sha256Hex(raw));
            var producer = new ProducerRef(binding.ExecutionId, "capture", EvidenceSourceKind.BrowserFrames, 1);
            var occurrence = new SourceOccurrence("known-frame", null, InventorySpecimen.Time(10), false,
                new ContentBinding(item.Length, item.Sha256));
            var first = new ItemUse(ItemRole.VideoInput, EvidenceRequirement.Required, null, "window-a", TriggerClass.BlockingFailure);
            var second = new ItemUse(ItemRole.AdmittedStill, EvidenceRequirement.Optional, null, null, null);
            Assert.Equal(StoreOutcomeStatus.Committed, store.WritePayload(Grant(binding), binding, item.Generation, bytes, cut, CancellationToken.None).Status);
            var head = Genesis;
            for (int ordinal = 0; ordinal < 2; ordinal++)
            {
                var header = new ItemSummary(item, producer, occurrence,
                    new ItemUseSummary(item, ItemUseSetStanding.Present, ordinal + 1, ordinal == 1, ordinal == 0), false, false);
                var delta = new InventoryDelta(ordinal == 0 ? ImmutableArray.Create(new ProducerSummary(producer, ProducerStanding.Registered, null)) : ImmutableArray<ProducerSummary>.Empty,
                    ImmutableArray.Create(header), ImmutableArray<ItemQualification>.Empty, ImmutableArray<EvidenceGap>.Empty, 0,
                    ImmutableArray<JobSummary>.Empty, null, null, ImmutableArray<CleanupDuty>.Empty, null,
                    ImmutableArray.Create(new InventoryUseAppend(item, ordinal, ordinal == 0 ? first : second)), null);
                InventoryCommit committed = store.Commit(Grant(binding), binding, head,
                    InventoryFormat.EncodeFrame(binding, head.Revision + 1, delta, head.TailDigest), cut, CancellationToken.None);
                Assert.Equal(InventoryCommitStatus.Committed, committed.Status); head = committed.Head;
            }
            var reader = new InventoryCommitter(null, null, null, null, null, null,
                new InventoryStore(_root.Root, tail, _clock), _clock, ReadLimits());
            var pin = new InventoryReadPin(binding, head.Revision, head.EndOffset, head.TailDigest);
            EvidenceReadCursor cursor = null;
            try
            {
                EvidenceAnswer a = ReadReady(reader, binding, pin, EvidenceReadSelection.ForItemUses(item), 0, cut, ref cursor);
                Assert.Equal(EvidenceReadStatus.Ready, a.Status); Assert.Equal(0, a.Page.FromIndex);
                Assert.Equal(SourcePageEnd.More, a.Page.End); Assert.NotNull(a.Page.Continuation);
                ItemUse use = Assert.Single(a.Page.ItemUses);
                Assert.Equal(ItemRole.VideoInput, use.Role); Assert.Equal(EvidenceRequirement.Required, use.Requirement);
                Assert.Equal("window-a", use.WindowId); Assert.Null(use.Command); Assert.Equal(TriggerClass.BlockingFailure, use.TriggerClass);
                a = null; use = null;
                EvidenceAnswer b = ReadReady(reader, binding, pin, EvidenceReadSelection.ForItemUses(item), 0, cut, ref cursor);
                Assert.Equal(EvidenceReadStatus.Ready, b.Status); Assert.Equal(1, b.Page.FromIndex);
                Assert.Equal(SourcePageEnd.Complete, b.Page.End); Assert.Null(b.Page.Continuation);
                use = Assert.Single(b.Page.ItemUses);
                Assert.Equal(ItemRole.AdmittedStill, use.Role); Assert.Equal(EvidenceRequirement.Optional, use.Requirement);
                Assert.Null(use.Command); Assert.Null(use.WindowId); Assert.Null(use.TriggerClass);
            }
            finally { if (cursor != null) reader.ReleaseEvidenceRead(cursor); }
            Assert.Equal(3, tail.Begun); Assert.Equal(0, tail.Held);
        }

        [Fact]
        public void ReadBytes_ObeysTinyQuotasInsideFrames_AndIgnoresUnpublishedBytesWithoutChangingThem()
        {
            ExecutionBinding binding = Binding();
            InventoryStore store = NewStore();
            InventoryHead head = CommitAll(store, binding, 3);
            byte[] expected = File.ReadAllBytes(LogPath(binding));
            byte[] unpublished = { 9, 7, 5, 3, 1 };
            using (var append = new FileStream(LogPath(binding), FileMode.Append, FileAccess.Write))
                append.Write(unpublished, 0, unpublished.Length);

            long offset = 0;
            while (offset < head.EndOffset)
            {
                InventoryRegion page = store.ReadBytes(binding, head, offset, 7, Cut(), CancellationToken.None);
                Assert.Equal(InventoryRegionStatus.Found, page.Status);
                Assert.InRange(page.Content.Length, 1, 7);
                Assert.Equal(offset + page.Content.Length, page.NextOffset);
                for (int i = 0; i < page.Content.Length; i++)
                    Assert.Equal(expected[offset + i], page.Content[i]);
                offset = page.NextOffset;
            }
            InventoryRegion end = store.ReadBytes(binding, head, offset, 7, Cut(), CancellationToken.None);
            Assert.Equal(InventoryRegionStatus.Found, end.Status);
            Assert.Empty(end.Content);
            Assert.Equal(head.EndOffset, end.NextOffset);
            byte[] actual = File.ReadAllBytes(LogPath(binding));
            Assert.Equal(expected.Length + unpublished.Length, actual.Length);
            for (int i = 0; i < unpublished.Length; i++)
                Assert.Equal(unpublished[i], actual[expected.Length + i]);
            Assert.Equal(0, _tail.Held);
        }

        [Fact]
        public void ReadBytes_RejectsInvalidRanges_ReportsEndedCalls_AndAFreshReadStillProgresses()
        {
            ExecutionBinding binding = Binding();
            InventoryStore store = NewStore();
            InventoryHead head = CommitAll(store, binding, 1);
            Assert.Equal(InventoryRegionStatus.Unavailable,
                store.ReadBytes(binding, head, -1, 7, Cut(), CancellationToken.None).Status);
            Assert.Equal(InventoryRegionStatus.Unavailable,
                store.ReadBytes(binding, head, head.EndOffset + 1, 7, Cut(), CancellationToken.None).Status);
            Assert.Equal(InventoryRegionStatus.Unavailable,
                store.ReadBytes(binding, head, 0, 0, Cut(), CancellationToken.None).Status);
            Assert.Equal(InventoryRegionStatus.Expired,
                NewStore(new LapsingClock(0)).ReadBytes(binding, head, 0, 7, ZeroCut(), CancellationToken.None).Status);
            using (var withdrawn = new CancellationTokenSource())
            {
                withdrawn.Cancel();
                Assert.Equal(InventoryRegionStatus.Unavailable,
                    store.ReadBytes(binding, head, 0, 7, Cut(), withdrawn.Token).Status);
            }
            InventoryRegion healthy = store.ReadBytes(binding, head, 1, 7, Cut(), CancellationToken.None);
            Assert.Equal(InventoryRegionStatus.Found, healthy.Status);
            Assert.Equal(7, healthy.Content.Length);
            Assert.Equal(8, healthy.NextOffset);
            Assert.Equal(0, _tail.Held);
        }

        [Fact]
        public void ReadRegion_ReturnsWholeFramesWithinTheByteBudget_AndAtLeastOneFrame()
        {
            ExecutionBinding binding = Binding();
            InventoryHead head = CommitAll(NewStore(), binding, 3);
            InventoryStore store = NewStore();

            InventoryRegion one = store.ReadRegion(binding, head, 0, 1, Cut(), CancellationToken.None);
            InventoryRegion all = store.ReadRegion(binding, head, 0, head.EndOffset, Cut(), CancellationToken.None);
            InventoryRegion short1 = store.ReadRegion(binding, head, 0, head.EndOffset - 1, Cut(), CancellationToken.None);

            Assert.Equal(InventoryRegionStatus.Found, one.Status);
            Assert.Equal(one.Content.Length, one.NextOffset);
            Assert.True(one.NextOffset < head.EndOffset);
            Assert.Equal(head.EndOffset, all.NextOffset);
            Assert.True(short1.NextOffset < head.EndOffset);
        }

        [Fact]
        public void ReadHead_AnswersAbsentForAnUncreatedExecution_UnavailableForAMissingRoot_AndForeignForAnotherRoot()
        {
            InventoryStore store = NewStore();
            var missing = new InventoryStore(new StorageRoot(Path.Combine(_root.Path, "no-such-root")), _tail, _clock);
            var missingBinding = new ExecutionBinding(new StorageRoot(Path.Combine(_root.Path, "no-such-root")), "exec-1", "act-1");

            Assert.Equal(InventoryHeadStatus.Absent, store.ReadHead(Binding(), Cut(), CancellationToken.None).Status);
            Assert.Equal(InventoryHeadStatus.Unavailable, missing.ReadHead(missingBinding, Cut(), CancellationToken.None).Status);
            Assert.Equal(InventoryHeadStatus.Foreign, store.ReadHead(missingBinding, Cut(), CancellationToken.None).Status);
            Assert.Equal(InventoryHeadStatus.Absent, store.ReadHead(InventorySpecimen.Binding(_root.Path, "Exec-Upper"), Cut(), CancellationToken.None).Status);
            Assert.Equal(InventoryHeadStatus.Foreign, store.ReadHead(InventorySpecimen.Binding(_root.Path, "exec 1"), Cut(), CancellationToken.None).Status);
        }

        [Fact]
        public void Commit_AnswersConflict_AndChangesNothing_WhenExpectedIsNotThePublishedHead()
        {
            ExecutionBinding binding = Binding();
            InventoryStore store = NewStore();
            InventoryHead head = CommitAll(store, binding, 1);
            byte[] log = File.ReadAllBytes(LogPath(binding));
            byte[] published = File.ReadAllBytes(HeadPath(binding));

            Assert.Equal(InventoryCommitStatus.Conflict, store.Commit(Grant(binding), binding, Genesis, FrameAfter(binding, Genesis, 0), Cut(), CancellationToken.None).Status);
            Assert.Equal(log, File.ReadAllBytes(LogPath(binding)));
            Assert.Equal(published, File.ReadAllBytes(HeadPath(binding)));
            Assert.Equal(InventoryCommitStatus.Committed, store.Commit(Grant(binding), binding, head, FrameAfter(binding, head, 1), Cut(), CancellationToken.None).Status);
        }

        [Fact]
        public void Commit_SubmitsNothing_ForAFrameNotChainedToExpectedOrAGrantOfAnotherExecution()
        {
            ExecutionBinding binding = Binding();
            InventoryStore store = NewStore();
            byte[] unchained = InventoryFormat.EncodeFrame(binding, 1, InventorySpecimen.Sequence()[0], new string('a', 64));
            byte[] skipped = InventoryFormat.EncodeFrame(binding, 2, InventorySpecimen.Sequence()[0], InventoryFormat.GenesisDigest);

            Assert.Equal(InventoryCommitStatus.NotSubmitted, store.Commit(Grant(binding), binding, Genesis, unchained, Cut(), CancellationToken.None).Status);
            Assert.Equal(InventoryCommitStatus.NotSubmitted, store.Commit(Grant(binding), binding, Genesis, skipped, Cut(), CancellationToken.None).Status);
            Assert.Equal(InventoryCommitStatus.NotSubmitted, store.Commit(Grant(Binding("exec-2")), binding, Genesis, FrameAfter(binding, Genesis, 0), Cut(), CancellationToken.None).Status);
            Assert.Equal(0, _tail.Begun);
            Assert.False(Directory.Exists(Folder(binding)));
            Assert.Equal(InventoryCommitStatus.Committed, store.Commit(Grant(binding), binding, Genesis, FrameAfter(binding, Genesis, 0), Cut(), CancellationToken.None).Status);
        }

        [Fact]
        public void Commit_AndWritePayload_AnswerStaleOrClosed_WithoutAnyNativeEffect_WhenAdmissionRefuses()
        {
            ExecutionBinding binding = Binding();
            InventoryStore store = NewStore();

            _tail.Answer = BeginTailStatus.Stale;
            Assert.Equal(InventoryCommitStatus.Stale, store.Commit(Grant(binding), binding, Genesis, FrameAfter(binding, Genesis, 0), Cut(), CancellationToken.None).Status);
            Assert.Equal(StoreOutcomeStatus.Stale, store.WritePayload(Grant(binding), binding, "item-1-r1", ImmutableArray.Create<byte>(1, 2), Cut(), CancellationToken.None).Status);
            _tail.Answer = BeginTailStatus.Closed;
            Assert.Equal(InventoryCommitStatus.Closed, store.Commit(Grant(binding), binding, Genesis, FrameAfter(binding, Genesis, 0), Cut(), CancellationToken.None).Status);
            Assert.Equal(StoreOutcomeStatus.Closed, store.WritePayload(Grant(binding), binding, "item-1-r1", ImmutableArray.Create<byte>(1, 2), Cut(), CancellationToken.None).Status);

            Assert.False(Directory.Exists(Path.Combine(_root.Path, binding.ExecutionId)));
            Assert.Equal(4, _tail.Begun);
            Assert.Equal(0, _tail.Held);
        }

        [Fact]
        public void ReadRegion_IgnoresUnpublishedBytes_AndOnlyTheNextAdmittedCommitTruncatesThem()
        {
            ExecutionBinding binding = Binding();
            InventoryStore store = NewStore();
            InventoryHead head = CommitAll(store, binding, 1);
            using (var log = new FileStream(LogPath(binding), FileMode.Append)) log.Write(new byte[] { 9, 9, 9, 9, 9 }, 0, 5);

            InventoryRegion region = store.ReadRegion(binding, head, 0, 1 << 20, Cut(), CancellationToken.None);
            Assert.Equal(head.EndOffset, region.NextOffset);
            Assert.Equal(head.EndOffset + 5, Length(LogPath(binding)));
            InventoryCommit next = store.Commit(Grant(binding), binding, head, FrameAfter(binding, head, 1), Cut(), CancellationToken.None);

            Assert.Equal(InventoryCommitStatus.Committed, next.Status);
            Assert.Equal(next.Head.EndOffset, Length(LogPath(binding)));
            Assert.Equal(EvidenceReadStatus.Ready, ReadSummary(store, binding).Status);
        }

        [Fact]
        public void ALogShorterThanThePublishedEnd_IsCorruptToReadersAndCommits_AndIsNeverExtended()
        {
            ExecutionBinding binding = Binding();
            InventoryStore store = NewStore();
            InventoryHead head = CommitAll(store, binding, 2);
            using (var log = new FileStream(LogPath(binding), FileMode.Open)) log.SetLength(head.EndOffset - 1);
            byte[] damaged = File.ReadAllBytes(LogPath(binding));

            Assert.Equal(InventoryRegionStatus.Corrupt, store.ReadRegion(binding, head, 0, 1 << 20, Cut(), CancellationToken.None).Status);
            Assert.Equal(InventoryCommitStatus.Corrupt, store.Commit(Grant(binding), binding, head, FrameAfter(binding, head, 2), Cut(), CancellationToken.None).Status);
            Assert.Equal(damaged, File.ReadAllBytes(LogPath(binding)));
        }

        [Fact]
        public void ReadRegion_NeverReturnsAByteBeyondThePublishedEnd_WhenACommittedHeaderClaimsUnpublishedBytes()
        {
            ExecutionBinding binding = Binding();
            InventoryStore store = NewStore();
            InventoryHead head = CommitAll(store, binding, 1);
            byte[] log = File.ReadAllBytes(LogPath(binding));
            int header = InventoryFormat.FrameHeaderSize(log); Assert.Equal(60, header);
            int bodyLengthAt = header - 8;
            long claimed = BitConverter.ToInt64(log, bodyLengthAt) + 5;
            byte[] patched = BitConverter.GetBytes(claimed);
            Array.Copy(patched, 0, log, bodyLengthAt, 8);
            byte[] withTail = new byte[log.Length + 5];
            Array.Copy(log, withTail, log.Length);
            File.WriteAllBytes(LogPath(binding), withTail);

            InventoryRegion region = store.ReadRegion(binding, head, 0, 1 << 20, Cut(), CancellationToken.None);

            Assert.Equal(InventoryRegionStatus.Corrupt, region.Status);
            Assert.Null(region.Content);
        }

        [Fact]
        public void DamageInsideTheCommittedRegion_IsReturnedAsIs_SoTheFoldRefusesIt_AndIsNeverRepaired()
        {
            ExecutionBinding binding = Binding();
            InventoryStore store = NewStore();
            InventoryHead head = CommitAll(store, binding, 2);
            byte[] log = File.ReadAllBytes(LogPath(binding));
            byte[] intact = (byte[])log.Clone();
            Assert.Equal(InventoryRowScanStatus.Complete, ObserveRows(NewStore(), binding, head));
            int header = InventoryFormat.FrameHeaderSize(log); Assert.Equal(60, header);
            log[header + 3] ^= 0x01;
            File.WriteAllBytes(LogPath(binding), log);

            InventoryRegion region = store.ReadRegion(binding, head, 0, 1 << 20, Cut(), CancellationToken.None);

            Assert.Equal(InventoryRegionStatus.Found, region.Status);
            Assert.Equal(log, region.Content);
            Assert.Equal(InventoryRowScanStatus.Corrupt, ObserveRows(NewStore(), binding, head));
            Assert.Equal(log, File.ReadAllBytes(LogPath(binding)));
            File.WriteAllBytes(LogPath(binding), intact);
            Assert.Equal(InventoryRowScanStatus.Complete, ObserveRows(NewStore(), binding, head));
            Assert.Equal(EvidenceReadStatus.Ready, ReadSummary(NewStore(), binding).Status);
            Assert.Equal(0, _tail.Held);
        }

        [Fact]
        public void AHeadMissingBesideALog_IsCorruptAndKept_WhileAHeadTemporaryAloneLeavesTheExecutionAbsent()
        {
            ExecutionBinding damaged = Binding("exec-damaged");
            InventoryStore store = NewStore();
            CommitAll(store, damaged, 1);
            File.Delete(HeadPath(damaged));
            ExecutionBinding crashed = Binding("exec-crashed");
            Directory.CreateDirectory(Folder(crashed));
            File.WriteAllBytes(TempHeadPath(crashed), InventoryFormat.EncodeHead(crashed, Genesis));

            Assert.Equal(InventoryHeadStatus.Corrupt, store.ReadHead(damaged, Cut(), CancellationToken.None).Status);
            Assert.Equal(InventoryCommitStatus.Corrupt, store.Commit(Grant(damaged), damaged, Genesis, FrameAfter(damaged, Genesis, 0), Cut(), CancellationToken.None).Status);
            Assert.True(File.Exists(LogPath(damaged)));
            Assert.Equal(InventoryHeadStatus.Absent, store.ReadHead(crashed, Cut(), CancellationToken.None).Status);
            Assert.Equal(InventoryCommitStatus.Committed, store.Commit(Grant(crashed), crashed, Genesis, FrameAfter(crashed, Genesis, 0), Cut(), CancellationToken.None).Status);
        }

        [Fact]
        public void AHeadTemporaryOfALaterRevisionWithoutAHead_IsCorrupt_EvidenceOfLostHistory()
        {
            ExecutionBinding binding = Binding();
            InventoryStore store = NewStore();
            InventoryHead head = CommitAll(store, binding, 1);
            File.Delete(LogPath(binding));
            File.Move(HeadPath(binding), TempHeadPath(binding));

            Assert.Equal(InventoryHeadStatus.Corrupt, store.ReadHead(binding, Cut(), CancellationToken.None).Status);
            Assert.True(File.Exists(TempHeadPath(binding)));
            Assert.Equal(1, head.Revision);
        }

        [Fact]
        public void WritePayload_PublishesExactlyTheBytes_ThenReadPayloadReturnsBoundedRanges()
        {
            ExecutionBinding binding = Binding();
            InventoryStore store = NewStore();
            ImmutableArray<byte> bytes = ImmutableArray.Create<byte>(1, 2, 3, 4, 5, 6, 7);

            StoreOutcome written = store.WritePayload(Grant(binding), binding, "item-1-r1", bytes, Cut(), CancellationToken.None);
            StoredPayload whole = store.ReadPayload(binding, "item-1-r1", 0, 100, Cut(), CancellationToken.None);
            StoredPayload middle = store.ReadPayload(binding, "item-1-r1", 2, 3, Cut(), CancellationToken.None);
            StoredPayload past = store.ReadPayload(binding, "item-1-r1", 7, 3, Cut(), CancellationToken.None);

            Assert.Equal(StoreOutcomeStatus.Committed, written.Status);
            Assert.Equal("item-1-r1", written.WriteIdentity);
            Assert.False(written.CleanupOwed);
            Assert.False(File.Exists(PayloadPath(binding, "item-1-r1") + ".tmp"));
            Assert.Equal(new byte[] { 1, 2, 3, 4, 5, 6, 7 }, whole.Bytes);
            Assert.Equal(7, whole.TotalLength);
            Assert.Equal(new byte[] { 3, 4, 5 }, middle.Bytes);
            Assert.Equal(7, middle.TotalLength);
            Assert.Empty(past.Bytes);
            Assert.Equal(0, _tail.Held);
        }

        [Fact]
        public void ReadPayload_AnswersAbsentBeneathTheRoot_UnavailableWithoutIt_AndRefusesANonCanonicalName()
        {
            ExecutionBinding binding = Binding();
            InventoryStore store = NewStore();
            var missingBinding = new ExecutionBinding(new StorageRoot(Path.Combine(_root.Path, "no-such-root")), "exec-1", "act-1");
            var missing = new InventoryStore(missingBinding.Root, _tail, _clock);
            store.WritePayload(Grant(binding), binding, "item-1-r1", ImmutableArray.Create<byte>(1), Cut(), CancellationToken.None);

            Assert.Equal(StoredPayloadStatus.Absent, store.ReadPayload(binding, "item-2-r2", 0, 10, Cut(), CancellationToken.None).Status);
            Assert.Equal(StoredPayloadStatus.Absent, store.ReadPayload(Binding("exec-none"), "item-1-r1", 0, 10, Cut(), CancellationToken.None).Status);
            Assert.Equal(StoredPayloadStatus.Unavailable, missing.ReadPayload(missingBinding, "item-1-r1", 0, 10, Cut(), CancellationToken.None).Status);
            Assert.Equal(StoredPayloadStatus.Unavailable, store.ReadPayload(binding, "..\\item-1-r1", 0, 10, Cut(), CancellationToken.None).Status);
            Assert.Equal(StoreOutcomeStatus.NotSubmitted, store.WritePayload(Grant(binding), binding, "Item-1-R1", ImmutableArray.Create<byte>(1), Cut(), CancellationToken.None).Status);
            Assert.Equal(StoredPayloadStatus.Read, store.ReadPayload(binding, "item-1-r1", 0, 10, Cut(), CancellationToken.None).Status);
        }

        // [Constraint] the steady commit's elapsed checks in order: entry; under the tail; the head read's own check;
        //   after the head read; before the log open; before truncating unpublished bytes (only when there are some);
        //   before the frame write; before the flush; after the log flush; before the temporary head open; before its
        //   write; before its flush; before the rename. Each table row is the lapse after k readings: the log length
        //   and the temporary head length (-1: none) it leaves.
        [Fact]
        public void Commit_LeavesExactlyTheNativeEffectsBeforeTheLapsedCheck_AndTheOldHeadPublished_AtEveryCheck()
        {
            ExecutionBinding binding = Binding();
            InventoryHead head = CommitAll(NewStore(), binding, 1);
            byte[] frame = FrameAfter(binding, head, 1);
            long headLength = InventoryFormat.EncodeHead(binding, new InventoryHead(2, head.EndOffset + frame.Length, InventoryFormat.FrameDigest(frame))).Length;
            var expected = new Dictionary<int, long[]>
            {
                { 0, new[] { head.EndOffset, -1L } }, { 1, new[] { head.EndOffset, -1L } }, { 2, new[] { head.EndOffset, -1L } },
                { 3, new[] { head.EndOffset, -1L } }, { 4, new[] { head.EndOffset, -1L } }, { 5, new[] { head.EndOffset, -1L } },
                { 6, new[] { head.EndOffset + frame.Length, -1L } }, { 7, new[] { head.EndOffset + frame.Length, -1L } },
                { 8, new[] { head.EndOffset + frame.Length, -1L } }, { 9, new[] { head.EndOffset + frame.Length, 0L } },
                { 10, new[] { head.EndOffset + frame.Length, headLength } }, { 11, new[] { head.EndOffset + frame.Length, headLength } },
            };
            byte[] published = File.ReadAllBytes(HeadPath(binding));
            foreach (KeyValuePair<int, long[]> step in expected)
            {
                using (var log = new FileStream(LogPath(binding), FileMode.Open)) log.SetLength(head.EndOffset);
                if (File.Exists(TempHeadPath(binding))) File.Delete(TempHeadPath(binding));
                int begun = _tail.Begun;

                InventoryCommit lapsed = NewStore(new LapsingClock(step.Key)).Commit(Grant(binding), binding, head, frame, ZeroCut(), CancellationToken.None);

                Assert.True(InventoryCommitStatus.NotPublished == lapsed.Status, "k=" + step.Key + " answered " + lapsed.Status);
                Assert.True(step.Value[0] == Length(LogPath(binding)), "k=" + step.Key + " log " + Length(LogPath(binding)));
                Assert.True(step.Value[1] == Length(TempHeadPath(binding)), "k=" + step.Key + " temporary " + Length(TempHeadPath(binding)));
                Assert.Equal(published, File.ReadAllBytes(HeadPath(binding)));
                Assert.Equal(step.Key == 0 ? begun : begun + 1, _tail.Begun);
                Assert.Equal(0, _tail.Held);
            }
            long unpublished = Length(LogPath(binding));
            InventoryCommit beforeTruncation = NewStore(new LapsingClock(5)).Commit(Grant(binding), binding, head, frame, ZeroCut(), CancellationToken.None);
            Assert.Equal(InventoryCommitStatus.NotPublished, beforeTruncation.Status);
            Assert.Equal(unpublished, Length(LogPath(binding)));
            InventoryCommit full = NewStore(new LapsingClock(13)).Commit(Grant(binding), binding, head, frame, ZeroCut(), CancellationToken.None);
            Assert.Equal(InventoryCommitStatus.Committed, full.Status);
            Assert.Equal(full.Head.EndOffset, Length(LogPath(binding)));
            Assert.Equal(EvidenceReadStatus.Ready, ReadSummary(NewStore(), binding).Status);
        }

        // [Constraint] the first commit's elapsed checks in order: entry; under the tail; the head read's own check,
        //   its log probe's, its temporary probe's and its root probe's; after the head read; then head(0)'s temporary
        //   open, write, flush and rename; then the log open, frame write, flush and after the flush; then the new
        //   head's temporary open, write, flush and rename.
        [Fact]
        public void TheFirstCommit_LeavesExactlyTheNativeEffectsBeforeTheLapsedCheck_AtEveryCheck()
        {
            ExecutionBinding binding = Binding();
            byte[] frame = FrameAfter(binding, Genesis, 0);
            long genesisLength = InventoryFormat.EncodeHead(binding, Genesis).Length;
            long headLength = InventoryFormat.EncodeHead(binding, new InventoryHead(1, frame.Length, InventoryFormat.FrameDigest(frame))).Length;
            for (int k = 0; k < 19; k++)
            {
                string execution = Path.Combine(_root.Path, binding.ExecutionId);
                if (Directory.Exists(execution)) Directory.Delete(execution, true);

                InventoryCommit lapsed = NewStore(new LapsingClock(k)).Commit(Grant(binding), binding, Genesis, frame, ZeroCut(), CancellationToken.None);

                bool folder = k >= 7;
                long temporary = k < 8 ? -1 : k == 8 ? 0 : k <= 10 ? genesisLength : k <= 15 ? -1 : k == 16 ? 0 : headLength;
                long head = k <= 10 ? -1 : genesisLength;
                long log = k <= 11 ? -1 : k == 12 ? 0 : frame.Length;
                Assert.True(InventoryCommitStatus.NotPublished == lapsed.Status, "k=" + k + " answered " + lapsed.Status);
                Assert.True(folder == Directory.Exists(Folder(binding)), "k=" + k + " folder");
                Assert.True(temporary == Length(TempHeadPath(binding)), "k=" + k + " temporary " + Length(TempHeadPath(binding)));
                Assert.True(head == Length(HeadPath(binding)), "k=" + k + " head " + Length(HeadPath(binding)));
                Assert.True(log == Length(LogPath(binding)), "k=" + k + " log " + Length(LogPath(binding)));
                Assert.Equal(head < 0 ? InventoryHeadStatus.Absent : InventoryHeadStatus.Found, NewStore().ReadHead(binding, Cut(), CancellationToken.None).Status);
            }
            Assert.Equal(InventoryCommitStatus.Committed, NewStore(new LapsingClock(19)).Commit(Grant(binding), binding, Genesis, frame, ZeroCut(), CancellationToken.None).Status);
        }

        // [Constraint] the payload write's elapsed checks in order: entry; before the root probe; before the payload
        //   folder; before the temporary open; before its write; before its flush; before the rename.
        [Fact]
        public void WritePayload_RemovesItsTemporaryAndPublishesNothing_WhenTheCutLapsesAtAnyCheckBeforeTheRename()
        {
            ExecutionBinding binding = Binding();
            ImmutableArray<byte> bytes = ImmutableArray.Create<byte>(4, 5, 6);
            string target = PayloadPath(binding, "item-1-r1");
            for (int k = 0; k < 7; k++)
            {
                StoreOutcome lapsed = NewStore(new LapsingClock(k)).WritePayload(Grant(binding), binding, "item-1-r1", bytes, ZeroCut(), CancellationToken.None);

                Assert.True(StoreOutcomeStatus.NotPublished == lapsed.Status, "k=" + k + " answered " + lapsed.Status);
                Assert.False(lapsed.CleanupOwed);
                Assert.True((k >= 3) == Directory.Exists(Path.GetDirectoryName(target)), "k=" + k + " folder");
                Assert.False(File.Exists(target));
                Assert.False(File.Exists(target + ".tmp"));
            }
            Assert.Equal(StoreOutcomeStatus.Committed, NewStore(new LapsingClock(7)).WritePayload(Grant(binding), binding, "item-1-r1", bytes, ZeroCut(), CancellationToken.None).Status);
            Assert.Equal(new byte[] { 4, 5, 6 }, File.ReadAllBytes(target));
            Assert.Equal(0, _tail.Held);
        }

        [Fact]
        public void AFailedHeadRename_IsNotPublishedWhenTheReReadShowsThePriorHead_AndUnestablishedWhenTheCutForbidsTheReRead()
        {
            ExecutionBinding binding = Binding();
            InventoryHead head = CommitAll(NewStore(), binding, 1);
            byte[] frame = FrameAfter(binding, head, 1);
            File.SetAttributes(HeadPath(binding), FileAttributes.ReadOnly);
            try
            {
                InventoryCommit reRead = NewStore().Commit(Grant(binding), binding, head, frame, Cut(), CancellationToken.None);
                using (var log = new FileStream(LogPath(binding), FileMode.Open)) log.SetLength(head.EndOffset);
                InventoryCommit lapsed = NewStore(new LapsingClock(12)).Commit(Grant(binding), binding, head, frame, ZeroCut(), CancellationToken.None);

                Assert.Equal(InventoryCommitStatus.NotPublished, reRead.Status);
                Assert.Equal(InventoryCommitStatus.EndedUnestablished, lapsed.Status);
                Assert.True(InventoryFormat.SameHead(head, NewStore().ReadHead(binding, Cut(), CancellationToken.None).Head));
            }
            finally
            {
                File.SetAttributes(HeadPath(binding), FileAttributes.Normal);
            }
            Assert.Equal(InventoryCommitStatus.Committed, NewStore().Commit(Grant(binding), binding, head, frame, Cut(), CancellationToken.None).Status);
            Assert.Equal(0, _tail.Held);
        }

        [Fact]
        public void AFailedPayloadRename_IsCommittedOnlyWhenTheNameAlreadyHoldsExactlyTheBytes_AndRemovesItsTemporary()
        {
            ExecutionBinding binding = Binding();
            InventoryStore store = NewStore();
            string target = PayloadPath(binding, "item-1-r1");
            store.WritePayload(Grant(binding), binding, "item-1-r1", ImmutableArray.Create<byte>(1, 2, 3), Cut(), CancellationToken.None);
            File.SetAttributes(target, FileAttributes.ReadOnly);
            try
            {
                StoreOutcome same = store.WritePayload(Grant(binding), binding, "item-1-r1", ImmutableArray.Create<byte>(1, 2, 3), Cut(), CancellationToken.None);
                StoreOutcome other = store.WritePayload(Grant(binding), binding, "item-1-r1", ImmutableArray.Create<byte>(1, 2, 4), Cut(), CancellationToken.None);

                Assert.Equal(StoreOutcomeStatus.Committed, same.Status);
                Assert.Equal(StoreOutcomeStatus.Unavailable, other.Status);
                Assert.False(other.CleanupOwed);
                Assert.False(File.Exists(target + ".tmp"));
                Assert.Equal(new byte[] { 1, 2, 3 }, File.ReadAllBytes(target));
            }
            finally
            {
                File.SetAttributes(target, FileAttributes.Normal);
            }
        }

        [Fact]
        public void TheReads_AnswerExpiredAtEveryCheck_IncludingAfterTheirLastNativeRead_AndFoundOnlyWhenNoneLapsed()
        {
            ExecutionBinding binding = Binding();
            InventoryStore writer = NewStore();
            InventoryHead head = CommitAll(writer, binding, 3);
            writer.WritePayload(Grant(binding), binding, "item-1-r1", ImmutableArray.Create<byte>(1, 2), Cut(), CancellationToken.None);

            for (int k = 0; k < 3; k++) Assert.Equal(InventoryHeadStatus.Expired, NewStore(new LapsingClock(k)).ReadHead(binding, ZeroCut(), CancellationToken.None).Status);
            Assert.Equal(InventoryHeadStatus.Found, NewStore(new LapsingClock(3)).ReadHead(binding, ZeroCut(), CancellationToken.None).Status);
            for (int k = 0; k < 8; k++) Assert.Equal(InventoryRegionStatus.Expired, NewStore(new LapsingClock(k)).ReadRegion(binding, head, 0, 1 << 20, ZeroCut(), CancellationToken.None).Status);
            Assert.Equal(InventoryRegionStatus.Found, NewStore(new LapsingClock(8)).ReadRegion(binding, head, 0, 1 << 20, ZeroCut(), CancellationToken.None).Status);
            for (int k = 0; k < 3; k++) Assert.Equal(StoredPayloadStatus.Expired, NewStore(new LapsingClock(k)).ReadPayload(binding, "item-1-r1", 0, 10, ZeroCut(), CancellationToken.None).Status);
            Assert.Equal(StoredPayloadStatus.Read, NewStore(new LapsingClock(3)).ReadPayload(binding, "item-1-r1", 0, 10, ZeroCut(), CancellationToken.None).Status);
        }

        [Fact]
        public void AWithdrawnCall_SubmitsNothing_AndALapseWinsOverAWithdrawal()
        {
            ExecutionBinding binding = Binding();
            InventoryStore store = NewStore();
            using (var withdrawn = new CancellationTokenSource())
            {
                withdrawn.Cancel();

                Assert.Equal(InventoryCommitStatus.NotPublished, store.Commit(Grant(binding), binding, Genesis, FrameAfter(binding, Genesis, 0), Cut(), withdrawn.Token).Status);
                Assert.Equal(InventoryHeadStatus.Unavailable, store.ReadHead(binding, Cut(), withdrawn.Token).Status);
                Assert.Equal(InventoryHeadStatus.Expired, NewStore(new LapsingClock(0)).ReadHead(binding, ZeroCut(), withdrawn.Token).Status);
                Assert.Equal(0, _tail.Begun);
                Assert.False(Directory.Exists(Path.Combine(_root.Path, binding.ExecutionId)));
            }
        }

        [Fact]
        public void Commit_HoldsTheTailThroughAStalledHeadRead_ThenPublishesNothingAfterTheLapse()
        {
            ExecutionBinding binding = Binding();
            InventoryHead head = CommitAll(NewStore(), binding, 1);
            byte[] log = File.ReadAllBytes(LogPath(binding));
            InventoryStore store = NewStore();
            MonotonicCut cut = Cut(5);
            Task<InventoryCommit> commit = null;
            Exception primary = null;
            FileOpenOplock oplock = FileOpenOplock.Open(HeadPath(binding));
            try
            {
                commit = Task.Factory.StartNew(() => store.Commit(Grant(binding), binding, head, FrameAfter(binding, head, 1), cut, CancellationToken.None), TaskCreationOptions.LongRunning);
                Assert.True(oplock.WaitBreak(Watchdog), "the commit's head read never reached the file");
                Assert.Equal(1, _tail.Held);
                _clock.Advance(TimeSpan.FromSeconds(10));
                Assert.False(commit.IsCompleted);
            }
            catch (Exception e) { primary = e; throw; }
            finally { HeldRelease.End(oplock, Watchdog, primary, commit); }
            Assert.Equal(InventoryCommitStatus.NotPublished, commit.Result.Status);
            Assert.Equal(0, _tail.Held);
            Assert.Equal(log, File.ReadAllBytes(LogPath(binding)));
            Assert.True(InventoryFormat.SameHead(head, NewStore().ReadHead(binding, Cut(), CancellationToken.None).Head));
        }

        [Fact]
        public void Commit_WritesNoFrame_WhenTheCutLapsesDuringAStalledLogOpen()
        {
            ExecutionBinding binding = Binding();
            InventoryHead head = CommitAll(NewStore(), binding, 1);
            byte[] log = File.ReadAllBytes(LogPath(binding));
            InventoryStore store = NewStore();
            MonotonicCut cut = Cut(5);
            Task<InventoryCommit> commit = null;
            Exception primary = null;
            FileOpenOplock oplock = FileOpenOplock.Open(LogPath(binding));
            try
            {
                commit = Task.Factory.StartNew(() => store.Commit(Grant(binding), binding, head, FrameAfter(binding, head, 1), cut, CancellationToken.None), TaskCreationOptions.LongRunning);
                Assert.True(oplock.WaitBreak(Watchdog), "the commit's log open never reached the file");
                _clock.Advance(TimeSpan.FromSeconds(10));
            }
            catch (Exception e) { primary = e; throw; }
            finally { HeldRelease.End(oplock, Watchdog, primary, commit); }
            Assert.Equal(InventoryCommitStatus.NotPublished, commit.Result.Status);
            Assert.Equal(log, File.ReadAllBytes(LogPath(binding)));
            Assert.Equal(0, _tail.Held);
        }

        [Fact]
        public void ReadHead_ReturnsOnlyAfterItsStalledOpenReturns_AnsweringExpired_WhileAnotherExecutionCommits()
        {
            ExecutionBinding stalled = Binding("exec-stalled");
            ExecutionBinding other = Binding("exec-other");
            CommitAll(NewStore(), stalled, 1);
            InventoryStore store = NewStore();
            MonotonicCut cut = Cut(5);
            Task<InventoryHeadRead> read = null;
            Exception primary = null;
            FileOpenOplock oplock = FileOpenOplock.Open(HeadPath(stalled));
            try
            {
                read = Task.Factory.StartNew(() => store.ReadHead(stalled, cut, CancellationToken.None), TaskCreationOptions.LongRunning);
                Assert.True(oplock.WaitBreak(Watchdog), "the head read never reached the file");
                InventoryHead progressed = CommitAll(store, other, 2);
                Assert.Equal(2, progressed.Revision);
                _clock.Advance(TimeSpan.FromSeconds(10));
                Assert.False(read.IsCompleted);
            }
            catch (Exception e) { primary = e; throw; }
            finally { HeldRelease.End(oplock, Watchdog, primary, read); }
            Assert.Equal(InventoryHeadStatus.Expired, read.Result.Status);
            Assert.Equal(InventoryHeadStatus.Found, store.ReadHead(stalled, Cut(), CancellationToken.None).Status);
        }

        [Fact]
        public void Commit_SubmitsNothing_ForAFrameEncodedForAnotherBinding_AndCommitsTheSameDeltaEncodedForItsOwn()
        {
            ExecutionBinding binding = Binding();
            InventoryStore store = NewStore();
            ExecutionBinding other = InventorySpecimen.Binding(_root.Path, binding.ExecutionId, "act-other");
            byte[] foreign = InventoryFormat.EncodeFrame(other, 1, InventorySpecimen.Sequence()[0], InventoryFormat.GenesisDigest);

            InventoryCommit refused = store.Commit(Grant(binding), binding, Genesis, foreign, Cut(), CancellationToken.None);

            Assert.Equal(InventoryCommitStatus.NotSubmitted, refused.Status);
            Assert.Equal(0, _tail.Begun);
            Assert.False(Directory.Exists(Folder(binding)));
            Assert.Equal(InventoryCommitStatus.Committed, store.Commit(Grant(binding), binding, Genesis, FrameAfter(binding, Genesis, 0), Cut(), CancellationToken.None).Status);
            Assert.Equal(EvidenceReadStatus.Ready, ReadSummary(store, binding).Status);
        }

        [Fact]
        public void Commit_SubmitsNothingAndCreatesNothing_ForAnExpectedHeadThatIsNotAValidHead()
        {
            ExecutionBinding binding = Binding();
            InventoryStore store = NewStore();
            byte[] frame = FrameAfter(binding, Genesis, 0);
            string tail = InventoryFormat.FrameDigest(frame);

            Assert.Equal(InventoryCommitStatus.NotSubmitted, store.Commit(Grant(binding), binding, new InventoryHead(0, 5, InventoryFormat.GenesisDigest), frame, Cut(), CancellationToken.None).Status);
            Assert.Equal(InventoryCommitStatus.NotSubmitted, store.Commit(Grant(binding), binding, new InventoryHead(0, 0, tail), frame, Cut(), CancellationToken.None).Status);
            Assert.Equal(InventoryCommitStatus.NotSubmitted, store.Commit(Grant(binding), binding, new InventoryHead(1, 0, tail), frame, Cut(), CancellationToken.None).Status);
            Assert.Equal(InventoryCommitStatus.NotSubmitted, store.Commit(Grant(binding), binding, null, frame, Cut(), CancellationToken.None).Status);
            Assert.Equal(0, _tail.Begun);
            Assert.False(Directory.Exists(Path.Combine(_root.Path, binding.ExecutionId)));
            Assert.Equal(InventoryCommitStatus.Committed, store.Commit(Grant(binding), binding, Genesis, frame, Cut(), CancellationToken.None).Status);
        }

        [Fact]
        public void Commit_SubmitsNothing_ForAnInvalidExpectedHead_EvenWithAFrameChainedToIt()
        {
            ExecutionBinding binding = Binding();
            InventoryStore store = NewStore();
            string tail = InventoryFormat.FrameDigest(FrameAfter(binding, Genesis, 0));
            byte[] afterOddGenesis = InventoryFormat.EncodeFrame(binding, 1, InventorySpecimen.Sequence()[0], tail);
            byte[] afterEmptyLater = InventoryFormat.EncodeFrame(binding, 2, InventorySpecimen.Sequence()[0], tail);

            Assert.Equal(InventoryCommitStatus.NotSubmitted, store.Commit(Grant(binding), binding, new InventoryHead(0, 0, tail), afterOddGenesis, Cut(), CancellationToken.None).Status);
            Assert.Equal(InventoryCommitStatus.NotSubmitted, store.Commit(Grant(binding), binding, new InventoryHead(1, 0, tail), afterEmptyLater, Cut(), CancellationToken.None).Status);
            Assert.Equal(0, _tail.Begun);
            Assert.False(Directory.Exists(Path.Combine(_root.Path, binding.ExecutionId)));
        }

        [Fact]
        public void Commit_SubmitsNothing_ForAFrameWhoseBindingDiffersOnlyInRootOrExecution()
        {
            ExecutionBinding binding = Binding();
            InventoryStore store = NewStore();
            ExecutionBinding otherRoot = InventorySpecimen.Binding(_root.Path + "-x", binding.ExecutionId, binding.ActivationId);
            ExecutionBinding otherExecution = InventorySpecimen.Binding(_root.Path, "exec-2", binding.ActivationId);

            Assert.Equal(InventoryCommitStatus.NotSubmitted, store.Commit(Grant(binding), binding, Genesis, FrameAfter(otherRoot, Genesis, 0), Cut(), CancellationToken.None).Status);
            Assert.Equal(InventoryCommitStatus.NotSubmitted, store.Commit(Grant(binding), binding, Genesis, FrameAfter(otherExecution, Genesis, 0), Cut(), CancellationToken.None).Status);
            Assert.Equal(0, _tail.Begun);
        }

        // [Constraint] a hand-built intact current frame (header of 60 bytes, the body, the digest) whose body is
        //   empty, names no binding, or claims a text far longer than its bytes.
        [Fact]
        public void Commit_SubmitsNothingWithoutThrowing_ForAFrameWhoseBindingBodyIsMalformed()
        {
            ExecutionBinding binding = Binding();
            InventoryStore store = NewStore();
            foreach (byte[] body in new[] { new byte[0], new byte[] { 0 }, new byte[] { 1, 1, 1, 255, 255, 255, 127 } })
            {
                byte[] content;
                using (var stream = new MemoryStream())
                using (var writer = new BinaryWriter(stream))
                {
                    writer.Write(0x4D52464E49564E45L);
                    writer.Write(InventoryFormat.Version);
                    writer.Write(1L);
                    writer.Write(new byte[32]);
                    writer.Write((long)body.Length);
                    writer.Write(body);
                    writer.Flush();
                    content = stream.ToArray();
                }
                byte[] hash;
                using (var sha = new System.Security.Cryptography.SHA256Managed()) { hash = sha.ComputeHash(content); }
                byte[] frame = new byte[content.Length + 32];
                Array.Copy(content, frame, content.Length);
                Array.Copy(hash, 0, frame, content.Length, 32);

                Assert.Equal(60 + body.Length + 32, frame.Length);

                Assert.Equal(InventoryCommitStatus.NotSubmitted, store.Commit(Grant(binding), binding, Genesis, frame, Cut(), CancellationToken.None).Status);
            }
            Assert.Equal(0, _tail.Begun);
            Assert.False(Directory.Exists(Folder(binding)));
        }

        [Fact]
        public void Commit_RefusesForeignOrIncompatibleForAPublishedHeadOfAnotherBindingOrVersion_AndChangesNothing()
        {
            ExecutionBinding binding = Binding();
            InventoryStore store = NewStore();
            InventoryHead head = CommitAll(store, binding, 1);
            byte[] published = File.ReadAllBytes(HeadPath(binding));
            byte[] frame = FrameAfter(binding, head, 1);
            File.WriteAllBytes(HeadPath(binding), InventoryFormat.EncodeHead(InventorySpecimen.Binding(_root.Path, binding.ExecutionId, "act-other"), head));
            InventoryCommitStatus foreign = store.Commit(Grant(binding), binding, head, frame, Cut(), CancellationToken.None).Status;
            byte[] other = (byte[])published.Clone();
            other[8] = (byte)(InventoryFormat.Version + 1);
            byte[] hash;
            using (var sha = new System.Security.Cryptography.SHA256Managed()) { hash = sha.ComputeHash(other, 0, other.Length - 32); }
            Array.Copy(hash, 0, other, other.Length - 32, 32);
            File.WriteAllBytes(HeadPath(binding), other);
            long log = Length(LogPath(binding));
            InventoryCommitStatus incompatible = store.Commit(Grant(binding), binding, head, frame, Cut(), CancellationToken.None).Status;
            File.WriteAllBytes(HeadPath(binding), published);

            Assert.Equal(InventoryCommitStatus.Foreign, foreign);
            Assert.Equal(InventoryCommitStatus.Incompatible, incompatible);
            Assert.Equal(log, Length(LogPath(binding)));
            Assert.Equal(InventoryCommitStatus.Committed, store.Commit(Grant(binding), binding, head, frame, Cut(), CancellationToken.None).Status);
        }

        [Fact]
        public void WritePayload_AnswersUnavailableAndCreatesNothing_BeneathARootThatIsNotThere()
        {
            var missingBinding = new ExecutionBinding(new StorageRoot(Path.Combine(_root.Path, "no-such-root")), "exec-1", "act-1");
            var missing = new InventoryStore(missingBinding.Root, _tail, _clock);

            StoreOutcome written = missing.WritePayload(Grant(missingBinding), missingBinding, "item-1-r1", ImmutableArray.Create<byte>(1, 2), Cut(), CancellationToken.None);

            Assert.Equal(StoreOutcomeStatus.Unavailable, written.Status);
            Assert.False(Directory.Exists(missingBinding.Root.Identity));
            Assert.Equal(0, _tail.Held);
            Assert.Equal(StoreOutcomeStatus.Committed, NewStore().WritePayload(Grant(Binding()), Binding(), "item-1-r1", ImmutableArray.Create<byte>(1, 2), Cut(), CancellationToken.None).Status);
        }

        [Fact]
        public void Commit_TruncatesAnUnpublishedResidueLongerThanItsFrame_SoTheLogEndsAtTheNewPublishedEnd()
        {
            ExecutionBinding binding = Binding();
            InventoryStore store = NewStore();
            InventoryHead head = CommitAll(store, binding, 1);
            byte[] small = InventoryFormat.EncodeFrame(binding, 2, InventorySpecimen.Delta(samples: 1, series: InventorySpecimen.Step(1)), head.TailDigest);
            byte[] residue = FrameAfter(binding, head, 1);
            Assert.True(residue.Length > small.Length);
            using (var log = new FileStream(LogPath(binding), FileMode.Append))
            {
                log.Write(residue, 0, residue.Length);
                log.Write(residue, 0, residue.Length);
            }

            InventoryCommit next = store.Commit(Grant(binding), binding, head, small, Cut(), CancellationToken.None);

            Assert.Equal(InventoryCommitStatus.Committed, next.Status);
            Assert.Equal(next.Head.EndOffset, Length(LogPath(binding)));
            Assert.Equal(EvidenceReadStatus.Ready, ReadSummary(store, binding).Status);
        }

        [Fact]
        public void Commit_OverAnUnpublishedResidueOfExactlyItsFrame_EndsTheLogAtTheNewPublishedEnd()
        {
            ExecutionBinding binding = Binding();
            InventoryStore store = NewStore();
            InventoryHead head = CommitAll(store, binding, 1);
            byte[] frame = FrameAfter(binding, head, 1);
            using (var log = new FileStream(LogPath(binding), FileMode.Append)) log.Write(frame, 0, frame.Length);

            InventoryCommit next = store.Commit(Grant(binding), binding, head, frame, Cut(), CancellationToken.None);

            Assert.Equal(InventoryCommitStatus.Committed, next.Status);
            Assert.Equal(next.Head.EndOffset, Length(LogPath(binding)));
        }

        [Fact]
        public void AFailedPayloadRenameAfterTheLapse_IsUnestablished_AndOwesItsTemporary()
        {
            ExecutionBinding binding = Binding();
            string target = PayloadPath(binding, "item-1-r1");
            NewStore().WritePayload(Grant(binding), binding, "item-1-r1", ImmutableArray.Create<byte>(1, 2, 3), Cut(), CancellationToken.None);
            File.SetAttributes(target, FileAttributes.ReadOnly);
            try
            {
                StoreOutcome lapsed = NewStore(new LapsingClock(7)).WritePayload(Grant(binding), binding, "item-1-r1", ImmutableArray.Create<byte>(9, 9, 9), ZeroCut(), CancellationToken.None);

                Assert.Equal(StoreOutcomeStatus.EndedUnestablished, lapsed.Status);
                Assert.True(lapsed.CleanupOwed);
                Assert.Equal("item-1-r1", lapsed.WriteIdentity);
                Assert.True(File.Exists(target + ".tmp"));
                Assert.Equal(new byte[] { 1, 2, 3 }, File.ReadAllBytes(target));
            }
            finally
            {
                File.SetAttributes(target, FileAttributes.Normal);
            }
        }

        [Fact]
        public void AHeldArrangement_ReportsIncompleteCleanupBesideTheInjectedFailure_WhenItsActivityOutlivesTheBound()
        {
            ExecutionBinding binding = Binding();
            InventoryHead head = CommitAll(NewStore(), binding, 1);
            InventoryStore store = NewStore();
            var injected = new InvalidOperationException("injected assertion failure");
            Task<InventoryCommit> commit = null;
            Exception thrown = null;
            bool stillHeldAfterTheBound = false;

            FileOpenOplock logHold = FileOpenOplock.Open(LogPath(binding));
            Exception outer = null;
            try
            {
                try
                {
                    Exception primary = null;
                    FileOpenOplock headHold = FileOpenOplock.Open(HeadPath(binding));
                    try
                    {
                        commit = Task.Factory.StartNew(() => store.Commit(Grant(binding), binding, head, FrameAfter(binding, head, 1), Cut(60), CancellationToken.None), TaskCreationOptions.LongRunning);
                        Assert.True(headHold.WaitBreak(Watchdog), "the commit's head read never reached the file");
                        throw injected;
                    }
                    catch (Exception e) { primary = e; throw; }
                    finally { HeldRelease.End(headHold, TimeSpan.FromMilliseconds(300), primary, commit); }
                }
                catch (Exception e) { thrown = e; }
                Assert.True(logHold.WaitBreak(Watchdog), "the released commit never reached the log");
                stillHeldAfterTheBound = !commit.IsCompleted;
            }
            catch (Exception e) { outer = e; throw; }
            finally { HeldRelease.End(logHold, Watchdog, outer, commit); }

            var reported = Assert.IsType<AggregateException>(thrown);
            Assert.Same(injected, reported.InnerExceptions[0]);
            Assert.Contains(reported.InnerExceptions, e => e.Message.StartsWith("cleanup incomplete", StringComparison.Ordinal));
            Assert.True(stillHeldAfterTheBound);
            Assert.Equal(InventoryCommitStatus.Committed, commit.Result.Status);
            Assert.Equal(0, _tail.Held);
        }

        [Fact]
        public void AHeldArrangement_ReportsAFaultOfItsStartedActivity_EvenWhenTheCaseItselfDidNotFail()
        {
            ExecutionBinding binding = Binding();
            CommitAll(NewStore(), binding, 1);
            InventoryStore store = NewStore();
            var fault = new InvalidOperationException("injected activity fault");
            Task<InventoryHeadRead> read = null;
            Exception thrown = null;

            try
            {
                Exception primary = null;
                FileOpenOplock oplock = FileOpenOplock.Open(HeadPath(binding));
                try
                {
                    read = Task.Factory.StartNew<InventoryHeadRead>(() =>
                    {
                        store.ReadHead(binding, Cut(60), CancellationToken.None);
                        throw fault;
                    }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
                    Assert.True(oplock.WaitBreak(Watchdog), "the head read never reached the file");
                }
                catch (Exception e) { primary = e; throw; }
                finally { HeldRelease.End(oplock, Watchdog, primary, read); }
            }
            catch (Exception e) { thrown = e; }

            var reported = Assert.IsType<AggregateException>(thrown);
            var observed = Assert.IsType<AggregateException>(Assert.Single(reported.InnerExceptions));
            Assert.Same(fault, Assert.Single(observed.InnerExceptions));
            Assert.True(read.IsFaulted);
        }

        [Fact]
        public void ReadHead_FindsTheSameHead_UnderAnAsciiCaseAliasOfTheExecutionId_ButNotUnderAnotherExecution()
        {
            ExecutionBinding binding = Binding();
            InventoryHead head = CommitAll(NewStore(), binding, 2);
            ExecutionBinding alias = InventorySpecimen.Binding(_root.Path, "EXEC-1");

            InventoryHeadRead read = NewStore().ReadHead(alias, Cut(), CancellationToken.None);
            InventoryHeadRead other = NewStore().ReadHead(Binding("exec-2"), Cut(), CancellationToken.None);

            Assert.Equal(InventoryHeadStatus.Found, read.Status);
            Assert.True(InventoryFormat.SameHead(head, read.Head));
            Assert.Equal(InventoryHeadStatus.Absent, other.Status);
        }
        [Fact]
        public void FrameScan_ConsumesStrictByteQuantaAcrossFrames_AndCompletesOnlyAtTheObservedHead()
        {
            ExecutionBinding binding = Binding();
            InventoryStore store = NewStore();
            InventoryHead head = CommitAll(store, binding, 2);
            byte[] before = File.ReadAllBytes(LogPath(binding));
            IInventoryFrameScan scan = store.BeginFrameScan(binding, head, Cut(), CancellationToken.None);
            Assert.NotNull(scan);
            var frames = new List<InventoryHead>();
            long previous = 0;
            bool completed = false;
            MonotonicCut cut = Cut();
            try
            {
                for (long turn = 0; turn <= head.EndOffset + 3; turn++)
                {
                    InventoryFrameScanStep step = scan.Advance(17, cut, CancellationToken.None);
                    Assert.InRange(step.BytesExamined, 0, 17);
                    Assert.InRange(step.NextOffset, previous, head.EndOffset);
                    if (step.Status == InventoryFrameScanStatus.Complete) { completed = true; break; }
                    Assert.True(step.Status == InventoryFrameScanStatus.Scanning || step.Status == InventoryFrameScanStatus.Frame);
                    Assert.True(step.NextOffset > previous || step.Status == InventoryFrameScanStatus.Frame);
                    if (step.Status == InventoryFrameScanStatus.Frame)
                    {
                        Assert.NotNull(step.Metadata);
                        Assert.Equal(frames.Count + 1L, step.Metadata.Revision);
                        Assert.Equal(step.NextOffset, step.FrameEnd.EndOffset);
                        frames.Add(step.FrameEnd);
                    }
                    else { Assert.Null(step.Metadata); Assert.Null(step.FrameEnd); }
                    previous = step.NextOffset;
                }
            }
            finally { scan.Close(); }

            Assert.True(completed);
            Assert.Equal(2, frames.Count);
            Assert.True(InventoryFormat.SameHead(head, frames[1]));
            Assert.Equal(before, File.ReadAllBytes(LogPath(binding)));
            Assert.Equal(0, _tail.Held);
            scan.Close();
            Assert.Equal(InventoryFrameScanStatus.Unavailable, scan.Advance(17, Cut(), CancellationToken.None).Status);
        }

        [Fact]
        public void FrameScan_RejectsADamagedSuffixAfterAnIntactFrame_AndWithdrawalCanResumeTheSameManagedScan()
        {
            ExecutionBinding binding = Binding();
            InventoryStore store = NewStore();
            InventoryHead head = CommitAll(store, binding, 2);
            byte[] original = File.ReadAllBytes(LogPath(binding));
            byte[] damaged = (byte[])original.Clone();
            damaged[damaged.Length - 1] ^= 1;
            File.WriteAllBytes(LogPath(binding), damaged);
            IInventoryFrameScan broken = store.BeginFrameScan(binding, head, Cut(), CancellationToken.None);
            InventoryFrameScanStep first;
            InventoryFrameScanStep suffix;
            try
            {
                first = broken.Advance(head.EndOffset, Cut(), CancellationToken.None);
                suffix = broken.Advance(head.EndOffset, Cut(), CancellationToken.None);
            }
            finally { broken.Close(); }
            Assert.Equal(InventoryFrameScanStatus.Frame, first.Status);
            Assert.Equal(1L, first.FrameEnd.Revision);
            Assert.Equal(InventoryFrameScanStatus.Corrupt, suffix.Status);
            Assert.Null(suffix.Metadata);
            Assert.Equal(damaged, File.ReadAllBytes(LogPath(binding)));
            File.WriteAllBytes(LogPath(binding), original);

            IInventoryFrameScan healthy = store.BeginFrameScan(binding, head, Cut(), CancellationToken.None);
            try
            {
                InventoryFrameScanStep cancelled = healthy.Advance(13, Cut(), new CancellationToken(true));
                Assert.Equal(InventoryFrameScanStatus.Cancelled, cancelled.Status);
                Assert.Equal(0L, cancelled.NextOffset);
                Assert.Equal(0L, cancelled.BytesExamined);
                Assert.Equal(InventoryFrameScanStatus.Frame, healthy.Advance(head.EndOffset, Cut(), CancellationToken.None).Status);
                Assert.Equal(InventoryFrameScanStatus.Frame, healthy.Advance(head.EndOffset, Cut(), CancellationToken.None).Status);
                Assert.Equal(InventoryFrameScanStatus.Complete, healthy.Advance(head.EndOffset, Cut(), CancellationToken.None).Status);
            }
            finally { healthy.Close(); }
            Assert.Equal(original, File.ReadAllBytes(LogPath(binding)));
            Assert.Equal(0, _tail.Held);
        }

        private string SeriesPath(ExecutionBinding b) { return Path.Combine(Folder(b), "series"); }

        [Fact]
        public void ReadSeriesPage_AnIntactOlderPinSurvivesLossOfLaterBytes_WhileTheCurrentPinStillFails()
        {
            ExecutionBinding binding = Binding();
            Directory.CreateDirectory(Folder(binding));
            byte[] first = SeriesRecordOf(binding, 2, 0, 0, 1, null);
            byte[] second = SeriesRecordOf(binding, 3, 1, 1, 1, InventoryFormat.SeriesRecordDigest(first));
            long acceptedEnd = first.Length + second.Length;
            var older = new SampleSeriesReference(1, InventoryFormat.SeriesRecordDigest(first), 2);
            var current = new SampleSeriesReference(2, InventoryFormat.SeriesRecordDigest(second), 3);
            File.WriteAllBytes(SeriesPath(binding), first);
            StoredSeriesPage retained = NewStore().ReadSeriesPage(binding, acceptedEnd, older, false, 0, 1,
                1024 * 1024, 65536, Cut(), CancellationToken.None);
            Assert.Equal(StoredSeriesPageStatus.Found, retained.Status);
            Assert.Equal(SeriesSpecimen.Of(SeriesSpecimen.Sample(1)), SeriesSpecimen.Of(retained.Samples[0]));
            Assert.Equal(1L, retained.Total);
            Assert.True(retained.Exhausted);
            Assert.Equal(StoredSeriesPageStatus.Corrupt, NewStore().ReadSeriesPage(binding, acceptedEnd, current,
                true, 0, 1, 1024 * 1024, 65536, Cut(), CancellationToken.None).Status);
            Assert.Equal(StoredSeriesPageStatus.Corrupt, NewStore().ReadSeriesPage(binding, acceptedEnd, current,
                false, 0, 1, 1024 * 1024, 65536, Cut(), CancellationToken.None).Status);
            Assert.Equal(first, File.ReadAllBytes(SeriesPath(binding)));
            using (var file = new FileStream(SeriesPath(binding), FileMode.Append)) file.Write(second, 0, second.Length);
            StoredSeriesPage healthy = NewStore().ReadSeriesPage(binding, acceptedEnd, current, true, 0, 2,
                1024 * 1024, 65536, Cut(), CancellationToken.None);
            Assert.Equal(StoredSeriesPageStatus.Found, healthy.Status);
            Assert.Equal(2, healthy.Samples.Length);
            Assert.Equal(SeriesSpecimen.Of(SeriesSpecimen.Sample(2)), SeriesSpecimen.Of(healthy.Samples[1]));
            Assert.Equal(0, _tail.Held);
        }

        [Fact]
        public void ReadSeriesPage_RowGraphLimitAndWholeOperationOverlapAreAdmittedSeparately()
        {
            ExecutionBinding binding = Binding();
            Directory.CreateDirectory(Folder(binding));
            byte[] body = InventoryFormat.EncodeSeriesBody(SeriesSpecimen.Producer(), 0,
                ImmutableArray.Create(SeriesSpecimen.Bare()));
            byte[] record = InventoryFormat.EncodeSeriesRecord(2, 0, 0, 1, InventoryFormat.SeriesGenesis(binding), body);
            File.WriteAllBytes(SeriesPath(binding), record);
            var pin = new SampleSeriesReference(1, InventoryFormat.SeriesRecordDigest(record), 2);
            // [Constraint] source-based bare-row accounting: sample(160) and its result/control carrier(96); decoder
            //   wrappers and source/input buffers belong to the whole operation allowance, not MaxDecodedRowBytes.
            Assert.Equal(StoredSeriesPageStatus.Capacity, NewStore().ReadSeriesPage(binding, record.Length,
                pin, true, 0, 1, 1024 * 1024, 255, Cut(), CancellationToken.None).Status);
            StoredSeriesPage healthy = NewStore().ReadSeriesPage(binding, record.Length, pin, true, 0, 1,
                1024 * 1024, 256, Cut(), CancellationToken.None);
            Assert.Equal(StoredSeriesPageStatus.Found, healthy.Status);
            Assert.True(healthy.Samples[0].Own.IsDefault);
            Assert.Null(healthy.Samples[0].Observed);
            Assert.True(healthy.PeakBytes > healthy.RetainedBytes);
            Assert.Equal(record, File.ReadAllBytes(SeriesPath(binding)));
        }

        [Fact]
        public void ReadSeriesPage_FullPrefixDamageAfterAnEarlyMatchCarriesNoPage_AndAdequateCapacityReadsTheSameBytes()
        {
            ExecutionBinding binding = Binding();
            Directory.CreateDirectory(Folder(binding));
            byte[] first = SeriesRecordOf(binding, 2, 0, 0, 512, null);
            byte[] second = SeriesRecordOf(binding, 3, 1, 512, 1, InventoryFormat.SeriesRecordDigest(first));
            using (var file = new FileStream(SeriesPath(binding), FileMode.Create))
            { file.Write(first, 0, first.Length); file.Write(second, 0, second.Length); file.WriteByte(201); }
            long end = first.Length + second.Length;
            var pin = new SampleSeriesReference(513, InventoryFormat.SeriesRecordDigest(second), 3);
            byte[] original = File.ReadAllBytes(SeriesPath(binding));
            StoredSeriesPage small = NewStore().ReadSeriesPage(binding, end, pin, true, 0, 1, 1, 65536,
                Cut(), CancellationToken.None);
            Assert.Equal(StoredSeriesPageStatus.Capacity, small.Status);
            Assert.True(small.Samples.IsDefault);
            StoredSeriesPage healthy = NewStore().ReadSeriesPage(binding, end, pin, true, 0, 1, 2 * 1024 * 1024,
                65536, Cut(), CancellationToken.None);
            Assert.Equal(StoredSeriesPageStatus.Found, healthy.Status);
            Assert.Single(healthy.Samples);
            Assert.Equal(SeriesSpecimen.Of(SeriesSpecimen.Sample(1)), SeriesSpecimen.Of(healthy.Samples[0]));
            Assert.Equal(513L, healthy.Total);
            Assert.False(healthy.Exhausted);
            Assert.InRange(healthy.PeakBytes, healthy.RetainedBytes, 2 * 1024 * 1024);
            byte[] damaged = (byte[])original.Clone();
            damaged[(int)end - 1] ^= 1;
            File.WriteAllBytes(SeriesPath(binding), damaged);
            StoredSeriesPage rejected = NewStore().ReadSeriesPage(binding, end, pin, true, 0, 1, 2 * 1024 * 1024,
                65536, Cut(), CancellationToken.None);
            Assert.Equal(StoredSeriesPageStatus.Corrupt, rejected.Status);
            Assert.True(rejected.Samples.IsDefault);
            Assert.Equal(damaged, File.ReadAllBytes(SeriesPath(binding)));
            File.WriteAllBytes(SeriesPath(binding), original);
            Assert.Equal(StoredSeriesPageStatus.Found, NewStore().ReadSeriesPage(binding, end, pin, true, 512, 1,
                2 * 1024 * 1024, 65536, Cut(), CancellationToken.None).Status);
            Assert.Equal(original, File.ReadAllBytes(SeriesPath(binding)));
            Assert.Equal(0, _tail.Held);
        }

        [Fact]
        public void ReadSeriesPage_ThreeMiProducerAndNestedTextHaveCapacityThenHealthyLosslessProgress_AndEndedCallsHaveNoPage()
        {
            ExecutionBinding binding = Binding();
            Directory.CreateDirectory(Folder(binding));
            string large = new string('\uD800', 3 * 1024 * 1024);
            var producer = new ProducerRef(binding.ExecutionId, large, EvidenceSourceKind.ResourceSeries, 1);
            MachineSample basis = SeriesSpecimen.Sample(71);
            OwnProcessSample old = basis.Own[0];
            var own = new OwnProcessSample(new ProcessRef(old.Process.Pid, old.Process.StartTime,
                new OwnedScope(large, OwnedScopeKind.Execution)), old.CpuPercentOfMachine, old.ProcessorTime,
                old.PrivateBytes, old.IoReadBytes, old.IoWriteBytes);
            var sample = new MachineSample(basis.CpuPercent, basis.CpuBusyTime, basis.CpuCapacityTime,
                basis.MemoryInUseBytes, basis.MemoryAvailableBytes, basis.FreeDiskBytes,
                ImmutableArray.Create<OwnProcessSample>(null, own), null);
            byte[] body = InventoryFormat.EncodeSeriesBody(producer, 0, ImmutableArray.Create(sample));
            byte[] record = InventoryFormat.EncodeSeriesRecord(2, 0, 0, 1, InventoryFormat.SeriesGenesis(binding), body);
            Assert.True(record.Length > 12 * 1024 * 1024);
            File.WriteAllBytes(SeriesPath(binding), record);
            var pin = new SampleSeriesReference(1, InventoryFormat.SeriesRecordDigest(record), 2);
            StoredSeriesPage small = NewStore().ReadSeriesPage(binding, record.Length, pin, true, 0, 1,
                1024 * 1024, 8 * 1024 * 1024, Cut(), CancellationToken.None);
            Assert.Equal(StoredSeriesPageStatus.Capacity, small.Status);
            Assert.True(small.Samples.IsDefault);
            StoredSeriesPage adequate = NewStore().ReadSeriesPage(binding, record.Length, pin, true, 0, 1,
                40 * 1024 * 1024, 8 * 1024 * 1024, Cut(), CancellationToken.None);
            Assert.Equal(StoredSeriesPageStatus.Found, adequate.Status);
            Assert.Single(adequate.Samples);
            Assert.True(adequate.Exhausted);
            Assert.Null(adequate.Samples[0].Own[0]);
            Assert.Equal(large, adequate.Samples[0].Own[1].Process.Scope.ScopeId);
            Assert.Null(adequate.Samples[0].Observed);
            Assert.InRange(adequate.PeakBytes, adequate.RetainedBytes, 40 * 1024 * 1024);
            Assert.Equal(StoredSeriesPageStatus.Cancelled, NewStore().ReadSeriesPage(binding, record.Length,
                pin, true, 0, 1, 40 * 1024 * 1024, 8 * 1024 * 1024, Cut(), new CancellationToken(true)).Status);
            Assert.Equal(StoredSeriesPageStatus.Expired, NewStore(new LapsingClock(1)).ReadSeriesPage(binding,
                record.Length, pin, true, 0, 1, 40 * 1024 * 1024, 8 * 1024 * 1024, ZeroCut(),
                CancellationToken.None).Status);
            Assert.Equal(StoredSeriesPageStatus.Found, NewStore().ReadSeriesPage(binding, record.Length, pin,
                true, 0, 1, 40 * 1024 * 1024, 8 * 1024 * 1024, Cut(), CancellationToken.None).Status);
            Assert.Equal(record, File.ReadAllBytes(SeriesPath(binding)));
            Assert.Equal(0, _tail.Held);
        }

        [Fact]
        public void ReadSeriesPage_AbsentShortAndWrongPinStayDistinctFromCapacity_AndFreshHealthyReadProgresses()
        {
            ExecutionBinding binding = Binding();
            Directory.CreateDirectory(Folder(binding));
            byte[] record = SeriesRecordOf(binding, 2, 0, 0, 1, null);
            var pin = new SampleSeriesReference(1, InventoryFormat.SeriesRecordDigest(record), 2);
            Assert.Equal(StoredSeriesPageStatus.Absent, NewStore().ReadSeriesPage(binding, record.Length, pin,
                true, 0, 1, 1024 * 1024, 65536, Cut(), CancellationToken.None).Status);
            File.WriteAllBytes(SeriesPath(binding), new byte[] { 1, 2, 3 });
            Assert.Equal(StoredSeriesPageStatus.Corrupt, NewStore().ReadSeriesPage(binding, record.Length, pin,
                true, 0, 1, 1024 * 1024, 65536, Cut(), CancellationToken.None).Status);
            File.WriteAllBytes(SeriesPath(binding), record);
            var wrong = new SampleSeriesReference(1, new string('0', 64), 2);
            Assert.Equal(StoredSeriesPageStatus.Corrupt, NewStore().ReadSeriesPage(binding, record.Length, wrong,
                true, 0, 1, 1024 * 1024, 65536, Cut(), CancellationToken.None).Status);
            Assert.Equal(StoredSeriesPageStatus.Found, NewStore().ReadSeriesPage(binding, record.Length, pin,
                true, 0, 1, 1024 * 1024, 65536, Cut(), CancellationToken.None).Status);
            Assert.Equal(record, File.ReadAllBytes(SeriesPath(binding)));
        }

        [Fact]
        public void ReadSeriesBytes_UsesStrictSmallSlicesInsideOneLargeRecord_AndLeavesUnacceptedTailUntouched()
        {
            ExecutionBinding binding = Binding();
            InventoryStore store = NewStore();
            InventoryHead head = CommitAll(store, binding, 1);
            byte[] record = SeriesRecordOf(binding, head.Revision + 1, 0, 0, 512, null);
            Assert.True(record.Length > 64 * 1024);
            Assert.Equal(InventoryCommitStatus.Committed,
                store.AppendSeries(Grant(binding), binding, head, 0, record, Cut(), CancellationToken.None));
            byte[] tail = { 201, 202, 203, 204, 205 };
            using (var file = new FileStream(SeriesPath(binding), FileMode.Append)) file.Write(tail, 0, tail.Length);
            byte[] before = File.ReadAllBytes(SeriesPath(binding));

            StoredSeriesRegion first = store.ReadSeriesBytes(binding, record.Length, 3, 7, Cut(), CancellationToken.None);

            Assert.Equal(StoredSeriesStatus.Found, first.Status);
            Assert.Equal(7, first.Content.Length);
            Assert.Equal(10L, first.NextOffset);
            for (int i = 0; i < first.Content.Length; i++) Assert.Equal(record[i + 3], first.Content[i]);
            long offset = 0;
            var all = new List<byte>();
            MonotonicCut cut = Cut();
            while (offset < record.Length)
            {
                StoredSeriesRegion part = store.ReadSeriesBytes(binding, record.Length, offset, 4096, cut, CancellationToken.None);
                Assert.Equal(StoredSeriesStatus.Found, part.Status);
                Assert.InRange(part.Content.Length, 1, 4096);
                Assert.Equal(offset + part.Content.Length, part.NextOffset);
                all.AddRange(part.Content);
                offset = part.NextOffset;
            }
            StoredSeriesRegion ended = store.ReadSeriesBytes(binding, record.Length, offset, 4096, cut, CancellationToken.None);
            Assert.Equal(StoredSeriesStatus.Found, ended.Status);
            Assert.Empty(ended.Content);
            Assert.Equal(offset, ended.NextOffset);
            Assert.Equal(record, all.ToArray());
            Assert.Equal(before, File.ReadAllBytes(SeriesPath(binding)));
            Assert.Equal(0, _tail.Held);
        }

        [Fact]
        public void ReadSeriesBytes_DistinguishesAbsentShortAndEndedReads_AndAFreshReadProgresses()
        {
            ExecutionBinding binding = Binding();
            InventoryStore store = NewStore();
            InventoryHead head = CommitAll(store, binding, 1);
            Assert.Equal(StoredSeriesStatus.Absent,
                store.ReadSeriesBytes(binding, 9, 0, 3, Cut(), CancellationToken.None).Status);
            File.WriteAllBytes(SeriesPath(binding), new byte[] { 1, 2, 3 });
            Assert.Equal(StoredSeriesStatus.Corrupt,
                store.ReadSeriesBytes(binding, 9, 0, 3, Cut(), CancellationToken.None).Status);
            Assert.Equal(StoredSeriesStatus.Unavailable,
                store.ReadSeriesBytes(binding, 3, -1, 1, Cut(), CancellationToken.None).Status);
            Assert.Equal(StoredSeriesStatus.Unavailable,
                store.ReadSeriesBytes(binding, 3, 0, 0, Cut(), CancellationToken.None).Status);
            Assert.Equal(StoredSeriesStatus.Unavailable,
                store.ReadSeriesBytes(binding, 3, 0, 1, Cut(), new CancellationToken(true)).Status);
            Assert.Equal(StoredSeriesStatus.Expired,
                NewStore(new LapsingClock(1)).ReadSeriesBytes(binding, 3, 0, 1, ZeroCut(), CancellationToken.None).Status);

            StoredSeriesRegion healthy = store.ReadSeriesBytes(binding, 3, 1, 1, Cut(), CancellationToken.None);

            Assert.Equal(StoredSeriesStatus.Found, healthy.Status);
            Assert.Equal(new byte[] { 2 }, healthy.Content);
            Assert.Equal(2L, healthy.NextOffset);
            Assert.Equal(new byte[] { 1, 2, 3 }, File.ReadAllBytes(SeriesPath(binding)));
            Assert.Equal(0, _tail.Held);
        }

        // [Constraint] the series record of batch `batch` pinned at `revision`, chained to `previous` (genesis for
        //   null).
        private static byte[] SeriesRecordOf(ExecutionBinding binding, long revision, long batch, long first, int count, string previous)
        {
            byte[] body = InventoryFormat.EncodeSeriesBody(SeriesSpecimen.Producer(), batch, SeriesSpecimen.Batch(first + 1, count));
            return InventoryFormat.EncodeSeriesRecord(revision, batch, first, count, previous ?? InventoryFormat.SeriesGenesis(binding), body);
        }

        [Fact]
        public void AppendSeries_WritesPastTheAcceptedEnd_DroppingOnlyUnacceptedBytes_AndReadSeriesStopsAtThePinnedEnd()
        {
            ExecutionBinding binding = Binding();
            InventoryStore store = NewStore();
            InventoryHead head = CommitAll(store, binding, 1);
            byte[] first = SeriesRecordOf(binding, head.Revision + 1, 0, 0, 2, null);
            byte[] residue = new byte[8192];
            for (int i = 0; i < residue.Length; i++) residue[i] = 9;

            Assert.Equal(InventoryCommitStatus.Committed, store.AppendSeries(Grant(binding), binding, head, 0, first, Cut(), CancellationToken.None));
            using (var series = new FileStream(SeriesPath(binding), FileMode.Append)) series.Write(residue, 0, residue.Length);
            StoredSeries pinned = store.ReadSeries(binding, first.Length, 0, 1 << 20, Cut(), CancellationToken.None);
            byte[] again = SeriesRecordOf(binding, head.Revision + 1, 0, 0, 3, null);
            Assert.Equal(InventoryCommitStatus.Committed, store.AppendSeries(Grant(binding), binding, head, 0, again, Cut(), CancellationToken.None));

            Assert.Equal(StoredSeriesStatus.Found, pinned.Status);
            Assert.Equal(first, pinned.Content);
            Assert.Equal(first.Length, pinned.NextOffset);
            Assert.Equal(again, File.ReadAllBytes(SeriesPath(binding)));
        }

        [Fact]
        public void ReadSeries_ReturnsWholeRecordsWithinTheByteBudget_AtLeastOne_AndNoBytePastTheEnd()
        {
            ExecutionBinding binding = Binding();
            InventoryStore store = NewStore();
            byte[] first = SeriesRecordOf(binding, 2, 0, 0, 1, null);
            byte[] second = SeriesRecordOf(binding, 3, 1, 1, 1, InventoryFormat.SeriesRecordDigest(first));
            Directory.CreateDirectory(Folder(binding));
            using (var series = new FileStream(SeriesPath(binding), FileMode.Create)) { series.Write(first, 0, first.Length); series.Write(second, 0, second.Length); series.Write(first, 0, 5); }
            long end = first.Length + second.Length;

            StoredSeries one = store.ReadSeries(binding, end, 0, 1, Cut(), CancellationToken.None);
            StoredSeries rest = store.ReadSeries(binding, end, one.NextOffset, end, Cut(), CancellationToken.None);
            StoredSeries both = store.ReadSeries(binding, end, 0, end, Cut(), CancellationToken.None);
            StoredSeries pastEnd = store.ReadSeries(binding, end + 5, 0, end + 5, Cut(), CancellationToken.None);

            Assert.Equal(first, one.Content);
            Assert.Equal(second, rest.Content);
            Assert.Equal(end, both.NextOffset);
            Assert.Equal(StoredSeriesStatus.Corrupt, pastEnd.Status);
        }

        [Fact]
        public void AppendSeries_ChangesNothing_ForAnotherPublishedHead_AShortSeries_OrAStaleClosedOrInadmissibleCall()
        {
            ExecutionBinding binding = Binding();
            InventoryStore store = NewStore();
            InventoryHead head = CommitAll(store, binding, 2);
            byte[] record = SeriesRecordOf(binding, head.Revision + 1, 0, 0, 1, null);

            InventoryCommitStatus conflict = store.AppendSeries(Grant(binding), binding, new InventoryHead(1, head.EndOffset, head.TailDigest), 0, SeriesRecordOf(binding, 2, 0, 0, 1, null), Cut(), CancellationToken.None);
            InventoryCommitStatus missingSeries = store.AppendSeries(Grant(binding), binding, head, 10, record, Cut(), CancellationToken.None);
            InventoryCommitStatus wrongRevision = store.AppendSeries(Grant(binding), binding, head, 0, SeriesRecordOf(binding, head.Revision, 0, 0, 1, null), Cut(), CancellationToken.None);
            InventoryCommitStatus genesis = store.AppendSeries(Grant(binding), binding, Genesis, 0, SeriesRecordOf(binding, 1, 0, 0, 1, null), Cut(), CancellationToken.None);
            _tail.Answer = BeginTailStatus.Stale;
            InventoryCommitStatus stale = store.AppendSeries(Grant(binding), binding, head, 0, record, Cut(), CancellationToken.None);

            _tail.Answer = BeginTailStatus.Admitted;
            bool absentAfterRefusals = !File.Exists(SeriesPath(binding));
            File.WriteAllBytes(SeriesPath(binding), new byte[] { 1, 2, 3 });
            InventoryCommitStatus shortSeries = store.AppendSeries(Grant(binding), binding, head, 10, record, Cut(), CancellationToken.None);

            Assert.Equal(InventoryCommitStatus.Conflict, conflict);
            Assert.True(absentAfterRefusals);
            Assert.Equal(InventoryCommitStatus.Corrupt, missingSeries);
            Assert.Equal(InventoryCommitStatus.NotSubmitted, wrongRevision);
            Assert.Equal(InventoryCommitStatus.NotSubmitted, genesis);
            Assert.Equal(InventoryCommitStatus.Stale, stale);
            Assert.Equal(InventoryCommitStatus.Corrupt, shortSeries);
            Assert.Equal(new byte[] { 1, 2, 3 }, File.ReadAllBytes(SeriesPath(binding)));
        }

        [Fact]
        public void ReadSeries_IsAbsentOnlyBeneathAnExistingRoot_AndAShorterSeriesIsCorrupt_NeverRepaired()
        {
            ExecutionBinding binding = Binding();
            InventoryStore store = NewStore();
            CommitAll(store, binding, 1);
            StoredSeries absent = store.ReadSeries(binding, 10, 0, 10, Cut(), CancellationToken.None);
            File.WriteAllBytes(SeriesPath(binding), new byte[] { 1, 2, 3 });
            StoredSeries shorter = store.ReadSeries(binding, 10, 0, 10, Cut(), CancellationToken.None);

            Assert.Equal(StoredSeriesStatus.Absent, absent.Status);
            Assert.Equal(StoredSeriesStatus.Corrupt, shorter.Status);
            Assert.Equal(3, new FileInfo(SeriesPath(binding)).Length);
        }

        private string Scratch(byte[] bytes)
        {
            string folder = Path.Combine(_root.Path, "scratch");
            Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, "out-" + Guid.NewGuid().ToString("N") + ".mp4");
            File.WriteAllBytes(path, bytes);
            return path;
        }

        private static Mega.TestExecutionEvidence.Maintains_EvidenceInventory.ContentBinding Bound(byte[] bytes)
        {
            return new Mega.TestExecutionEvidence.Maintains_EvidenceInventory.ContentBinding(bytes.Length, InventoryFormat.Sha256Hex(bytes));
        }

        private static readonly byte[] Video = { 0, 0, 0, 24, 102, 116, 121, 112, 105, 115, 111, 109, 1, 2, 3, 4 };

        [Fact]
        public void AdoptScratch_PublishesAnExactCopyUnderTheGeneration_AndLeavesTheScratchUnchanged()
        {
            ExecutionBinding binding = Binding();
            string scratch = Scratch(Video);
            string target = PayloadPath(binding, "item-2-r5");

            StoreOutcome adopted = NewStore().AdoptScratch(Grant(binding), binding, "item-2-r5", scratch, Bound(Video), Cut(), CancellationToken.None);
            StoredPayload read = NewStore().ReadPayload(binding, "item-2-r5", 0, 1000, Cut(), CancellationToken.None);

            Assert.Equal(StoreOutcomeStatus.Committed, adopted.Status);
            Assert.Equal("item-2-r5", adopted.WriteIdentity);
            Assert.False(adopted.CleanupOwed);
            Assert.Equal(Video, File.ReadAllBytes(target));
            Assert.Equal(Video, read.Bytes);
            Assert.False(File.Exists(target + ".tmp"));
            Assert.Equal(Video, File.ReadAllBytes(scratch));
            Assert.Equal(1, _tail.Begun);
            Assert.Equal(0, _tail.Held);
        }

        [Fact]
        public void AdoptScratch_IsBindingMismatchAndPublishesNothing_WhenTheScratchIsNotTheQualifiedBytes()
        {
            ExecutionBinding binding = Binding();
            byte[] changed = (byte[])Video.Clone();
            changed[15] = 9;
            string sameLength = Scratch(changed);
            string longer = Scratch(new byte[Video.Length + 1]);
            string target = PayloadPath(binding, "item-2-r5");

            StoreOutcome digest = NewStore().AdoptScratch(Grant(binding), binding, "item-2-r5", sameLength, Bound(Video), Cut(), CancellationToken.None);
            StoreOutcome length = NewStore().AdoptScratch(Grant(binding), binding, "item-2-r5", longer, Bound(Video), Cut(), CancellationToken.None);

            Assert.Equal(StoreOutcomeStatus.BindingMismatch, digest.Status);
            Assert.False(digest.CleanupOwed);
            Assert.Equal(StoreOutcomeStatus.BindingMismatch, length.Status);
            Assert.False(File.Exists(target));
            Assert.False(File.Exists(target + ".tmp"));
            Assert.Equal(changed, File.ReadAllBytes(sameLength));
        }

        [Fact]
        public void AdoptScratch_IsUnavailableAndPublishesNothing_ForAMissingScratch_OrOneAWriterStillHolds()
        {
            ExecutionBinding binding = Binding();
            string scratch = Scratch(Video);
            string target = PayloadPath(binding, "item-2-r5");

            StoreOutcome missing = NewStore().AdoptScratch(Grant(binding), binding, "item-2-r5", Path.Combine(_root.Path, "scratch", "absent.mp4"), Bound(Video), Cut(), CancellationToken.None);
            StoreOutcome held;
            using (new FileStream(scratch, FileMode.Open, FileAccess.ReadWrite, FileShare.Read))
            {
                held = NewStore().AdoptScratch(Grant(binding), binding, "item-2-r5", scratch, Bound(Video), Cut(), CancellationToken.None);
            }
            StoreOutcome released = NewStore().AdoptScratch(Grant(binding), binding, "item-2-r5", scratch, Bound(Video), Cut(), CancellationToken.None);

            Assert.Equal(StoreOutcomeStatus.Unavailable, missing.Status);
            Assert.Equal(StoreOutcomeStatus.Unavailable, held.Status);
            Assert.False(held.CleanupOwed);
            Assert.Equal(StoreOutcomeStatus.Committed, released.Status);
            Assert.Equal(Video, File.ReadAllBytes(target));
        }

        // [Constraint] the adoption's elapsed checks in order: entry; before the root probe; before the payload folder;
        //   before the scratch open; before the temporary open; before each slice read (two for these bytes); before
        //   the flush; before each read-back slice (two); before the rename.
        [Fact]
        public void AdoptScratch_RemovesItsTemporaryAndPublishesNothing_WhenTheCutLapsesAtAnyCheckBeforeTheRename()
        {
            ExecutionBinding binding = Binding();
            string scratch = Scratch(Video);
            string target = PayloadPath(binding, "item-2-r5");
            for (int k = 0; k < 11; k++)
            {
                StoreOutcome lapsed = NewStore(new LapsingClock(k)).AdoptScratch(Grant(binding), binding, "item-2-r5", scratch, Bound(Video), ZeroCut(), CancellationToken.None);

                Assert.True(StoreOutcomeStatus.NotPublished == lapsed.Status, "k=" + k + " answered " + lapsed.Status);
                Assert.False(lapsed.CleanupOwed);
                Assert.False(File.Exists(target));
                Assert.False(File.Exists(target + ".tmp"));
            }
            Assert.Equal(StoreOutcomeStatus.Committed, NewStore(new LapsingClock(11)).AdoptScratch(Grant(binding), binding, "item-2-r5", scratch, Bound(Video), ZeroCut(), CancellationToken.None).Status);
            Assert.Equal(Video, File.ReadAllBytes(target));
            Assert.Equal(0, _tail.Held);
        }

        // [Constraint] a mismatch is classified at its actual end: the length mismatch after the fourth check (entry,
        //   root probe, payload folder, scratch open), the digest mismatch after the tenth (the read-back's second).
        [Fact]
        public void AdoptScratch_AnswersAMismatchFoundAfterTheCutLapsed_NotPublished_AndBindingMismatchJustBefore()
        {
            ExecutionBinding binding = Binding();
            byte[] changed = (byte[])Video.Clone();
            changed[15] = 9;
            string sameLength = Scratch(changed);
            string longer = Scratch(new byte[Video.Length + 1]);

            StoreOutcomeStatus lengthLapsed = NewStore(new LapsingClock(4)).AdoptScratch(Grant(binding), binding, "item-2-r5", longer, Bound(Video), ZeroCut(), CancellationToken.None).Status;
            StoreOutcomeStatus lengthInTime = NewStore(new LapsingClock(5)).AdoptScratch(Grant(binding), binding, "item-2-r5", longer, Bound(Video), ZeroCut(), CancellationToken.None).Status;
            StoreOutcomeStatus digestLapsed = NewStore(new LapsingClock(10)).AdoptScratch(Grant(binding), binding, "item-2-r5", sameLength, Bound(Video), ZeroCut(), CancellationToken.None).Status;
            StoreOutcomeStatus digestInTime = NewStore(new LapsingClock(11)).AdoptScratch(Grant(binding), binding, "item-2-r5", sameLength, Bound(Video), ZeroCut(), CancellationToken.None).Status;

            Assert.Equal(StoreOutcomeStatus.NotPublished, lengthLapsed);
            Assert.Equal(StoreOutcomeStatus.BindingMismatch, lengthInTime);
            Assert.Equal(StoreOutcomeStatus.NotPublished, digestLapsed);
            Assert.Equal(StoreOutcomeStatus.BindingMismatch, digestInTime);
            Assert.False(File.Exists(PayloadPath(binding, "item-2-r5")));
            Assert.False(File.Exists(PayloadPath(binding, "item-2-r5") + ".tmp"));
        }

        [Fact]
        public void AdoptScratchAndDeletePayload_ChangeNothing_WhenAdmissionRefusesOrTheRequestIsInadmissible()
        {
            ExecutionBinding binding = Binding();
            string scratch = Scratch(Video);
            InventoryStore store = NewStore();
            Assert.Equal(StoreOutcomeStatus.Committed, store.WritePayload(Grant(binding), binding, "item-1-r1", ImmutableArray.Create<byte>(1, 2), Cut(), CancellationToken.None).Status);
            int begun = _tail.Begun;

            StoreOutcome relative = store.AdoptScratch(Grant(binding), binding, "item-2-r5", "scratch\\out.mp4", Bound(Video), Cut(), CancellationToken.None);
            StoreOutcome badDigest = store.AdoptScratch(Grant(binding), binding, "item-2-r5", scratch, new Mega.TestExecutionEvidence.Maintains_EvidenceInventory.ContentBinding(Video.Length, "ABC"), Cut(), CancellationToken.None);
            StoreOutcome badName = store.DeletePayload(Grant(binding), binding, "..\\head", Cut(), CancellationToken.None);
            int afterInadmissible = _tail.Begun;
            _tail.Answer = BeginTailStatus.Stale;
            StoreOutcome staleAdopt = store.AdoptScratch(Grant(binding), binding, "item-2-r5", scratch, Bound(Video), Cut(), CancellationToken.None);
            StoreOutcome staleDelete = store.DeletePayload(Grant(binding), binding, "item-1-r1", Cut(), CancellationToken.None);
            _tail.Answer = BeginTailStatus.Closed;
            StoreOutcome closedDelete = store.DeletePayload(Grant(binding), binding, "item-1-r1", Cut(), CancellationToken.None);

            Assert.Equal(StoreOutcomeStatus.NotSubmitted, relative.Status);
            Assert.Equal(StoreOutcomeStatus.NotSubmitted, badDigest.Status);
            Assert.Equal(StoreOutcomeStatus.NotSubmitted, badName.Status);
            Assert.Equal(begun, afterInadmissible);
            Assert.Equal(StoreOutcomeStatus.Stale, staleAdopt.Status);
            Assert.Equal(StoreOutcomeStatus.Stale, staleDelete.Status);
            Assert.Equal(StoreOutcomeStatus.Closed, closedDelete.Status);
            Assert.False(File.Exists(PayloadPath(binding, "item-2-r5")));
            Assert.Equal(new byte[] { 1, 2 }, File.ReadAllBytes(PayloadPath(binding, "item-1-r1")));
            Assert.Equal(0, _tail.Held);
        }

        [Fact]
        public void DeletePayload_IsCommittedOnlyAfterTheReReadFindsNoName_AndAnAbsentPayloadIsAlreadyAbsent()
        {
            ExecutionBinding binding = Binding();
            InventoryStore store = NewStore();
            Assert.Equal(StoreOutcomeStatus.Committed, store.WritePayload(Grant(binding), binding, "item-1-r1", ImmutableArray.Create<byte>(1, 2), Cut(), CancellationToken.None).Status);

            StoreOutcome deleted = NewStore().DeletePayload(Grant(binding), binding, "item-1-r1", Cut(), CancellationToken.None);
            StoreOutcome again = NewStore().DeletePayload(Grant(binding), binding, "item-1-r1", Cut(), CancellationToken.None);
            StoreOutcome neverWritten = NewStore().DeletePayload(Grant(binding), Binding("exec-2"), "item-1-r1", Cut(), CancellationToken.None);

            Assert.Equal(StoreOutcomeStatus.Committed, deleted.Status);
            Assert.False(File.Exists(PayloadPath(binding, "item-1-r1")));
            Assert.Equal(StoreOutcomeStatus.AlreadyAbsent, again.Status);
            Assert.Equal(StoreOutcomeStatus.NotSubmitted, neverWritten.Status);
            Assert.Equal(StoreOutcomeStatus.AlreadyAbsent, NewStore().DeletePayload(Grant(Binding("exec-2")), Binding("exec-2"), "item-1-r1", Cut(), CancellationToken.None).Status);
            Assert.Equal(0, _tail.Held);
        }

        [Fact]
        public void DeletePayload_IsUnestablishedAndKeepsTheBytes_WhileAReaderHoldsThePayloadWithoutDeleteSharing()
        {
            ExecutionBinding binding = Binding();
            Assert.Equal(StoreOutcomeStatus.Committed, NewStore().WritePayload(Grant(binding), binding, "item-1-r1", ImmutableArray.Create<byte>(1, 2), Cut(), CancellationToken.None).Status);
            string target = PayloadPath(binding, "item-1-r1");

            StoreOutcome held;
            using (new FileStream(target, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                held = NewStore().DeletePayload(Grant(binding), binding, "item-1-r1", Cut(), CancellationToken.None);
            }
            bool keptWhileHeld = File.Exists(target);
            StoreOutcome released = NewStore().DeletePayload(Grant(binding), binding, "item-1-r1", Cut(), CancellationToken.None);

            Assert.Equal(StoreOutcomeStatus.EndedUnestablished, held.Status);
            Assert.True(keptWhileHeld);
            Assert.Equal(StoreOutcomeStatus.Committed, released.Status);
            Assert.False(File.Exists(target));
        }

        [Fact]
        public void DeletePayload_IsUnavailableAndDeletesNothing_BeneathARootThatIsNotThere()
        {
            string missingRoot = Path.Combine(_root.Path, "gone");
            var binding = InventorySpecimen.Binding(missingRoot, "exec-1");
            var store = new InventoryStore(new StorageRoot(missingRoot), _tail, _clock);

            Assert.Equal(StoreOutcomeStatus.Unavailable, store.DeletePayload(Grant(binding), binding, "item-1-r1", Cut(), CancellationToken.None).Status);
            Assert.False(Directory.Exists(missingRoot));
        }

        // [Constraint] the deletion's elapsed checks in order: entry; before the root probe; before the first presence
        //   observation; before the delete; after the delete, before the absence re-read.
        [Fact]
        public void DeletePayload_KeepsThePayloadForALapseBeforeTheDelete_AndIsUnestablishedForOneAfterIt()
        {
            ExecutionBinding binding = Binding();
            string target = PayloadPath(binding, "item-1-r1");
            for (int k = 0; k < 5; k++)
            {
                if (!File.Exists(target)) Assert.Equal(StoreOutcomeStatus.Committed, NewStore().WritePayload(Grant(binding), binding, "item-1-r1", ImmutableArray.Create<byte>(1, 2), Cut(), CancellationToken.None).Status);

                StoreOutcome lapsed = NewStore(new LapsingClock(k)).DeletePayload(Grant(binding), binding, "item-1-r1", ZeroCut(), CancellationToken.None);

                StoreOutcomeStatus expected = k < 4 ? StoreOutcomeStatus.NotPublished : StoreOutcomeStatus.EndedUnestablished;
                Assert.True(expected == lapsed.Status, "k=" + k + " answered " + lapsed.Status);
                Assert.True((k < 4) == File.Exists(target), "k=" + k + " payload");
            }
            Assert.Equal(StoreOutcomeStatus.Committed, NewStore().WritePayload(Grant(binding), binding, "item-1-r1", ImmutableArray.Create<byte>(1, 2), Cut(), CancellationToken.None).Status);
            Assert.Equal(StoreOutcomeStatus.Committed, NewStore(new LapsingClock(5)).DeletePayload(Grant(binding), binding, "item-1-r1", ZeroCut(), CancellationToken.None).Status);
            Assert.Equal(0, _tail.Held);
        }

        [Fact]
        public void ListWrites_ListsThisExecutionsPayloadsAndTemporaries_InOrdinalOrder_AndNothingElse()
        {
            ExecutionBinding binding = Binding();
            ExecutionBinding other = Binding("exec-2");
            InventoryStore store = NewStore();
            Assert.Equal(StoreOutcomeStatus.Committed, store.WritePayload(Grant(binding), binding, "item-2-r4", ImmutableArray.Create<byte>(1), Cut(), CancellationToken.None).Status);
            Assert.Equal(StoreOutcomeStatus.Committed, store.WritePayload(Grant(binding), binding, "item-10-r9", ImmutableArray.Create<byte>(2), Cut(), CancellationToken.None).Status);
            Assert.Equal(StoreOutcomeStatus.Committed, store.WritePayload(Grant(other), other, "item-7-r1", ImmutableArray.Create<byte>(3), Cut(), CancellationToken.None).Status);
            File.WriteAllBytes(PayloadPath(binding, "item-3-r5.tmp"), new byte[] { 4 });
            File.WriteAllBytes(PayloadPath(binding, "Not Ours.bin"), new byte[] { 5 });
            Directory.CreateDirectory(PayloadPath(binding, "nested"));
            File.WriteAllBytes(Path.Combine(Folder(binding), "stray"), new byte[] { 6 });
            int begun = _tail.Begun;

            StoredWrites listed = NewStore().ListWrites(binding, Cut(), CancellationToken.None);
            StoredWrites otherListed = NewStore().ListWrites(other, Cut(), CancellationToken.None);

            Assert.Equal(StoredPayloadStatus.Read, listed.Status);
            Assert.Equal(new[] { "item-10-r9", "item-2-r4", "item-3-r5.tmp" }, listed.WriteIdentities);
            Assert.Equal(new[] { "item-7-r1" }, otherListed.WriteIdentities);
            Assert.Equal(begun, _tail.Begun);
        }

        [Fact]
        public void ListWrites_IsAbsentAndEmptyOnlyBeneathAnExistingRoot_AndUnavailableWithoutItOrForAnotherRoot()
        {
            ExecutionBinding binding = Binding();
            string missingRoot = Path.Combine(_root.Path, "gone");
            var gone = new InventoryStore(new StorageRoot(missingRoot), _tail, _clock);

            StoredWrites never = NewStore().ListWrites(binding, Cut(), CancellationToken.None);
            StoredWrites rootless = gone.ListWrites(InventorySpecimen.Binding(missingRoot, "exec-1"), Cut(), CancellationToken.None);
            StoredWrites foreign = NewStore().ListWrites(InventorySpecimen.Binding(missingRoot, "exec-1"), Cut(), CancellationToken.None);

            Assert.Equal(StoredPayloadStatus.Absent, never.Status);
            Assert.Empty(never.WriteIdentities);
            Assert.Equal(StoredPayloadStatus.Unavailable, rootless.Status);
            Assert.Empty(rootless.WriteIdentities);
            Assert.Equal(StoredPayloadStatus.Unavailable, foreign.Status);
            Assert.False(Directory.Exists(missingRoot));
        }

        // [Constraint] the listing's elapsed checks in order: entry; after the root probe, before the listing; at the
        //   end. A lapse at any of them is Expired with no names; a withdrawal is Unavailable.
        [Fact]
        public void ListWrites_AnswersExpiredWithNoNames_AtEveryCheck_AndUnavailableForAWithdrawal()
        {
            ExecutionBinding binding = Binding();
            Assert.Equal(StoreOutcomeStatus.Committed, NewStore().WritePayload(Grant(binding), binding, "item-1-r1", ImmutableArray.Create<byte>(1), Cut(), CancellationToken.None).Status);
            for (int k = 0; k < 3; k++)
            {
                StoredWrites lapsed = NewStore(new LapsingClock(k)).ListWrites(binding, ZeroCut(), CancellationToken.None);
                Assert.True(lapsed.Status == StoredPayloadStatus.Expired, "k=" + k + " answered " + lapsed.Status);
                Assert.Empty(lapsed.WriteIdentities);
            }
            StoredWrites whole = NewStore(new LapsingClock(3)).ListWrites(binding, ZeroCut(), CancellationToken.None);
            StoredWrites withdrawn;
            using (var cancelled = new CancellationTokenSource())
            {
                cancelled.Cancel();
                withdrawn = NewStore().ListWrites(binding, Cut(), cancelled.Token);
            }

            Assert.Equal(StoredPayloadStatus.Read, whole.Status);
            Assert.Equal(new[] { "item-1-r1" }, whole.WriteIdentities);
            Assert.Equal(StoredPayloadStatus.Unavailable, withdrawn.Status);
        }

        [Fact]
        public void RemoveUnreferenced_IsCommittedOnlyAfterTheReReadFindsNoName_AndTouchesNoOtherFile()
        {
            ExecutionBinding binding = Binding();
            InventoryStore store = NewStore();
            Assert.Equal(StoreOutcomeStatus.Committed, store.WritePayload(Grant(binding), binding, "item-1-r1", ImmutableArray.Create<byte>(1, 2), Cut(), CancellationToken.None).Status);
            Assert.Equal(StoreOutcomeStatus.Committed, store.WritePayload(Grant(binding), binding, "item-2-r2", ImmutableArray.Create<byte>(3), Cut(), CancellationToken.None).Status);
            File.WriteAllBytes(PayloadPath(binding, "item-3-r3.tmp"), new byte[] { 4 });

            StoreOutcome removed = NewStore().RemoveUnreferenced(Grant(binding), binding, "item-2-r2", Cut(), CancellationToken.None);
            StoreOutcome temporary = NewStore().RemoveUnreferenced(Grant(binding), binding, "item-3-r3.tmp", Cut(), CancellationToken.None);
            StoreOutcome again = NewStore().RemoveUnreferenced(Grant(binding), binding, "item-2-r2", Cut(), CancellationToken.None);

            Assert.Equal(StoreOutcomeStatus.Committed, removed.Status);
            Assert.Equal("item-2-r2", removed.WriteIdentity);
            Assert.Equal(StoreOutcomeStatus.Committed, temporary.Status);
            Assert.Equal(StoreOutcomeStatus.AlreadyAbsent, again.Status);
            Assert.False(File.Exists(PayloadPath(binding, "item-2-r2")));
            Assert.False(File.Exists(PayloadPath(binding, "item-3-r3.tmp")));
            Assert.Equal(new byte[] { 1, 2 }, File.ReadAllBytes(PayloadPath(binding, "item-1-r1")));
            Assert.Equal(new[] { "item-1-r1" }, NewStore().ListWrites(binding, Cut(), CancellationToken.None).WriteIdentities);
            Assert.Equal(5, _tail.Begun);
            Assert.Equal(0, _tail.Held);
        }

        [Fact]
        public void RemoveUnreferenced_KeepsTheBytes_WhileAReaderHoldsThem_WhenAdmissionRefuses_OrForAnInadmissibleName()
        {
            ExecutionBinding binding = Binding();
            Assert.Equal(StoreOutcomeStatus.Committed, NewStore().WritePayload(Grant(binding), binding, "item-1-r1", ImmutableArray.Create<byte>(1, 2), Cut(), CancellationToken.None).Status);
            string target = PayloadPath(binding, "item-1-r1");

            StoreOutcome held;
            using (new FileStream(target, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                held = NewStore().RemoveUnreferenced(Grant(binding), binding, "item-1-r1", Cut(), CancellationToken.None);
            }
            int begun = _tail.Begun;
            StoreOutcome badName = NewStore().RemoveUnreferenced(Grant(binding), binding, "..\\head", Cut(), CancellationToken.None);
            StoreOutcome otherGrant = NewStore().RemoveUnreferenced(Grant(Binding("exec-2")), binding, "item-1-r1", Cut(), CancellationToken.None);
            int afterInadmissible = _tail.Begun;
            _tail.Answer = BeginTailStatus.Stale;
            StoreOutcome stale = NewStore().RemoveUnreferenced(Grant(binding), binding, "item-1-r1", Cut(), CancellationToken.None);
            _tail.Answer = BeginTailStatus.Closed;
            StoreOutcome closed = NewStore().RemoveUnreferenced(Grant(binding), binding, "item-1-r1", Cut(), CancellationToken.None);

            Assert.Equal(StoreOutcomeStatus.EndedUnestablished, held.Status);
            Assert.Equal(StoreOutcomeStatus.NotSubmitted, badName.Status);
            Assert.Equal(StoreOutcomeStatus.NotSubmitted, otherGrant.Status);
            Assert.Equal(begun, afterInadmissible);
            Assert.Equal(StoreOutcomeStatus.Stale, stale.Status);
            Assert.Equal(StoreOutcomeStatus.Closed, closed.Status);
            Assert.Equal(new byte[] { 1, 2 }, File.ReadAllBytes(target));
            Assert.Equal(0, _tail.Held);
        }

        // [Constraint] the removal's elapsed checks, those of DeletePayload in order: entry; before the root probe;
        //   before the first presence observation; before the delete; after the delete, before the absence re-read.
        [Fact]
        public void RemoveUnreferenced_KeepsThePayloadForALapseBeforeTheDelete_AndIsUnestablishedForOneAfterIt()
        {
            ExecutionBinding binding = Binding();
            string target = PayloadPath(binding, "item-1-r1");
            for (int k = 0; k < 5; k++)
            {
                if (!File.Exists(target)) Assert.Equal(StoreOutcomeStatus.Committed, NewStore().WritePayload(Grant(binding), binding, "item-1-r1", ImmutableArray.Create<byte>(1, 2), Cut(), CancellationToken.None).Status);

                StoreOutcome lapsed = NewStore(new LapsingClock(k)).RemoveUnreferenced(Grant(binding), binding, "item-1-r1", ZeroCut(), CancellationToken.None);

                StoreOutcomeStatus expected = k < 4 ? StoreOutcomeStatus.NotPublished : StoreOutcomeStatus.EndedUnestablished;
                Assert.True(expected == lapsed.Status, "k=" + k + " answered " + lapsed.Status);
                Assert.True((k < 4) == File.Exists(target), "k=" + k + " payload");
            }
            Assert.Equal(StoreOutcomeStatus.Committed, NewStore().WritePayload(Grant(binding), binding, "item-1-r1", ImmutableArray.Create<byte>(1, 2), Cut(), CancellationToken.None).Status);
            Assert.Equal(StoreOutcomeStatus.Committed, NewStore(new LapsingClock(5)).RemoveUnreferenced(Grant(binding), binding, "item-1-r1", ZeroCut(), CancellationToken.None).Status);
            Assert.Equal(0, _tail.Held);
        }
    }
}
