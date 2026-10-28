// ◆ Unit cases for SliceRules: the ReviewFilter per-list table, represented time by clock domain, gaps only, the
//   derived jobs and triggers, paging with the filter-bound continuation, and the live list shapes.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;
using Mega.TestExecutionReview.Serves_ReviewReads;
using Mega.TestExecutionReview.Serves_ReviewReads.Reads_ReviewSlices;
using Xunit;

namespace Mega.Tests.TestExecutionReview.Serves_ReviewReads.Reads_ReviewSlices
{
    public sealed class SliceRulesUnitTest
    {
        private const string Source = "F:manifest-1";

        private sealed class Rows
        {
            internal readonly List<TimelineEntry> Timeline = new List<TimelineEntry>();
            internal readonly List<IndexEntry> Index = new List<IndexEntry>();
            internal readonly List<SealedJob> Jobs = new List<SealedJob>();
            internal readonly List<TriggerFact> Triggers = new List<TriggerFact>();
            internal readonly List<EvidenceGap> Gaps = new List<EvidenceGap>();

            internal ReviewSlice Slice(ReviewFilter filter, int maxItems = 1000, int list = 0, int row = 0, bool final = true)
            {
                return SliceRules.Slice(ReviewStatus.Found, final, Source, SliceRules.FilterDigest(filter), filter, maxItems, list, row,
                    Timeline.ToImmutableArray(), Index.ToImmutableArray(), Jobs.ToImmutableArray(), Triggers.ToImmutableArray(), Gaps.ToImmutableArray());
            }
        }

        private static string[] CommandIds(ReviewSlice slice)
        {
            var ids = new List<string>();
            foreach (TimelineEntry entry in slice.Timeline) ids.Add(entry.Kind == TimelineEntryKind.Command ? entry.Command.Admission.Reference.AdmissionId : entry.Lifecycle.Identity);
            return ids.ToArray();
        }

        private static string[] ItemIds(ReviewSlice slice)
        {
            var ids = new List<string>();
            foreach (IndexEntry entry in slice.Index) ids.Add(entry.Item.ItemId);
            return ids.ToArray();
        }

        private static string[] JobIds(ReviewSlice slice)
        {
            var ids = new List<string>();
            foreach (SealedJob job in slice.Jobs) ids.Add(job.Job.JobId);
            return ids.ToArray();
        }

        private static string[] TriggerIds(ReviewSlice slice)
        {
            var ids = new List<string>();
            foreach (TriggerFact trigger in slice.Triggers) ids.Add(trigger.TriggerId);
            return ids.ToArray();
        }

        private static string[] GapIds(ReviewSlice slice)
        {
            var ids = new List<string>();
            foreach (EvidenceGap gap in slice.Gaps) ids.Add(gap.GapId);
            return ids.ToArray();
        }


        // [Constraint] P1 sequence: each list by its command context; a row with none (lifecycle, entry, trigger,
        //   every gap) is excluded and counted; the job pinning the returned entry follows it.
        [Fact]
        public void Slice_MatchesEachListByItsCommandContext_AndCountsRowsWithNone_ForANarrowedSequenceRange()
        {
            var rows = new Rows();
            rows.Timeline.Add(ReviewRows.Command(5, 10));
            rows.Timeline.Add(ReviewRows.Command(9, 20));
            rows.Timeline.Add(ReviewRows.Lifecycle("life-5", 11, 5));
            rows.Timeline.Add(ReviewRows.Lifecycle("life-none", 12));
            rows.Index.Add(ReviewRows.Entry("item-5", new[] { ReviewRows.Use(ItemRole.AdmittedStill, 5) }));
            rows.Index.Add(ReviewRows.Entry("item-9", new[] { ReviewRows.Use(ItemRole.AdmittedStill, 9) }));
            rows.Index.Add(ReviewRows.Entry("item-none", new[] { ReviewRows.Use(ItemRole.Diagnostic) }));
            rows.Jobs.Add(ReviewRows.Job("job-5", "trigger-x", null, ReviewRows.Item("item-5")));
            rows.Jobs.Add(ReviewRows.Job("job-9", "trigger-y", null, ReviewRows.Item("item-9")));
            rows.Triggers.Add(ReviewRows.Trigger("trigger-9", 9));
            rows.Triggers.Add(ReviewRows.Trigger("trigger-none", null));
            rows.Gaps.Add(ReviewRows.Gap("gap-1"));

            ReviewSlice slice = rows.Slice(ReviewRows.Filter(5, 5));

            Assert.Equal(new[] { "adm-5", "life-5" }, CommandIds(slice));
            Assert.Equal(new[] { "item-5" }, ItemIds(slice));
            Assert.Equal(new[] { "job-5" }, JobIds(slice));
            Assert.Empty(slice.Triggers);
            Assert.Empty(slice.Gaps);
            Assert.Equal(4, slice.UnknownExcluded);
            Assert.Null(slice.Continuation);
        }

        // [Constraint] exactly permitted: 0 to long.MaxValue and empty lists constrain nothing, so every row is
        //   returned and nothing is counted; a known non-match is never counted.
        [Fact]
        public void Slice_ReturnsEveryRowCountingNothing_WhenTheFilterConstrainsNothing()
        {
            var rows = new Rows();
            rows.Timeline.Add(ReviewRows.Lifecycle("life-none", 12, null, null, null));
            rows.Index.Add(ReviewRows.Entry("item-none", new[] { ReviewRows.Use(ItemRole.Diagnostic) }, null, null, null));
            rows.Triggers.Add(ReviewRows.Trigger("trigger-none", null, null));
            rows.Gaps.Add(ReviewRows.Gap("gap-1", null, null));

            ReviewSlice slice = rows.Slice(ReviewRows.Filter());

            Assert.Single(slice.Timeline);
            Assert.Single(slice.Index);
            Assert.Single(slice.Triggers);
            Assert.Single(slice.Gaps);
            Assert.Equal(0, slice.UnknownExcluded);
        }

        // [Constraint] P1 session: command by its result's session, lifecycle and entry by theirs; no known session,
        //   and every trigger and gap, is excluded and counted; another session is a silent non-match.
        [Fact]
        public void Slice_SelectsRowsOfTheSession_AndCountsRowsWithNoKnownSession()
        {
            var rows = new Rows();
            rows.Timeline.Add(ReviewRows.Command(1, 1, "session-1"));
            rows.Timeline.Add(ReviewRows.Command(2, 2, "session-2"));
            rows.Timeline.Add(ReviewRows.Command(3, 3));
            rows.Timeline.Add(ReviewRows.Lifecycle("life-s1", 4, null, "session-1"));
            rows.Timeline.Add(ReviewRows.Lifecycle("life-none", 5));
            rows.Index.Add(ReviewRows.Entry("item-s1", new[] { ReviewRows.Use(ItemRole.AdmittedStill) }, "producer-frames", "session-1"));
            rows.Index.Add(ReviewRows.Entry("item-s2", new[] { ReviewRows.Use(ItemRole.AdmittedStill) }, "producer-frames", "session-2"));
            rows.Index.Add(ReviewRows.Entry("item-none", new[] { ReviewRows.Use(ItemRole.AdmittedStill) }));
            rows.Triggers.Add(ReviewRows.Trigger("trigger-2", 2));
            rows.Gaps.Add(ReviewRows.Gap("gap-1"));

            ReviewSlice slice = rows.Slice(ReviewRows.Filter(sessions: new[] { "session-1" }));

            Assert.Equal(new[] { "adm-1", "life-s1" }, CommandIds(slice));
            Assert.Equal(new[] { "item-s1" }, ItemIds(slice));
            Assert.Empty(slice.Triggers);
            Assert.Empty(slice.Gaps);
            Assert.Equal(5, slice.UnknownExcluded);
        }

        // [Constraint] P1/P2 represented time: rows compare on ReceiptTick within the bound's own clock domain; another
        //   domain or no time is excluded and counted; a gap matches when its interval overlaps the bounds.
        [Fact]
        public void Slice_SelectsRowsWithinTheBoundsOfTheSameClockDomain_AndCountsOtherDomainsAndMissingTimes()
        {
            var rows = new Rows();
            rows.Timeline.Add(ReviewRows.Command(1, 1, null, 210));
            rows.Timeline.Add(ReviewRows.Command(2, 2, null, 410));
            rows.Timeline.Add(ReviewRows.Command(3, 3, null, 250, "clock-other"));
            rows.Index.Add(ReviewRows.Entry("item-150", new[] { ReviewRows.Use(ItemRole.AdmittedStill) }, "producer-frames", null, 150));
            rows.Index.Add(ReviewRows.Entry("item-250", new[] { ReviewRows.Use(ItemRole.AdmittedStill) }, "producer-frames", null, 250));
            rows.Index.Add(ReviewRows.Entry("item-other", new[] { ReviewRows.Use(ItemRole.AdmittedStill) }, "producer-frames", null, 250, "clock-other"));
            rows.Index.Add(ReviewRows.Entry("item-none", new[] { ReviewRows.Use(ItemRole.AdmittedStill) }, "producer-frames", null, null));
            rows.Triggers.Add(ReviewRows.Trigger("trigger-in", null, 290));
            rows.Gaps.Add(ReviewRows.Gap("gap-overlapping", 150, 220));
            rows.Gaps.Add(ReviewRows.Gap("gap-before", 100, 150));

            ReviewSlice slice = rows.Slice(ReviewRows.Filter(capturedFrom: ReviewRows.At(200), capturedTo: ReviewRows.At(300)));

            Assert.Equal(new[] { "adm-1" }, CommandIds(slice));
            Assert.Equal(new[] { "item-250" }, ItemIds(slice));
            Assert.Equal(new[] { "trigger-in" }, TriggerIds(slice));
            Assert.Equal(new[] { "gap-overlapping" }, GapIds(slice));
            Assert.Equal(3, slice.UnknownExcluded);
        }

        [Fact]
        public void Slice_CountsEveryTimedRowAsUnknown_UnderABoundOfUnestablishedDomain()
        {
            var rows = new Rows();
            rows.Timeline.Add(ReviewRows.Command(1, 1, null, 210));
            rows.Index.Add(ReviewRows.Entry("item-250", new[] { ReviewRows.Use(ItemRole.AdmittedStill) }, "producer-frames", null, 250));

            ReviewSlice slice = rows.Slice(ReviewRows.Filter(capturedFrom: ReviewRows.At(200, "")));

            Assert.Empty(slice.Timeline);
            Assert.Empty(slice.Index);
            Assert.Equal(2, slice.UnknownExcluded);
        }

        // [Constraint] P1 index-only constraints: the timeline and gaps are known non-matches (empty, not counted);
        //   jobs come by pinning a returned entry and triggers by their relation to a returned job.
        [Fact]
        public void Slice_ReturnsEntriesOfTheRole_WithTheirJobsAndTriggers_AndNoTimelineOrGaps()
        {
            var rows = new Rows();
            rows.Timeline.Add(ReviewRows.Command(1, 1));
            rows.Index.Add(ReviewRows.Entry("still-1", new[] { ReviewRows.Use(ItemRole.AdmittedStill) }));
            rows.Index.Add(ReviewRows.Entry("frame-1", new[] { ReviewRows.Use(ItemRole.VideoInput) }));
            rows.Index.Add(ReviewRows.Entry("no-uses", new ItemUse[0]));
            rows.Jobs.Add(ReviewRows.Job("job-still", "trigger-still", null, ReviewRows.Item("still-1")));
            rows.Jobs.Add(ReviewRows.Job("job-frame", "trigger-frame", null, ReviewRows.Item("frame-1")));
            rows.Triggers.Add(ReviewRows.Trigger("trigger-still", 1, 400, null, "job-still"));
            rows.Triggers.Add(ReviewRows.Trigger("trigger-frame", 1, 400, null, "job-frame"));
            rows.Gaps.Add(ReviewRows.Gap("gap-1"));

            ReviewSlice slice = rows.Slice(ReviewRows.Filter(roles: new[] { ItemRole.AdmittedStill }));

            Assert.Empty(slice.Timeline);
            Assert.Equal(new[] { "still-1" }, ItemIds(slice));
            Assert.Equal(new[] { "job-still" }, JobIds(slice));
            Assert.Equal(new[] { "trigger-still" }, TriggerIds(slice));
            Assert.Empty(slice.Gaps);
            Assert.Equal(1, slice.UnknownExcluded);
        }

        [Fact]
        public void Slice_SelectsEntriesByProducerWindowAndSealedAvailability_AndCountsLiveAvailabilityAsUnknown()
        {
            var rows = new Rows();
            rows.Index.Add(ReviewRows.Entry("present-a", new[] { ReviewRows.Use(ItemRole.VideoInput, null, "window-1") }, "producer-a"));
            rows.Index.Add(ReviewRows.Entry("retired-b", new[] { ReviewRows.Use(ItemRole.VideoInput, null, "window-2") }, "producer-b", null, 200, ReviewRows.Domain, SealedPayload.Retired));

            Assert.Equal(new[] { "present-a" }, ItemIds(rows.Slice(ReviewRows.Filter(producers: new[] { "producer-a" }))));
            Assert.Equal(new[] { "retired-b" }, ItemIds(rows.Slice(ReviewRows.Filter(windows: new[] { "window-2" }))));
            Assert.Equal(new[] { "retired-b" }, ItemIds(rows.Slice(ReviewRows.Filter(availability: new[] { SealedPayload.Retired }))));
            ReviewSlice live = rows.Slice(ReviewRows.Filter(availability: new[] { SealedPayload.Retired }), 1000, 0, 0, false);
            Assert.Empty(live.Index);
            Assert.Equal(2, live.UnknownExcluded);
        }

        // [Constraint] P1 trigger ids: that trigger, the entries its jobs pin (frames and verified output), its jobs,
        //   the timeline command it names and the gap its FootageGapId names; nothing of the other trigger.
        [Fact]
        public void Slice_ReturnsTheTriggersCommandEntriesJobsAndFootageGap_WhenTriggerIdsAreSet()
        {
            var rows = new Rows();
            rows.Timeline.Add(ReviewRows.Command(3, 3));
            rows.Timeline.Add(ReviewRows.Command(4, 4));
            rows.Index.Add(ReviewRows.Entry("frame-1", new[] { ReviewRows.Use(ItemRole.VideoInput) }));
            rows.Index.Add(ReviewRows.Entry("video-1", new[] { ReviewRows.Use(ItemRole.VideoOutput) }));
            rows.Index.Add(ReviewRows.Entry("frame-2", new[] { ReviewRows.Use(ItemRole.VideoInput) }));
            rows.Jobs.Add(ReviewRows.Job("job-1", "trigger-1", ReviewRows.Item("video-1"), ReviewRows.Item("frame-1")));
            rows.Jobs.Add(ReviewRows.Job("job-2", "trigger-2", null, ReviewRows.Item("frame-2")));
            rows.Triggers.Add(ReviewRows.Trigger("trigger-1", 3, 400, "gap-footage-1", "job-1"));
            rows.Triggers.Add(ReviewRows.Trigger("trigger-2", 4, 400, "gap-footage-2", "job-2"));
            rows.Gaps.Add(ReviewRows.Gap("gap-footage-1"));
            rows.Gaps.Add(ReviewRows.Gap("gap-footage-2"));

            ReviewSlice slice = rows.Slice(ReviewRows.Filter(triggers: new[] { "trigger-1" }));

            Assert.Equal(new[] { "adm-3" }, CommandIds(slice));
            Assert.Equal(new[] { "frame-1", "video-1" }, ItemIds(slice));
            Assert.Equal(new[] { "job-1" }, JobIds(slice));
            Assert.Equal(new[] { "trigger-1" }, TriggerIds(slice));
            Assert.Equal(new[] { "gap-footage-1" }, GapIds(slice));
        }

        // [Constraint] the triggers list adds a trigger that relates to a returned command, though its own context
        //   does not match the range.
        [Fact]
        public void Slice_AddsATriggerRelatingToAReturnedCommand()
        {
            var rows = new Rows();
            rows.Timeline.Add(ReviewRows.Command(5, 5, "session-1"));
            rows.Triggers.Add(ReviewRows.Trigger("trigger-5", 5));

            ReviewSlice slice = rows.Slice(ReviewRows.Filter(sessions: new[] { "session-1" }));

            Assert.Equal(new[] { "trigger-5" }, TriggerIds(slice));
            Assert.Equal(0, slice.UnknownExcluded);
        }

        // [Constraint] P3: gaps only returns the matching gaps only; its other constraints still apply to the gaps.
        [Fact]
        public void Slice_ReturnsOnlyTheMatchingGaps_WhenGapsOnly()
        {
            var rows = new Rows();
            rows.Timeline.Add(ReviewRows.Command(1, 1));
            rows.Index.Add(ReviewRows.Entry("item-1", new[] { ReviewRows.Use(ItemRole.AdmittedStill) }));
            rows.Jobs.Add(ReviewRows.Job("job-1", "trigger-1", null, ReviewRows.Item("item-1")));
            rows.Triggers.Add(ReviewRows.Trigger("trigger-1", 1));
            rows.Gaps.Add(ReviewRows.Gap("gap-early", 100, 150));
            rows.Gaps.Add(ReviewRows.Gap("gap-late", 300, 350));

            ReviewSlice all = rows.Slice(ReviewRows.Filter(gapsOnly: true));
            ReviewSlice late = rows.Slice(ReviewRows.Filter(gapsOnly: true, capturedFrom: ReviewRows.At(200)));

            Assert.Empty(all.Timeline);
            Assert.Empty(all.Index);
            Assert.Empty(all.Jobs);
            Assert.Empty(all.Triggers);
            Assert.Equal(new[] { "gap-early", "gap-late" }, GapIds(all));
            Assert.Equal(new[] { "gap-late" }, GapIds(late));
            Assert.Equal(0, all.UnknownExcluded);
        }


        // [Constraint] P4: one MaxItems bound across the lists in the order Timeline, Index, Triggers, Jobs, Gaps;
        //   pages reach every matching row exactly once, the last page has no continuation, and the pages'
        //   UnknownExcluded sum to the whole slice's.
        [Fact]
        public void Slice_PagesEveryMatchingRowOnceInListOrder_AndCountsUnknownsAcrossPagesOnce()
        {
            var rows = new Rows();
            rows.Timeline.Add(ReviewRows.Command(1, 1));
            rows.Timeline.Add(ReviewRows.Lifecycle("life-none", 2));
            rows.Timeline.Add(ReviewRows.Command(2, 3));
            rows.Index.Add(ReviewRows.Entry("item-1", new[] { ReviewRows.Use(ItemRole.AdmittedStill, 1) }));
            rows.Index.Add(ReviewRows.Entry("item-none", new[] { ReviewRows.Use(ItemRole.AdmittedStill) }));
            rows.Triggers.Add(ReviewRows.Trigger("trigger-2", 2));
            rows.Jobs.Add(ReviewRows.Job("job-1", "trigger-x", null, ReviewRows.Item("item-1")));
            rows.Gaps.Add(ReviewRows.Gap("gap-1"));
            ReviewFilter filter = ReviewRows.Filter(1, 2);
            ReviewSlice whole = rows.Slice(filter);

            var seen = new List<string>();
            int unknown = 0;
            int pages = 0;
            string continuation = null;
            do
            {
                int list = SliceRules.ResumeList(continuation);
                int row = SliceRules.ResumeRow(continuation);
                ReviewSlice page = rows.Slice(filter, 2, list, row);
                Assert.True(page.Timeline.Length + page.Index.Length + page.Triggers.Length + page.Jobs.Length + page.Gaps.Length <= 2);
                seen.AddRange(CommandIds(page));
                seen.AddRange(ItemIds(page));
                seen.AddRange(TriggerIds(page));
                seen.AddRange(JobIds(page));
                seen.AddRange(GapIds(page));
                unknown += page.UnknownExcluded;
                continuation = page.Continuation;
                if (continuation != null) Assert.Equal(SliceRules.ContinuationCheck.Resume, SliceRules.Check(continuation, Source, SliceRules.FilterDigest(filter)));
                pages++;
            } while (continuation != null && pages < 10);

            Assert.Equal(new[] { "adm-1", "adm-2", "item-1", "trigger-2", "job-1" }, seen.ToArray());
            Assert.Equal(3, pages);
            Assert.Equal(whole.UnknownExcluded, unknown);
            Assert.Equal(3, unknown);
        }

        // [Constraint] P4: the continuation names an unfiltered row position, so rows appended to the current or a
        //   later list after a page was served are still reached, and no row is served twice. A row appended to an
        //   earlier list than the continuation's is not revisited by that traversal.
        [Fact]
        public void Slice_ResumesAtTheSameRow_AfterLiveListsAppend()
        {
            var rows = new Rows();
            rows.Index.Add(ReviewRows.Entry("item-1", new[] { ReviewRows.Use(ItemRole.AdmittedStill) }));
            rows.Index.Add(ReviewRows.Entry("item-2", new[] { ReviewRows.Use(ItemRole.AdmittedStill) }));
            ReviewFilter filter = ReviewRows.Filter();
            ReviewSlice first = rows.Slice(filter, 1, 0, 0, false);
            rows.Index.Add(ReviewRows.Entry("item-3", new[] { ReviewRows.Use(ItemRole.AdmittedStill) }));
            rows.Gaps.Add(ReviewRows.Gap("gap-new"));

            ReviewSlice second = rows.Slice(filter, 10, SliceRules.ResumeList(first.Continuation), SliceRules.ResumeRow(first.Continuation), false);

            Assert.Equal(new[] { "item-1" }, ItemIds(first));
            Assert.Equal(new[] { "item-2", "item-3" }, ItemIds(second));
            Assert.Equal(new[] { "gap-new" }, GapIds(second));
        }

        // [Constraint] P4: a continuation is bound to its filter's digest and its source; anything else is not resumed.
        [Fact]
        public void Check_ResumesOnlyItsOwnSourceAndFilter_AndRejectsMalformedTokens()
        {
            string digest = SliceRules.FilterDigest(ReviewRows.Filter(1, 9));
            string other = SliceRules.FilterDigest(ReviewRows.Filter(1, 8));
            string token = "rr1|" + Source + "|" + digest + "|1|7";

            Assert.Equal(SliceRules.ContinuationCheck.Fresh, SliceRules.Check(null, Source, digest));
            Assert.Equal(SliceRules.ContinuationCheck.Resume, SliceRules.Check(token, Source, digest));
            Assert.Equal(1, SliceRules.ResumeList(token));
            Assert.Equal(7, SliceRules.ResumeRow(token));
            Assert.Equal(SliceRules.ContinuationCheck.ForeignFilter, SliceRules.Check(token, Source, other));
            Assert.Equal(SliceRules.ContinuationCheck.ForeignSource, SliceRules.Check(token, SliceRules.LiveSource(new ExecutionBinding(new StorageRoot("root-s"), "exec-s", "act-s")), digest));
            string[] malformed = { "rr2|" + Source + "|" + digest + "|1|7", "rr1|" + Source + "|" + digest + "|1", "rr1|" + Source + "|" + digest + "|x|7", "rr1|" + Source + "|" + digest + "|5|0", "rr1|" + Source + "|" + digest + "|1|-2", "garbage" };
            foreach (string bad in malformed)
                Assert.True(SliceRules.ContinuationCheck.Malformed == SliceRules.Check(bad, Source, digest), bad);
        }

        // [Constraint] a live continuation names its execution: the same execution and activation always give the same
        //   source, another execution or another activation gives another, none equals a published source, and the
        //   source never holds the token separator.
        [Fact]
        public void LiveSource_NamesItsExecutionAndActivation_AndNeverTheSeparator()
        {
            var root = new StorageRoot("root-s");
            string a = SliceRules.LiveSource(new ExecutionBinding(root, "exec-a", "act-1"));

            Assert.Equal(a, SliceRules.LiveSource(new ExecutionBinding(root, "exec-a", "act-1")));
            Assert.NotEqual(a, SliceRules.LiveSource(new ExecutionBinding(root, "exec-b", "act-1")));
            Assert.NotEqual(a, SliceRules.LiveSource(new ExecutionBinding(root, "exec-a", "act-2")));
            Assert.NotEqual(SliceRules.LiveSource(new ExecutionBinding(root, "exec-a|x", "act-1")), SliceRules.LiveSource(new ExecutionBinding(root, "exec-a", "x|act-1")));
            Assert.DoesNotContain("|", SliceRules.LiveSource(new ExecutionBinding(root, "exec-a|x", "act|1")));
            Assert.NotEqual(SliceRules.PublishedSource("manifest-1"), a);
        }

        // [Constraint] the canonical filter digest: list order and a null versus empty list do not change it; any
        //   selection change does.
        [Fact]
        public void FilterDigest_IsTheSameForTheSameSelection_AndDiffersForAnotherSelection()
        {
            string ordered = SliceRules.FilterDigest(ReviewRows.Filter(sessions: new[] { "s-a", "s-b" }, roles: new[] { ItemRole.AdmittedStill, ItemRole.Diagnostic }));
            string reordered = SliceRules.FilterDigest(ReviewRows.Filter(sessions: new[] { "s-b", "s-a" }, roles: new[] { ItemRole.Diagnostic, ItemRole.AdmittedStill }));
            string none = SliceRules.FilterDigest(ReviewRows.Filter());
            string empty = SliceRules.FilterDigest(ReviewRows.Filter(sessions: new string[0], triggers: new string[0]));

            Assert.Equal(ordered, reordered);
            Assert.Equal(none, empty);
            Assert.NotEqual(none, SliceRules.FilterDigest(ReviewRows.Filter(gapsOnly: true)));
            Assert.NotEqual(none, SliceRules.FilterDigest(ReviewRows.Filter(capturedTo: ReviewRows.At(5))));
            Assert.NotEqual(SliceRules.FilterDigest(ReviewRows.Filter(windows: new[] { "ab" })), SliceRules.FilterDigest(ReviewRows.Filter(windows: new[] { "a", "b" })));
        }


        // [Constraint] the live timeline merges commands at Admission.Revision and lifecycle facts at their Revision,
        //   commands first on equal keys, record order on equal keys of one kind.
        [Fact]
        public void LiveTimeline_MergesCommandsAndFactsByRevision_CommandsFirstOnEqualKeys()
        {
            var commands = ImmutableArray.Create(ReviewRows.Command(2, 30).Command, ReviewRows.Command(1, 10).Command, ReviewRows.Command(3, 20).Command);
            var events = ImmutableArray.Create(ReviewRows.Fact("life-20", 20), ReviewRows.Fact("life-5", 5), ReviewRows.Fact("life-20b", 20));

            ImmutableArray<TimelineEntry> timeline = SliceRules.LiveTimeline(commands, events);

            var order = new List<string>();
            foreach (TimelineEntry entry in timeline) order.Add(entry.Kind == TimelineEntryKind.Command ? entry.Command.Admission.Reference.AdmissionId : entry.Lifecycle.Identity);
            Assert.Equal(new[] { "life-5", "adm-1", "adm-3", "life-20", "life-20b", "adm-2" }, order.ToArray());
        }

        [Fact]
        public void LiveIndexAndJobs_KeepTheSnapshotsFacts_AndClaimNoSealedVerification()
        {
            EvidenceReference kept = ReviewRows.Item("kept");
            EvidenceReference gone = ReviewRows.Item("gone");
            var occurrence = new SourceOccurrence("occ", null, ReviewRows.At(5), false, new ContentBinding(kept.Length, kept.Sha256));
            var uses = ImmutableArray.Create(ReviewRows.Use(ItemRole.VideoInput, 2, "window-1"));
            var items = ImmutableArray.Create(new ItemSummary(kept, ReviewRows.Producer("p"), occurrence, uses, false, false), new ItemSummary(gone, ReviewRows.Producer("p"), occurrence, uses, true, true));
            SealedJob sealedShape = ReviewRows.Job("job-1", "trigger-1", kept, gone);
            var summary = new JobSummary(sealedShape.Job, sealedShape.Producer, sealedShape.TriggerClass, JobDisposition.Completed, PendingReason.None, kept, null, sealedShape.Windows, null, new AttemptSummary(1, 0, 0, null, null));

            ImmutableArray<IndexEntry> index = SliceRules.LiveIndex(items);
            ImmutableArray<SealedJob> jobs = SliceRules.LiveJobs(ImmutableArray.Create(summary));

            Assert.Same(kept, index[0].Item);
            Assert.Equal(SealedPayload.Present, index[0].Payload);
            Assert.Equal(SealedPayload.Retired, index[1].Payload);
            Assert.False(index[0].ReviewCopy);
            Assert.Equal(uses, index[0].Uses);
            Assert.Same(summary.Job, jobs[0].Job);
            Assert.Same(kept, jobs[0].VerifiedOutput);
            Assert.Equal(JobDisposition.Completed, jobs[0].Disposition);
            Assert.Equal(summary.Windows, jobs[0].Windows);
            Assert.Same(summary.Attempts, jobs[0].Attempts);
        }

        // [Constraint] the live view hands each snapshot's own bounded attempt summary through unchanged, a nontrivial
        //   one by reference with every field intact, and a summary the snapshot did not have as null: never a zero
        //   summary standing for "no attempt opened", and never read from anywhere but that snapshot.
        [Fact]
        public void LiveJobs_CarryEachSnapshotsOwnAttemptSummary_AndKeepAMissingOneUnavailable()
        {
            EvidenceReference output = ReviewRows.Item("out");
            SealedJob shape = ReviewRows.Job("job-9", "trigger-9", output, output);
            var found = new AttemptFact(2, "attempt-2", 1717, new DateTimeOffset(2026, 10, 27, 21, 1, 2, 3, TimeSpan.FromHours(2)), ReviewRows.At(7), AttemptState.FoundUnclosed, ReviewRows.At(8));
            var attempts = new AttemptSummary(3, 2, 1, new AttemptFact(3, "attempt-3", 4242, new DateTimeOffset(2026, 10, 27, 22, 12, 35, 396, TimeSpan.Zero), ReviewRows.At(6), AttemptState.Open, null), found);
            JobSummary carried = Summary(shape, output, attempts), bare = Summary(shape, output, null);

            ImmutableArray<SealedJob> jobs = SliceRules.LiveJobs(ImmutableArray.Create(carried, bare));

            Assert.Same(attempts, jobs[0].Attempts);
            Assert.Equal(3, jobs[0].Attempts.AttemptsOpened);
            Assert.Equal(2, jobs[0].Attempts.FoundUnclosedCount);
            Assert.Equal(1, jobs[0].Attempts.DeferralsBeforeFirstAttempt);
            Assert.Equal(AttemptState.Open, jobs[0].Attempts.Latest.State);
            Assert.Null(jobs[0].Attempts.Latest.FoundAt);
            Assert.Same(found, jobs[0].Attempts.LastFoundUnclosed);
            Assert.Equal(1717, jobs[0].Attempts.LastFoundUnclosed.ProcessId);
            Assert.Null(jobs[1].Attempts);
        }

        private static JobSummary Summary(SealedJob shape, EvidenceReference output, AttemptSummary attempts)
        {
            return new JobSummary(shape.Job, shape.Producer, shape.TriggerClass, JobDisposition.Completed, PendingReason.None, output, null, shape.Windows, null, attempts);
        }
    }
}
