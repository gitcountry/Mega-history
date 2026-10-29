// ◆ Unit cases for SliceRules: the ReviewFilter per-list table, represented time by clock domain, gaps only, the
//   derived jobs and triggers, paging with the filter-bound continuation, and the live list shapes.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.Tests.TestFacilities.Controls_TestTime;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;
using Mega.TestExecutionReview.Serves_ReviewReads;
using Mega.TestExecutionReview.Serves_ReviewReads.Reads_ReviewSlices;
using Xunit;

namespace Mega.Tests.TestExecutionReview.Serves_ReviewReads.Reads_ReviewSlices
{
    public sealed class SliceRulesUnitTest
    {
        private readonly ReviewItemRows _items = new ReviewItemRows();

        // [Constraint] pure boundary vectors, not admission of durable non-ASCII identities or malformed source.
        [Fact]
        public void ExactReferences_KeepEveryQualifiedField_AndOnlyExecutionIdsFoldAsciiCase()
        {
            var item = new EvidenceReference("exec-k", "item", 7, "generation", 100, ReviewRows.Hex('a'));
            Assert.True(ReviewBindings.Item(item, new EvidenceReference("EXEC-K", "item", 7, "generation", 100, ReviewRows.Hex('a'))));
            Assert.False(ReviewBindings.Item(item, new EvidenceReference("exec-\u212A", "item", 7, "generation", 100, ReviewRows.Hex('a'))));
            Assert.False(ReviewBindings.Item(item, new EvidenceReference("exec-k", "item", 7, "other", 100, ReviewRows.Hex('a'))));
            Assert.False(ReviewBindings.Item(item, new EvidenceReference("exec-k", "item", 7, "generation", 101, ReviewRows.Hex('a'))));
            Assert.False(ReviewBindings.Item(item, new EvidenceReference("exec-k", "item", 8, "generation", 100, ReviewRows.Hex('a'))));
            Assert.False(ReviewBindings.Item(item, new EvidenceReference("exec-k", "item", 7, "generation", 100, ReviewRows.Hex('b'))));
            Assert.False(ReviewBindings.Command(new CommandReference("exec-k", "admission", 3), new CommandReference("exec-k", "admission", 4)));
            Assert.False(ReviewBindings.Job(new JobRef("exec-k", "job", "trigger", 7), new JobRef("exec-k", "job", "other-trigger", 7)));
            var binding = new ExecutionBinding(new StorageRoot("root"), "exec-k", "activation");
            Assert.True(ReviewBindings.Binding(binding, new ExecutionBinding(new StorageRoot("root"), "EXEC-K", "activation")));
            Assert.False(ReviewBindings.Binding(binding, new ExecutionBinding(new StorageRoot("ROOT"), "exec-k", "activation")));
            Assert.False(ReviewBindings.Binding(binding, new ExecutionBinding(new StorageRoot("root"), "exec-k", "ACTIVATION")));
        }

        [Fact]
        public void Slice_MissingEmptyAndMalformedUsesStayDistinct_WhileCompleteUnknownHeaderPagesEstablishIndependentMatches()
        {
            var rows = new Rows(_items);
            rows.Index.Add(_items.Entry("missing", null));
            rows.Index.Add(_items.Entry("empty", new ItemUse[0]));
            rows.Index.Add(_items.Entry("malformed", new ItemUse[] { null }));
            IndexEntry actual = _items.Entry("actual", new[] { ReviewRows.Use(ItemRole.AdmittedStill),
                ReviewRows.Use(ItemRole.VideoInput, 8, "window-hit") });
            var unknown = new ItemUseSummary(actual.Item, ItemUseSetStanding.Unknown, null, null, null);
            rows.Index.Add(new IndexEntry(actual.Item, actual.Producer, actual.Occurrence, unknown, actual.Payload, actual.ReviewCopy));
            ReviewSlice slice = rows.Slice(ReviewRows.Filter(8, 8, roles: new[] { ItemRole.AdmittedStill }, windows: new[] { "window-hit" }));
            Assert.Equal(ReviewStatus.Found, slice.Status);
            Assert.Same(actual.Item, Assert.Single(slice.Index).Item);
            Assert.Same(unknown, slice.Index[0].UseSummary); Assert.Null(unknown.Count);
            Assert.Equal(2, slice.UnknownExcluded);
        }

        private sealed class Rows
        {
            internal readonly List<TimelineEntry> Timeline = new List<TimelineEntry>();
            internal readonly List<IndexEntry> Index = new List<IndexEntry>();
            internal readonly List<SealedJob> Jobs = new List<SealedJob>();
            internal readonly List<TriggerFact> Triggers = new List<TriggerFact>();
            internal readonly List<EvidenceGap> Gaps = new List<EvidenceGap>();
            internal ImmutableArray<ItemSummary> LiveItems;
            internal ImmutableArray<JobSummary> LiveJobs;
            internal readonly ExecutionBinding Binding = new ExecutionBinding(new StorageRoot("root-rules"), ReviewRows.ExecutionId, "act-rules");
            private readonly ScriptedReviewOwners _owners;
            private readonly UndeliveredTimerClock _clock = new UndeliveredTimerClock();
            private int _version = 200;
            private static readonly ReviewReadLimits Limits = new ReviewReadLimits(2, 32000000, 1000, 4000000,
                8000000, 7, 65536, 65536, 65536, 65536, 65536);
            internal Rows(ReviewItemRows items) { _owners = new ScriptedReviewOwners(items); }
            internal ReviewItemUsesPage Uses(ReviewSlice slice, EvidenceReference item)
            {
                return UnitFactory.Create(_owners, _owners, _owners, _owners, _clock, Limits).ReadItemUses(
                    new ReadReviewItemUsesRequest(Binding, slice.ItemSource, item, 0, 1000, 4000000,
                        new MonotonicCut(_clock.GetTimestamp(), TimeSpan.FromSeconds(30))), CancellationToken.None);
            }            internal ReviewSlice Slice(ReviewFilter filter, int maxItems = 1000, string continuation = null, bool final = true)
            {
                long version = ++_version;
                _owners.Timeline = Timeline.ToImmutableArray(); _owners.Index = Index.ToImmutableArray();
                _owners.PublishedJobs = Jobs.ToImmutableArray(); _owners.Triggers = Triggers.ToImmutableArray(); _owners.PublishedGaps = Gaps.ToImmutableArray();
                var commands = new List<CommandFact>(); var events = new List<LifecycleFact>();
                foreach (TimelineEntry row in Timeline) if (row.Kind == TimelineEntryKind.Command) commands.Add(row.Command); else events.Add(row.Lifecycle);
                _owners.Commands = commands.ToImmutableArray(); _owners.Events = events.ToImmutableArray();
                var items = new List<ItemSummary>();
                foreach (IndexEntry row in Index) items.Add(new ItemSummary(row.Item, row.Producer, row.Occurrence, row.UseSummary,
                    row.Payload == SealedPayload.Retired, row.Payload == SealedPayload.Retired));
                _owners.Items = LiveItems.IsDefault ? items.ToImmutableArray() : LiveItems;
                var jobs = new List<JobSummary>();
                foreach (SealedJob row in Jobs) jobs.Add(new JobSummary(row.Job, row.Producer, row.TriggerClass, row.Disposition,
                    PendingReason.None, row.VerifiedOutput, row.Failure, row.Windows, null, row.Attempts));
                _owners.Jobs = LiveJobs.IsDefault ? jobs.ToImmutableArray() : LiveJobs;
                _owners.Gaps = Gaps.ToImmutableArray();
                var historyPin = new ExecutionHistoryPin(Binding, version, 1000 + version,
                    version.ToString("x64", System.Globalization.CultureInfo.InvariantCulture));
                _owners.History = new ReadExecutionResult(new ExecutionReadPage(historyPin, ExecutionReadSelection.ForSummary(),
                    new ExecutionSummary(null, null, null, commands.Count, commands.Count, events.Count, null, false)));
                var inventoryPin = new InventoryReadPin(Binding, version, 2000 + version,
                    (1000 + version).ToString("x64", System.Globalization.CultureInfo.InvariantCulture));
                _owners.Evidence = new EvidenceAnswer(EvidenceReadStatus.Ready, new EvidenceReadPage(inventoryPin, EvidenceReadSelection.ForSummary(),
                    new EvidenceSummary(EvidenceStage.Open, null, null, null, Completeness.Unknown,
                        new EvidenceReadCounts(0, _owners.Items.Length, Gaps.Count, _owners.Jobs.Length, null, 0))), null, null, SourceReadIssue.None);
                var publication = new PublicationRef(ReviewRows.ExecutionId, "rules", "manifest-1", new PublishedFile("foundation", 900, ReviewRows.Hex('a')), 1, 4);
                _owners.Publication = new PublicationAnswer(final ? PublicationReadStatus.Found : PublicationReadStatus.Absent,
                    final ? publication : null, null, null, PublicationReadIssue.None);
                _owners.Foundation = new FoundationAnswer(PublicationReadStatus.Found, new ReviewHeader(publication, ContentKind.Success,
                    new ExecutionSpine(ReviewRows.ExecutionId, null, null, null, null, Completeness.Complete),
                    new PublishedReviewCounts(Timeline.Count, Index.Count, Jobs.Count, Triggers.Count, Gaps.Count, 0), null, null), null, PublicationReadIssue.None);
                _owners.Capture();
                IReviewRead subject = UnitFactory.Create(_owners, _owners, _owners, _owners, _clock, Limits);
                return subject.ReadReview(new ReadReviewRequest(Binding, filter, maxItems, continuation,
                    new MonotonicCut(_clock.GetTimestamp(), TimeSpan.FromSeconds(30))), CancellationToken.None);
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
            var rows = new Rows(_items);
            rows.Timeline.Add(ReviewRows.Command(5, 10));
            rows.Timeline.Add(ReviewRows.Command(9, 20));
            rows.Timeline.Add(ReviewRows.Lifecycle("life-5", 11, 5));
            rows.Timeline.Add(ReviewRows.Lifecycle("life-none", 12));
            rows.Index.Add(_items.Entry("item-5", new[] { ReviewRows.Use(ItemRole.AdmittedStill, 5) }));
            rows.Index.Add(_items.Entry("item-9", new[] { ReviewRows.Use(ItemRole.AdmittedStill, 9) }));
            rows.Index.Add(_items.Entry("item-none", new[] { ReviewRows.Use(ItemRole.Diagnostic) }));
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
            var rows = new Rows(_items);
            rows.Timeline.Add(ReviewRows.Lifecycle("life-none", 12, null, null, null));
            rows.Index.Add(_items.Entry("item-none", new[] { ReviewRows.Use(ItemRole.Diagnostic) }, null, null, null));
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
            var rows = new Rows(_items);
            rows.Timeline.Add(ReviewRows.Command(1, 1, "session-1"));
            rows.Timeline.Add(ReviewRows.Command(2, 2, "session-2"));
            rows.Timeline.Add(ReviewRows.Command(3, 3));
            rows.Timeline.Add(ReviewRows.Lifecycle("life-s1", 4, null, "session-1"));
            rows.Timeline.Add(ReviewRows.Lifecycle("life-none", 5));
            rows.Index.Add(_items.Entry("item-s1", new[] { ReviewRows.Use(ItemRole.AdmittedStill) }, "producer-frames", "session-1"));
            rows.Index.Add(_items.Entry("item-s2", new[] { ReviewRows.Use(ItemRole.AdmittedStill) }, "producer-frames", "session-2"));
            rows.Index.Add(_items.Entry("item-none", new[] { ReviewRows.Use(ItemRole.AdmittedStill) }));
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
            var rows = new Rows(_items);
            rows.Timeline.Add(ReviewRows.Command(1, 1, null, 210));
            rows.Timeline.Add(ReviewRows.Command(2, 2, null, 410));
            rows.Timeline.Add(ReviewRows.Command(3, 3, null, 250, "clock-other"));
            rows.Index.Add(_items.Entry("item-150", new[] { ReviewRows.Use(ItemRole.AdmittedStill) }, "producer-frames", null, 150));
            rows.Index.Add(_items.Entry("item-250", new[] { ReviewRows.Use(ItemRole.AdmittedStill) }, "producer-frames", null, 250));
            rows.Index.Add(_items.Entry("item-other", new[] { ReviewRows.Use(ItemRole.AdmittedStill) }, "producer-frames", null, 250, "clock-other"));
            rows.Index.Add(_items.Entry("item-none", new[] { ReviewRows.Use(ItemRole.AdmittedStill) }, "producer-frames", null, null));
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
        public void Slice_SelectsReceiptCoordinatesForDelayedPointsAndOverlappingGaps()
        {
            var rows = new Rows(_items);
            rows.Index.Add(_items.Entry("receipt-in", new[] { ReviewRows.Use(ItemRole.AdmittedStill) }, capturedTick: 100, receiptTick: 250));
            rows.Index.Add(_items.Entry("receipt-after", new[] { ReviewRows.Use(ItemRole.AdmittedStill) }, capturedTick: 250, receiptTick: 400));
            rows.Gaps.Add(new EvidenceGap("receipt-overlap", null, EvidenceRequirement.Required, GapKind.CaptureMissing, "stage",
                ReviewRows.At(100, receiptTick: 150), ReviewRows.At(180, receiptTick: 220), ""));
            rows.Gaps.Add(new EvidenceGap("source-overlap-only", null, EvidenceRequirement.Required, GapKind.CaptureMissing, "stage",
                ReviewRows.At(220, receiptTick: 400), ReviewRows.At(250, receiptTick: 450), ""));

            ReviewSlice slice = rows.Slice(ReviewRows.Filter(capturedFrom: ReviewRows.At(200), capturedTo: ReviewRows.At(300)));

            Assert.Equal(ReviewStatus.Found, slice.Status);
            Assert.Equal(new[] { "receipt-in" }, ItemIds(slice));
            Assert.Equal(new[] { "receipt-overlap" }, GapIds(slice));
            Assert.Equal(0, slice.UnknownExcluded);
            Assert.True(slice.Final); Assert.Null(slice.Continuation);
        }

        [Fact]
        public void Slice_CountsEveryTimedRowAsUnknown_UnderABoundOfUnestablishedDomain()
        {
            var rows = new Rows(_items);
            rows.Timeline.Add(ReviewRows.Command(1, 1, null, 210));
            rows.Index.Add(_items.Entry("item-250", new[] { ReviewRows.Use(ItemRole.AdmittedStill) }, "producer-frames", null, 250));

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
            var rows = new Rows(_items);
            rows.Timeline.Add(ReviewRows.Command(1, 1));
            rows.Index.Add(_items.Entry("still-1", new[] { ReviewRows.Use(ItemRole.AdmittedStill) }));
            rows.Index.Add(_items.Entry("frame-1", new[] { ReviewRows.Use(ItemRole.VideoInput) }));
            rows.Index.Add(_items.Entry("no-uses", new ItemUse[0]));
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
            Assert.Equal(0, slice.UnknownExcluded);
        }

        // [Constraint] complete Empty has a known negative existential role/window result. Missing/Unknown or a
        //   malformed use cannot establish that negative; a later matching use still satisfies the existential.
        //   Sequence retains its separate no-command-context => Unknown rule.
        [Fact]
        public void Uses_RetainsMissingVersusEmptyAndMalformedKnowledge_AcrossBoundedPages()
        {
            ReviewFilter filter = ReviewRows.Filter(from: 2, to: 3, roles: new[] { ItemRole.AdmittedStill },
                windows: new[] { "wanted-window" });
            UseSelection empty = SliceRules.StartUses(ItemUseSetStanding.Present);
            Assert.Equal(SliceRules.NoMatch, SliceRules.RoleState(empty));
            Assert.Equal(SliceRules.NoMatch, SliceRules.WindowState(empty));
            Assert.Equal(SliceRules.Unknown, SliceRules.UsesSequenceState(empty));
            foreach (ItemUseSetStanding standing in new[] { ItemUseSetStanding.Missing, ItemUseSetStanding.Unknown })
            {
                UseSelection missing = SliceRules.StartUses(standing);
                Assert.Equal(SliceRules.Unknown, SliceRules.RoleState(missing));
                Assert.Equal(SliceRules.Unknown, SliceRules.WindowState(missing));
            }
            UseSelection malformed = SliceRules.AccumulateUses(filter, empty,
                ImmutableArray.Create<ItemUse>(null, new ItemUse((ItemRole)99, EvidenceRequirement.Required, null, null, null)));
            Assert.Equal(SliceRules.Unknown, SliceRules.RoleState(malformed));
            Assert.Equal(SliceRules.Unknown, SliceRules.WindowState(malformed));
            UseSelection rolePage = SliceRules.AccumulateUses(filter, malformed,
                ImmutableArray.Create(ReviewRows.Use(ItemRole.AdmittedStill, 2, "other-window")));
            UseSelection windowPage = SliceRules.AccumulateUses(filter, rolePage,
                ImmutableArray.Create(ReviewRows.Use(ItemRole.Diagnostic, null, "wanted-window")));
            Assert.Equal(SliceRules.Match, SliceRules.RoleState(windowPage));
            Assert.Equal(SliceRules.Match, SliceRules.WindowState(windowPage));
            Assert.Equal(SliceRules.Match, SliceRules.UsesSequenceState(windowPage));
        }

        [Fact]
        public void Slice_SelectsEntriesByProducerWindowAndSealedAvailability_AndCountsLiveAvailabilityAsUnknown()
        {
            var rows = new Rows(_items);
            rows.Index.Add(_items.Entry("present-a", new[] { ReviewRows.Use(ItemRole.VideoInput, null, "window-1") }, "producer-a"));
            rows.Index.Add(_items.Entry("retired-b", new[] { ReviewRows.Use(ItemRole.VideoInput, null, "window-2") }, "producer-b", null, 200, ReviewRows.Domain, SealedPayload.Retired));

            Assert.Equal(new[] { "present-a" }, ItemIds(rows.Slice(ReviewRows.Filter(producers: new[] { "producer-a" }))));
            Assert.Equal(new[] { "retired-b" }, ItemIds(rows.Slice(ReviewRows.Filter(windows: new[] { "window-2" }))));
            Assert.Equal(new[] { "retired-b" }, ItemIds(rows.Slice(ReviewRows.Filter(availability: new[] { SealedPayload.Retired }))));
            ReviewSlice live = rows.Slice(ReviewRows.Filter(availability: new[] { SealedPayload.Retired }), 1000, null, false);
            Assert.Empty(live.Index);
            Assert.Equal(2, live.UnknownExcluded);
        }

        [Fact]
        public void Slice_TriggerIdsConjoinWithIndexConstraints_BeforeExpandingRelatedJobsAndTriggers()
        {
            var rows = new Rows(_items);
            rows.Timeline.Add(ReviewRows.Command(3, 3)); rows.Timeline.Add(ReviewRows.Command(4, 4));
            IndexEntry frame = _items.Entry("shared-frame", new[] { ReviewRows.Use(ItemRole.VideoInput, 3, "window-frame") });
            rows.Index.Add(frame);
            rows.Index.Add(_items.Entry("video", new[] { ReviewRows.Use(ItemRole.VideoOutput, 3, "window-output") }));
            rows.Jobs.Add(ReviewRows.Job("job-selected", "selected", ReviewRows.Item("video"), frame.Item));
            rows.Jobs.Add(ReviewRows.Job("job-other", "other", null, frame.Item));
            rows.Triggers.Add(ReviewRows.Trigger("selected", 3, 400, "gap-selected", "job-selected"));
            rows.Triggers.Add(ReviewRows.Trigger("other", 4, 400, null, "job-other"));
            rows.Gaps.Add(ReviewRows.Gap("gap-selected"));
            foreach (ReviewFilter filter in new[] {
                ReviewRows.Filter(roles: new[] { ItemRole.AdmittedStill }, triggers: new[] { "selected" }),
                ReviewRows.Filter(producers: new[] { "another-producer" }, triggers: new[] { "selected" }),
                ReviewRows.Filter(availability: new[] { SealedPayload.Retired }, triggers: new[] { "selected" }),
                ReviewRows.Filter(windows: new[] { "another-window" }, triggers: new[] { "selected" }) })
            {
                ReviewSlice excluded = rows.Slice(filter);
                Assert.Equal(ReviewStatus.Found, excluded.Status); Assert.Empty(excluded.Index);
                Assert.True(excluded.Jobs.Length == 0 && excluded.Triggers.Length == 0,
                    "no matching index: jobs=" + string.Join(",", JobIds(excluded)) + "; triggers=" + string.Join(",", TriggerIds(excluded)));
                Assert.Empty(excluded.Timeline); Assert.Empty(excluded.Gaps); Assert.Equal(0, excluded.UnknownExcluded);
            }

            var bothUses = ImmutableArray.Create(ReviewRows.Use(ItemRole.VideoInput, 3, "window-frame"), ReviewRows.Use(ItemRole.AdmittedStill, 3));
            _items.Set(frame.Item, bothUses);
            rows.Index[0] = new IndexEntry(frame.Item, frame.Producer, frame.Occurrence,
                ReviewItemRows.Summary(frame.Item, bothUses), frame.Payload, frame.ReviewCopy);
            ReviewSlice matching = rows.Slice(ReviewRows.Filter(roles: new[] { ItemRole.AdmittedStill }, triggers: new[] { "selected" }));
            Assert.Equal(ReviewStatus.Found, matching.Status); Assert.Equal(new[] { "shared-frame" }, ItemIds(matching));
            Assert.Equal(new[] { "job-selected" }, JobIds(matching)); Assert.Equal(new[] { "selected" }, TriggerIds(matching));
            Assert.Empty(matching.Timeline); Assert.Empty(matching.Gaps); Assert.Equal(0, matching.UnknownExcluded);

            ReviewSlice direct = rows.Slice(ReviewRows.Filter(triggers: new[] { "selected" }));
            Assert.Equal(ReviewStatus.Found, direct.Status); Assert.Equal(new[] { "adm-3" }, CommandIds(direct));
            Assert.Equal(new[] { "shared-frame", "video" }, ItemIds(direct)); Assert.Equal(new[] { "job-selected" }, JobIds(direct));
            Assert.Equal(new[] { "selected" }, TriggerIds(direct)); Assert.Equal(new[] { "gap-selected" }, GapIds(direct));
            Assert.Equal(0, direct.UnknownExcluded);
        }

        [Fact]
        public void Slice_TriggerIdsKeepSequenceTimeAndSessionConjunctions_AndUnknownDomainCounts()
        {
            var rows = new Rows(_items);
            rows.Timeline.Add(ReviewRows.Command(3, 3, "session-good", 250));
            rows.Index.Add(_items.Entry("frame", new[] { ReviewRows.Use(ItemRole.VideoInput, 3) }, session: "session-good", capturedTick: 250));
            rows.Index.Add(_items.Entry("video", new[] { ReviewRows.Use(ItemRole.VideoOutput, 3) }, session: "session-good", capturedTick: 250));
            rows.Jobs.Add(ReviewRows.Job("job-selected", "selected", ReviewRows.Item("video"), ReviewRows.Item("frame")));
            rows.Triggers.Add(ReviewRows.Trigger("selected", 3, 250, null, "job-selected"));
            ReviewFilter[] negatives = {
                ReviewRows.Filter(99, 99, triggers: new[] { "selected" }),
                ReviewRows.Filter(capturedFrom: ReviewRows.At(400), capturedTo: ReviewRows.At(450), triggers: new[] { "selected" }),
                ReviewRows.Filter(sessions: new[] { "another-session" }, triggers: new[] { "selected" }) };
            for (int at = 0; at < negatives.Length; at++)
            {
                ReviewSlice excluded = rows.Slice(negatives[at]);
                Assert.Equal(ReviewStatus.Found, excluded.Status); Assert.Empty(excluded.Timeline); Assert.Empty(excluded.Index);
                Assert.True(excluded.Jobs.Length == 0 && excluded.Triggers.Length == 0,
                    "context nonmatch: jobs=" + string.Join(",", JobIds(excluded)) + "; triggers=" + string.Join(",", TriggerIds(excluded)));
                Assert.Equal(at == 2 ? 1 : 0, excluded.UnknownExcluded);
            }
            ReviewFilter[] positives = {
                ReviewRows.Filter(3, 3, triggers: new[] { "selected" }),
                ReviewRows.Filter(capturedFrom: ReviewRows.At(200), capturedTo: ReviewRows.At(300), triggers: new[] { "selected" }),
                ReviewRows.Filter(sessions: new[] { "session-good" }, triggers: new[] { "selected" }) };
            for (int at = 0; at < positives.Length; at++)
            {
                ReviewSlice matching = rows.Slice(positives[at]);
                Assert.Equal(ReviewStatus.Found, matching.Status); Assert.Equal(new[] { "adm-3" }, CommandIds(matching));
                Assert.Equal(new[] { "frame", "video" }, ItemIds(matching)); Assert.Equal(new[] { "job-selected" }, JobIds(matching));
                Assert.Equal(at == 2 ? new string[0] : new[] { "selected" }, TriggerIds(matching));
                Assert.Equal(at == 2 ? 1 : 0, matching.UnknownExcluded);
            }
            ReviewSlice unknown = rows.Slice(ReviewRows.Filter(capturedFrom: ReviewRows.At(200, "clock-other"),
                capturedTo: ReviewRows.At(300, "clock-other"), triggers: new[] { "selected" }));
            Assert.Equal(ReviewStatus.Found, unknown.Status); Assert.Empty(unknown.Timeline); Assert.Empty(unknown.Index);
            Assert.Empty(unknown.Jobs); Assert.Empty(unknown.Triggers); Assert.Equal(4, unknown.UnknownExcluded);

            var bare = new Rows(_items);
            bare.Jobs.Add(ReviewRows.Job("job-bare", "selected", null));
            bare.Triggers.Add(ReviewRows.Trigger("selected", null, 250, null, "job-bare"));
            ReviewSlice triggerOnly = bare.Slice(ReviewRows.Filter(triggers: new[] { "selected" }));
            Assert.Equal(ReviewStatus.Found, triggerOnly.Status); Assert.Empty(triggerOnly.Index);
            Assert.Equal(new[] { "job-bare" }, JobIds(triggerOnly)); Assert.Equal(new[] { "selected" }, TriggerIds(triggerOnly));
            Assert.Equal(0, triggerOnly.UnknownExcluded);
        }

        [Fact]
        public void Slice_TriggerOwnContextCannotBeReplacedByMatchingRelatedRows()
        {
            var rows = new Rows(_items);
            rows.Timeline.Add(ReviewRows.Command(5, 5, "session-1"));
            rows.Triggers.Add(ReviewRows.Trigger("trigger-5", 5));
            ReviewSlice original = rows.Slice(ReviewRows.Filter(sessions: new[] { "session-1" }));
            Assert.Equal(ReviewStatus.Found, original.Status); Assert.Equal(new[] { "adm-5" }, CommandIds(original));
            Assert.Empty(original.Index); Assert.Empty(original.Jobs); Assert.Empty(original.Triggers); Assert.Equal(1, original.UnknownExcluded);

            rows.Timeline[0] = ReviewRows.Command(5, 5, "session-1", 200);
            rows.Index.Add(_items.Entry("frame", new[] { ReviewRows.Use(ItemRole.VideoInput, 5), ReviewRows.Use(ItemRole.AdmittedStill, 5) },
                session: "session-1", capturedTick: 200));
            rows.Jobs.Add(ReviewRows.Job("job-5", "trigger-5", null, ReviewRows.Item("frame")));
            ReviewFilter[] filters = {
                ReviewRows.Filter(sessions: new[] { "session-1" }),
                ReviewRows.Filter(capturedFrom: ReviewRows.At(150), capturedTo: ReviewRows.At(250)),
                ReviewRows.Filter(roles: new[] { ItemRole.AdmittedStill }, sessions: new[] { "session-1" }, triggers: new[] { "trigger-5" }) };
            for (int at = 0; at < filters.Length; at++)
            {
                ReviewSlice slice = rows.Slice(filters[at]);
                Assert.Equal(ReviewStatus.Found, slice.Status); Assert.Equal(new[] { "frame" }, ItemIds(slice));
                Assert.Equal(new[] { "job-5" }, JobIds(slice)); Assert.Empty(slice.Triggers);
                Assert.Equal(at == 2 ? new string[0] : new[] { "adm-5" }, CommandIds(slice));
                Assert.Equal(at == 1 ? 0 : 1, slice.UnknownExcluded);
            }
        }

        // [Constraint] P1 trigger ids: that trigger, the entries its jobs pin (frames and verified output), its jobs,
        //   the timeline command it names and the gap its FootageGapId names; nothing of the other trigger.
        [Fact]
        public void Slice_ReturnsTheTriggersCommandEntriesJobsAndFootageGap_WhenTriggerIdsAreSet()
        {
            var rows = new Rows(_items);
            rows.Timeline.Add(ReviewRows.Command(3, 3));
            rows.Timeline.Add(ReviewRows.Command(4, 4));
            rows.Index.Add(_items.Entry("frame-1", new[] { ReviewRows.Use(ItemRole.VideoInput) }));
            rows.Index.Add(_items.Entry("video-1", new[] { ReviewRows.Use(ItemRole.VideoOutput) }));
            rows.Index.Add(_items.Entry("frame-2", new[] { ReviewRows.Use(ItemRole.VideoInput) }));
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

        // [Constraint] the returned command and related trigger each match their own command coordinate.
        [Fact]
        public void Slice_AddsATriggerRelatingToAReturnedCommand()
        {
            var rows = new Rows(_items);
            rows.Timeline.Add(ReviewRows.Command(5, 5, "session-1"));
            rows.Triggers.Add(ReviewRows.Trigger("trigger-5", 5));

            ReviewSlice slice = rows.Slice(ReviewRows.Filter(5, 5));

            Assert.Equal(new[] { "trigger-5" }, TriggerIds(slice));
            Assert.Equal(0, slice.UnknownExcluded);
        }

        // [Constraint] P3: gaps only returns the matching gaps only; its other constraints still apply to the gaps.
        [Fact]
        public void Slice_ReturnsOnlyTheMatchingGaps_WhenGapsOnly()
        {
            var rows = new Rows(_items);
            rows.Timeline.Add(ReviewRows.Command(1, 1));
            rows.Index.Add(_items.Entry("item-1", new[] { ReviewRows.Use(ItemRole.AdmittedStill) }));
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
            var rows = new Rows(_items);
            rows.Timeline.Add(ReviewRows.Command(1, 1));
            rows.Timeline.Add(ReviewRows.Lifecycle("life-none", 2));
            rows.Timeline.Add(ReviewRows.Command(2, 3));
            rows.Index.Add(_items.Entry("item-1", new[] { ReviewRows.Use(ItemRole.AdmittedStill, 1) }));
            rows.Index.Add(_items.Entry("item-none", new[] { ReviewRows.Use(ItemRole.AdmittedStill) }));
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
                ReviewSlice page = rows.Slice(filter, 2, continuation);
                Assert.True(page.Timeline.Length + page.Index.Length + page.Triggers.Length + page.Jobs.Length + page.Gaps.Length <= 2);
                seen.AddRange(CommandIds(page));
                seen.AddRange(ItemIds(page));
                seen.AddRange(TriggerIds(page));
                seen.AddRange(JobIds(page));
                seen.AddRange(GapIds(page));
                unknown += page.UnknownExcluded;
                continuation = page.Continuation;
                if (continuation != null) Assert.True(ReviewContinuation.Parse(continuation, rows.Binding).Valid);
                pages++;
            } while (continuation != null && pages < 10);

            Assert.Equal(new[] { "adm-1", "adm-2", "item-1", "trigger-2", "job-1" }, seen.ToArray());
            Assert.Equal(3, pages);
            Assert.Equal(whole.UnknownExcluded, unknown);
            Assert.Equal(3, unknown);
        }

        // [Constraint] rr2 deliberately replaces append-visible continuation with the exact captured prefixes;
        //   the append stimulus remains, and a fresh traversal separately observes the new rows.
        [Fact]
        public void Slice_ResumesThePinnedPrefix_AfterLiveListsAppend()
        {
            var rows = new Rows(_items);
            rows.Index.Add(_items.Entry("item-1", new[] { ReviewRows.Use(ItemRole.AdmittedStill) }));
            rows.Index.Add(_items.Entry("item-2", new[] { ReviewRows.Use(ItemRole.AdmittedStill) }));
            ReviewFilter filter = ReviewRows.Filter();
            ReviewSlice first = rows.Slice(filter, 1, null, false);
            rows.Index.Add(_items.Entry("item-3", new[] { ReviewRows.Use(ItemRole.AdmittedStill) }));
            rows.Gaps.Add(ReviewRows.Gap("gap-new"));

            ReviewSlice second = rows.Slice(filter, 10, first.Continuation, false);

            Assert.Equal(new[] { "item-1" }, ItemIds(first));
            Assert.Equal(new[] { "item-2" }, ItemIds(second));
            Assert.Empty(second.Gaps);
            ReviewSlice fresh = rows.Slice(filter, 10, null, false);
            Assert.Equal(new[] { "item-1", "item-2", "item-3" }, ItemIds(fresh));
            Assert.Equal(new[] { "gap-new" }, GapIds(fresh));
        }

        // [Constraint] P4: a continuation is bound to its filter's digest and its source; anything else is not resumed.
        [Fact]
        public void Check_ResumesOnlyItsOwnSourceAndFilter_AndRejectsMalformedTokens()
        {
            var rows = new Rows(_items);
            for (int at = 0; at < 9; at++) rows.Index.Add(_items.Entry("item-" + at, new[] { ReviewRows.Use(ItemRole.AdmittedStill, 3) }));
            ReviewFilter filter = ReviewRows.Filter(1, 9);
            ReviewSlice first = rows.Slice(filter, 7);
            Assert.Equal(ReviewStatus.Found, first.Status);
            string token = first.Continuation;
            ReviewParseResult parsed = ReviewContinuation.Parse(token, rows.Binding);
            Assert.True(ReviewContinuation.Parse(null, rows.Binding).Valid);
            Assert.True(parsed.Valid);
            Assert.Equal(1, parsed.Resume.Position.List);
            Assert.Equal(7, parsed.Resume.Position.Ordinal);
            Assert.Equal(ReviewStatus.Found, rows.Slice(filter, 7, token).Status);
            Assert.Equal(ReviewStatus.Refused, rows.Slice(ReviewRows.Filter(1, 8), 7, token).Status);
            Assert.Equal(ReviewStatus.Refused, rows.Slice(filter, 7, token.Replace(parsed.Resume.Source, ReviewRows.Hex('0'))).Status);
            string[] malformed = { "rr1|F:manifest-1|" + SliceRules.FilterDigest(filter) + "|1|7", token + "|extra",
                token.Replace("|1|0|0|7", "|5|0|0|7"), token.Replace("|1|0|0|7", "|1|0|0|-2"), "garbage" };
            foreach (string bad in malformed)
            { Assert.False(ReviewContinuation.Parse(bad, rows.Binding).Valid); Assert.Equal(ReviewStatus.Refused, rows.Slice(filter, 7, bad).Status); }
        }
        // [Constraint] a live continuation names its execution: the same execution and activation always give the same
        //   source, another execution or another activation gives another, none equals a published source, and the
        //   source never holds the token separator.
        [Fact]
        public void LiveSource_NamesItsExecutionAndActivation_AndNeverTheSeparator()
        {
            var root = new StorageRoot("root-s");
            string a = ReviewContinuation.BindingKey(new ExecutionBinding(root, "exec-a", "act-1"));

            Assert.Equal(a, ReviewContinuation.BindingKey(new ExecutionBinding(root, "exec-a", "act-1")));
            Assert.NotEqual(a, ReviewContinuation.BindingKey(new ExecutionBinding(root, "exec-b", "act-1")));
            Assert.NotEqual(a, ReviewContinuation.BindingKey(new ExecutionBinding(root, "exec-a", "act-2")));
            Assert.NotEqual(ReviewContinuation.BindingKey(new ExecutionBinding(root, "exec-a|x", "act-1")), ReviewContinuation.BindingKey(new ExecutionBinding(root, "exec-a", "x|act-1")));
            Assert.DoesNotContain("|", ReviewContinuation.BindingKey(new ExecutionBinding(root, "exec-a|x", "act|1")));
            Assert.NotEqual(ReviewContinuation.PublicationKey(new PublicationRef("exec-a", "p", "manifest-1",
                new PublishedFile("foundation", 1, ReviewRows.Hex('a')), 1, 4)), a);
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

                        var rows = new Rows(_items);
            foreach (CommandFact command in commands) rows.Timeline.Add(new TimelineEntry(TimelineEntryKind.Command, command, null));
            foreach (LifecycleFact fact in events) rows.Timeline.Add(new TimelineEntry(TimelineEntryKind.Lifecycle, null, fact));
            ImmutableArray<TimelineEntry> timeline = rows.Slice(ReviewRows.Filter(), final: false).Timeline;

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
            var items = ImmutableArray.Create(new ItemSummary(kept, ReviewRows.Producer("p"), occurrence, ReviewItemRows.Summary(kept, uses), false, false), new ItemSummary(gone, ReviewRows.Producer("p"), occurrence, ReviewItemRows.Summary(gone, uses), true, true));
            SealedJob sealedShape = ReviewRows.Job("job-1", "trigger-1", kept, gone);
            var summary = new JobSummary(sealedShape.Job, sealedShape.Producer, sealedShape.TriggerClass, JobDisposition.Completed, PendingReason.None, kept, null, sealedShape.Windows, null, new AttemptSummary(1, 0, 0, null, null));

            _items.Set(kept, uses); _items.Set(gone, uses);
            var rows = new Rows(_items) { LiveItems = items, LiveJobs = ImmutableArray.Create(summary) };
            ReviewSlice slice = rows.Slice(ReviewRows.Filter(), final: false);
            ImmutableArray<IndexEntry> index = slice.Index;
            ImmutableArray<SealedJob> jobs = slice.Jobs;

            Assert.Same(kept, index[0].Item);
            Assert.Equal(SealedPayload.Present, index[0].Payload);
            Assert.Equal(SealedPayload.Retired, index[1].Payload);
            Assert.False(index[0].ReviewCopy);
            Assert.Same(items[0].UseSummary, index[0].UseSummary);
            ReviewItemUsesPage actualUses = rows.Uses(slice, kept);
            Assert.Equal(ReviewItemUsesStatus.Page, actualUses.Status);
            Assert.Same(uses[0], Assert.Single(actualUses.ItemUses));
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

            _items.Set(output, ImmutableArray<ItemUse>.Empty);
            var row = new ItemSummary(output, shape.Producer, null, ReviewItemRows.Summary(output, ImmutableArray<ItemUse>.Empty), false, false);
            var rows = new Rows(_items) { LiveItems = ImmutableArray.Create(row), LiveJobs = ImmutableArray.Create(carried, bare) };
            ImmutableArray<SealedJob> jobs = rows.Slice(ReviewRows.Filter(), final: false).Jobs;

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
