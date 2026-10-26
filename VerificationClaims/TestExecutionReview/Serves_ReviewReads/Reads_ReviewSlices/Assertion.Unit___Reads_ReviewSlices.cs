// ◆ Unit cases for ReviewRetrieval over scripted owners: the published overview and slices, the labelled live summary
//   and slices, refusals and the filter-bound continuation, and the series and payload fallbacks to the bundle.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;
using Mega.TestExecutionReview.Serves_ReviewReads;
using Mega.TestExecutionReview.Serves_ReviewReads.Reads_ReviewSlices;
using Xunit;

namespace Mega.Tests.TestExecutionReview.Serves_ReviewReads.Reads_ReviewSlices
{
    public sealed class Reads_ReviewSlicesUnitTest
    {
        private const string Manifest = "manifest-m1";
        private static readonly ExecutionBinding Binding = new ExecutionBinding(new StorageRoot("root-rv"), ReviewRows.ExecutionId, "act-r");
        private static readonly MonotonicCut Cut = new MonotonicCut(77, TimeSpan.FromSeconds(30));

        private readonly ScriptedReviewOwners _owners = new ScriptedReviewOwners();

        private IReviewRead Review()
        {
            return UnitFactory.Create(_owners, _owners, _owners, _owners);
        }

        private static Readiness Kind(ReadinessKind kind)
        {
            return new Readiness(kind, ImmutableArray<PendingWorkReason>.Empty, ImmutableArray<PendingJob>.Empty, null, ReadinessUnavailable.None, "");
        }

        private static ReadExecutionResult HistoryFound(int commands, int events)
        {
            var commandFacts = new CommandFact[commands];
            for (int i = 0; i < commands; i++) commandFacts[i] = ReviewRows.Command(i + 1, 10 * (i + 1)).Command;
            var eventFacts = new LifecycleFact[events];
            for (int i = 0; i < events; i++) eventFacts[i] = ReviewRows.Fact("life-" + i, 10 * i + 5);
            var terminal = new TerminalSnapshot("terminal-r", TerminalOutcome.Failed, 3, 40, ReviewRows.At(900), new TerminalBasis(BasisKind.Lifecycle, "life-0"));
            return new ReadExecutionResult(ReadExecutionStatus.Found, new ExecutionSnapshot(null, 40, ImmutableArray.Create(commandFacts), ImmutableArray.Create(eventFacts), terminal, null), ReadUnavailableReason.None, RefusalExplanation.None);
        }

        private static ReadExecutionResult HistoryRead(ReadExecutionStatus status)
        {
            return new ReadExecutionResult(status, null, ReadUnavailableReason.None, RefusalExplanation.None);
        }

        private static EvidenceAnswer EvidenceFound(int items, int jobs, int gaps)
        {
            var itemSummaries = new ItemSummary[items];
            for (int i = 0; i < items; i++)
            {
                IndexEntry entry = ReviewRows.Entry("item-" + i, new[] { ReviewRows.Use(ItemRole.AdmittedStill, 1) });
                itemSummaries[i] = new ItemSummary(entry.Item, entry.Producer, entry.Occurrence, entry.Uses, false, false);
            }
            var jobSummaries = new JobSummary[jobs];
            for (int i = 0; i < jobs; i++)
            {
                SealedJob job = ReviewRows.Job("job-" + i, "trigger-" + i, null, ReviewRows.Item("item-0"));
                jobSummaries[i] = new JobSummary(job.Job, job.Producer, job.TriggerClass, JobDisposition.Pending, PendingReason.CpuBusy, null, null, job.Windows, null, new AttemptSummary(0, 0, 0, null, null));
            }
            var gapList = new EvidenceGap[gaps];
            for (int i = 0; i < gaps; i++) gapList[i] = ReviewRows.Gap("gap-" + i);
            var snapshot = new EvidenceSnapshot(12, EvidenceStage.HandoffBound, ImmutableArray<ProducerSummary>.Empty, ImmutableArray.Create(itemSummaries), ImmutableArray.Create(gapList),
                null, ImmutableArray.Create(jobSummaries), null, null, Completeness.Unknown, ImmutableArray<string>.Empty, ImmutableArray<CleanupDuty>.Empty);
            return new EvidenceAnswer(EvidenceReadStatus.Found, snapshot, EvidenceRefusal.None);
        }

        private static EvidenceAnswer EvidenceRead(EvidenceReadStatus status)
        {
            return new EvidenceAnswer(status, null, EvidenceRefusal.None);
        }

        private static PublicationAnswer Published()
        {
            return new PublicationAnswer(PublicationReadStatus.Found, new PublicationRef(ReviewRows.ExecutionId, "ns-r", Manifest, "foundation-f1", ImmutableArray<PublishedFile>.Empty), null);
        }

        private static PublicationAnswer PublicationRead(PublicationReadStatus status)
        {
            return new PublicationAnswer(status, null, null);
        }

        private static readonly SampleSeriesReference SealedSeries = new SampleSeriesReference(60, ReviewRows.Hex('6'), 30);

        private static FoundationAnswer FoundationOf(string manifest, params IndexEntry[] index)
        {
            var spine = new ExecutionSpine(ReviewRows.ExecutionId, null, null, SealedSeries, null, Completeness.Complete, ImmutableArray<string>.Empty);
            var foundation = new ReviewFoundation(ContentKind.FailureOrInterruption, spine,
                ImmutableArray.Create(ReviewRows.Command(1, 10), ReviewRows.Command(2, 20), ReviewRows.Lifecycle("life-1", 15, 1)), ImmutableArray.Create(index),
                ImmutableArray.Create(ReviewRows.Job("job-1", "trigger-1", null, ReviewRows.Item("item-a"))), ImmutableArray.Create(ReviewRows.Trigger("trigger-1", 1, 400, null, "job-1")),
                ImmutableArray.Create(ReviewRows.Gap("gap-1"), ReviewRows.Gap("gap-2")), manifest);
            return new FoundationAnswer(PublicationReadStatus.Found, foundation);
        }

        private static IndexEntry Sealed(string itemId, SealedPayload payload, bool reviewCopy)
        {
            IndexEntry entry = ReviewRows.Entry(itemId, new[] { ReviewRows.Use(ItemRole.AdmittedStill, 1) }, "producer-frames", null, 200, ReviewRows.Domain, payload);
            return new IndexEntry(entry.Item, entry.Producer, entry.Occurrence, entry.Uses, payload, reviewCopy);
        }

        private void ScriptPublished()
        {
            _owners.History = HistoryRead(ReadExecutionStatus.Absent);
            _owners.Evidence = EvidenceRead(EvidenceReadStatus.Absent);
            _owners.Publication = Published();
            _owners.Foundation = FoundationOf(Manifest, Sealed("item-a", SealedPayload.Present, true), Sealed("item-b", SealedPayload.Present, true));
            _owners.Derived = Kind(ReadinessKind.Published);
        }

        private void ScriptLive()
        {
            _owners.History = HistoryFound(2, 1);
            _owners.Evidence = EvidenceFound(3, 1, 2);
            _owners.Publication = PublicationRead(PublicationReadStatus.Absent);
            _owners.Derived = Kind(ReadinessKind.Running);
        }

        private static ReadReviewRequest Slice(ReviewFilter filter, int maxItems, string continuation)
        {
            return new ReadReviewRequest(Binding, filter, maxItems, continuation, Cut);
        }

        private static void AssertNoRows(ReviewStatus status, ReviewSlice slice)
        {
            Assert.True(status == slice.Status, "expected " + status + " but was " + slice.Status);
            Assert.Empty(slice.Timeline);
            Assert.Empty(slice.Index);
            Assert.Empty(slice.Jobs);
            Assert.Empty(slice.Triggers);
            Assert.Empty(slice.Gaps);
            Assert.Null(slice.Continuation);
        }


        // [Constraint] a published execution is served from its foundation even with no history or inventory left:
        //   the overview's counts, spine and both digests, Final, and the readiness the rules derived.
        [Fact]
        public void OpenReview_ServesThePublishedOverview_FinalAndBoundToItsDigests_EvenWithTheSourceGone()
        {
            ScriptPublished();

            ReviewAnswer answer = Review().OpenReview(new OpenReviewRequest(Binding, Cut), CancellationToken.None);

            Assert.Equal(ReviewStatus.Found, answer.Status);
            Assert.True(answer.Final);
            Assert.Null(answer.Live);
            Assert.Same(_owners.Derived, answer.Readiness);
            Assert.Same(_owners.Foundation.Foundation.Spine, answer.Overview.Spine);
            Assert.Equal(Manifest, answer.Overview.SourceManifestDigest);
            Assert.Equal("foundation-f1", answer.Overview.FoundationDigest);
            ReviewCounts counts = answer.Overview.Counts;
            Assert.Equal(new long[] { 3, 2, 1, 1, 2 }, new[] { counts.Timeline, counts.Index, counts.Jobs, counts.Triggers, counts.Gaps });
        }

        [Fact]
        public void OpenReview_ServesNoOverview_WhenTheFoundationIsNotBoundToThePublicationOrIsUnread()
        {
            ScriptPublished();
            _owners.Foundation = FoundationOf("manifest-other", Sealed("item-a", SealedPayload.Present, true));
            ReviewAnswer unbound = Review().OpenReview(new OpenReviewRequest(Binding, Cut), CancellationToken.None);
            _owners.Foundation = new FoundationAnswer(PublicationReadStatus.Expired, null);
            ReviewAnswer expired = Review().OpenReview(new OpenReviewRequest(Binding, Cut), CancellationToken.None);

            Assert.Equal(ReviewStatus.Unavailable, unbound.Status);
            Assert.Null(unbound.Overview);
            Assert.False(unbound.Final);
            Assert.Equal(ReviewStatus.Expired, expired.Status);
            Assert.Null(expired.Overview);
        }

        // [Constraint] before publication: the live summary with the history's and inventory's own counts, triggers
        //   zero (the ledger exists only at the seal), labelled not final.
        [Fact]
        public void OpenReview_ServesALiveSummaryLabelledNotFinal_BeforePublication()
        {
            ScriptLive();

            ReviewAnswer answer = Review().OpenReview(new OpenReviewRequest(Binding, Cut), CancellationToken.None);

            Assert.Equal(ReviewStatus.Found, answer.Status);
            Assert.False(answer.Final);
            Assert.Null(answer.Overview);
            Assert.Same(_owners.Derived, answer.Readiness);
            Assert.Equal(ReviewRows.ExecutionId, answer.Live.ExecutionId);
            Assert.Same(_owners.History.Snapshot.Terminal, answer.Live.Terminal);
            Assert.Equal(Completeness.Unknown, answer.Live.Completeness);
            ReviewCounts counts = answer.Live.Counts;
            Assert.Equal(new long[] { 3, 3, 1, 0, 2 }, new[] { counts.Timeline, counts.Index, counts.Jobs, counts.Triggers, counts.Gaps });
        }

        // [Constraint] P6: an absent, changing or unreadable inventory never becomes zero counts: Unavailable (or its
        //   Expired), no summary, readiness still disclosed.
        [Fact]
        public void OpenReview_ClaimsNoCounts_WhenTheLiveInventoryIsAbsentOrUnreadable()
        {
            ScriptLive();
            EvidenceReadStatus[] unread = { EvidenceReadStatus.Absent, EvidenceReadStatus.Changing, EvidenceReadStatus.Unavailable, EvidenceReadStatus.Refused };
            foreach (EvidenceReadStatus status in unread)
            {
                _owners.Evidence = EvidenceRead(status);
                ReviewAnswer answer = Review().OpenReview(new OpenReviewRequest(Binding, Cut), CancellationToken.None);
                Assert.True(ReviewStatus.Unavailable == answer.Status, status + ": " + answer.Status);
                Assert.Null(answer.Live);
                Assert.Same(_owners.Derived, answer.Readiness);
            }
            _owners.Evidence = EvidenceRead(EvidenceReadStatus.Expired);
            Assert.Equal(ReviewStatus.Expired, Review().OpenReview(new OpenReviewRequest(Binding, Cut), CancellationToken.None).Status);
        }

        [Fact]
        public void OpenReview_AnswersAbsent_ForAnUnpublishedExecutionWithNoHistory()
        {
            _owners.History = HistoryRead(ReadExecutionStatus.Absent);
            _owners.Evidence = EvidenceRead(EvidenceReadStatus.Absent);
            _owners.Publication = PublicationRead(PublicationReadStatus.Absent);
            _owners.Derived = Kind(ReadinessKind.ActivationAbsent);

            ReviewAnswer answer = Review().OpenReview(new OpenReviewRequest(Binding, Cut), CancellationToken.None);

            Assert.Equal(ReviewStatus.Absent, answer.Status);
            Assert.Equal(ReadinessKind.ActivationAbsent, answer.Readiness.Kind);
            Assert.Null(answer.Live);
        }

        // [Constraint] P5: a request ReviewRead cannot serve is Refused with nothing read.
        [Fact]
        public void OpenReviewAndReadReview_RefuseARequestWithoutABinding_WithNothingRead()
        {
            Assert.Equal(ReviewStatus.Refused, Review().OpenReview(null, CancellationToken.None).Status);
            Assert.Equal(ReviewStatus.Refused, Review().OpenReview(new OpenReviewRequest(null, Cut), CancellationToken.None).Status);
            AssertNoRows(ReviewStatus.Refused, Review().ReadReview(null, CancellationToken.None));
            AssertNoRows(ReviewStatus.Refused, Review().ReadReview(new ReadReviewRequest(null, ReviewRows.Filter(), 5, null, Cut), CancellationToken.None));
            AssertNoRows(ReviewStatus.Refused, Review().ReadReview(Slice(null, 5, null), CancellationToken.None));
            AssertNoRows(ReviewStatus.Refused, Review().ReadReview(Slice(ReviewRows.Filter(), 0, null), CancellationToken.None));
            Assert.Empty(_owners.Calls);
        }


        // [Constraint] a published slice is Final, echoes the filter, and pages through every row with the continuation
        //   it hands out; exactly permitted: MaxItems 1 is served.
        [Fact]
        public void ReadReview_PagesThePublishedFoundation_FinalWithItsOwnContinuation()
        {
            ScriptPublished();
            ReviewFilter filter = ReviewRows.Filter();

            ReviewSlice first = Review().ReadReview(Slice(filter, 4, null), CancellationToken.None);
            ReviewSlice second = Review().ReadReview(Slice(filter, 4, first.Continuation), CancellationToken.None);
            ReviewSlice single = Review().ReadReview(Slice(filter, 1, null), CancellationToken.None);

            Assert.Equal(ReviewStatus.Found, first.Status);
            Assert.True(first.Final);
            Assert.Same(filter, first.Applied);
            Assert.Equal(3, first.Timeline.Length);
            Assert.Single(first.Index);
            Assert.NotNull(first.Continuation);
            Assert.Single(second.Index);
            Assert.Single(second.Triggers);
            Assert.Single(second.Jobs);
            Assert.Single(second.Gaps);
            Assert.NotNull(second.Continuation);
            ReviewSlice third = Review().ReadReview(Slice(filter, 4, second.Continuation), CancellationToken.None);
            Assert.Single(third.Gaps);
            Assert.Null(third.Continuation);
            Assert.Single(single.Timeline);
        }

        // [Constraint] P4/P5: a continuation presented with another filter is Refused, never resumed under it; a
        //   malformed one is Refused; one of another source (a live continuation, now published) gets no rows.
        [Fact]
        public void ReadReview_RefusesAContinuationOfAnotherFilterOrMalformed_AndServesNoRowsForAnotherSource()
        {
            ScriptPublished();
            ReviewFilter filter = ReviewRows.Filter(1, 2);
            ReviewSlice first = Review().ReadReview(Slice(filter, 1, null), CancellationToken.None);
            Assert.NotNull(first.Continuation);

            AssertNoRows(ReviewStatus.Refused, Review().ReadReview(Slice(ReviewRows.Filter(1, 3), 1, first.Continuation), CancellationToken.None));
            AssertNoRows(ReviewStatus.Refused, Review().ReadReview(Slice(filter, 1, "rr1|nonsense"), CancellationToken.None));
            string liveToken = "rr1|" + SliceRules.LiveSource + "|" + SliceRules.FilterDigest(filter) + "|0|1";
            AssertNoRows(ReviewStatus.Found, Review().ReadReview(Slice(filter, 1, liveToken), CancellationToken.None));
            Assert.Equal(1, Review().ReadReview(Slice(filter, 1, first.Continuation), CancellationToken.None).Timeline.Length);
        }

        // [Constraint] before publication: the live shapes (timeline merged, entries, jobs), no triggers, Final false.
        [Fact]
        public void ReadReview_ServesTheLiveRowsLabelledNotFinal_WithNoTriggers_BeforePublication()
        {
            ScriptLive();

            ReviewSlice slice = Review().ReadReview(Slice(ReviewRows.Filter(), 100, null), CancellationToken.None);

            Assert.Equal(ReviewStatus.Found, slice.Status);
            Assert.False(slice.Final);
            Assert.Equal(3, slice.Timeline.Length);
            Assert.Equal(TimelineEntryKind.Lifecycle, slice.Timeline[0].Kind);
            Assert.Equal(3, slice.Index.Length);
            Assert.Single(slice.Jobs);
            Assert.Empty(slice.Triggers);
            Assert.Equal(2, slice.Gaps.Length);
            Assert.Null(slice.Continuation);
            Assert.DoesNotContain("foundation", _owners.Calls);
        }

        // [Constraint] P6 for slices: an absent or unreadable live inventory gives no rows (Unavailable), never an
        //   empty Found slice.
        [Fact]
        public void ReadReview_ServesNoRows_WhenTheLiveInventoryIsAbsentOrUnreadable()
        {
            ScriptLive();
            _owners.Evidence = EvidenceRead(EvidenceReadStatus.Absent);
            AssertNoRows(ReviewStatus.Unavailable, Review().ReadReview(Slice(ReviewRows.Filter(), 10, null), CancellationToken.None));
            _owners.Evidence = EvidenceRead(EvidenceReadStatus.Unavailable);
            AssertNoRows(ReviewStatus.Unavailable, Review().ReadReview(Slice(ReviewRows.Filter(), 10, null), CancellationToken.None));
            _owners.History = HistoryRead(ReadExecutionStatus.Absent);
            AssertNoRows(ReviewStatus.Absent, Review().ReadReview(Slice(ReviewRows.Filter(), 10, null), CancellationToken.None));
        }


        private static SeriesAnswer SeriesOf(SeriesReadStatus status, RetainedDataUnavailableReason reason = RetainedDataUnavailableReason.None)
        {
            return new SeriesAnswer(status, ImmutableArray<MachineSample>.Empty, 0, status == SeriesReadStatus.Read, reason);
        }

        [Fact]
        public void ReadSeries_AnswersFromTheInventory_WhenItReads_WithoutTouchingTheBundle()
        {
            _owners.InventorySeries = SeriesOf(SeriesReadStatus.Read);

            SeriesAnswer answer = Review().ReadSeries(new ReadSeriesRequest(Binding, null, 0, 50, Cut), CancellationToken.None);

            Assert.Same(_owners.InventorySeries, answer);
            Assert.Equal(new[] { "series" }, _owners.Calls);
        }

        // [Constraint] the inventory's series is gone for a published execution: the bundle's copy is read, pinned to
        //   the sealed series of the foundation's spine when the request names none, from the same index and bound.
        [Fact]
        public void ReadSeries_ReadsTheBundlesCopyPinnedToTheSealedSeries_WhenThePublishedInventoryHasNone()
        {
            ScriptPublished();
            _owners.InventorySeries = SeriesOf(SeriesReadStatus.Missing);
            _owners.PublishedSeries = SeriesOf(SeriesReadStatus.Read);

            SeriesAnswer answer = Review().ReadSeries(new ReadSeriesRequest(Binding, null, 40, 25, Cut), CancellationToken.None);

            Assert.Same(_owners.PublishedSeries, answer);
            Assert.Same(SealedSeries, _owners.PublishedSeriesRequest.Expected);
            Assert.Equal(40, _owners.PublishedSeriesRequest.FromIndex);
            Assert.Equal(25, _owners.PublishedSeriesRequest.MaxItems);
        }

        [Fact]
        public void ReadSeries_KeepsTheInventorysUnavailability_WhenNothingWasPublished()
        {
            _owners.InventorySeries = SeriesOf(SeriesReadStatus.Unavailable, RetainedDataUnavailableReason.ExpectedDataMissing);
            _owners.Publication = PublicationRead(PublicationReadStatus.Absent);

            SeriesAnswer answer = Review().ReadSeries(new ReadSeriesRequest(Binding, SealedSeries, 0, 10, Cut), CancellationToken.None);

            Assert.Same(_owners.InventorySeries, answer);
            Assert.DoesNotContain("published-series", _owners.Calls);
        }


        private static PayloadAnswer PayloadOf(PayloadStatus status, EvidenceReference item, RetainedDataUnavailableReason reason = RetainedDataUnavailableReason.None)
        {
            return status == PayloadStatus.Bytes
                ? new PayloadAnswer(status, ImmutableArray.Create<byte>(1, 2, 3), item.Length, item.Sha256, RetainedDataUnavailableReason.None)
                : new PayloadAnswer(status, ImmutableArray<byte>.Empty, 0, null, reason);
        }

        private ReviewEvidenceAnswer ReadPayload(EvidenceReference item)
        {
            return Review().ReadEvidence(new ReviewEvidenceRequest(Binding, item, 0, 4096, Cut), CancellationToken.None);
        }

        [Fact]
        public void ReadEvidence_ServesTheInventorysBytes_OnlyUnderTheRequestedBinding()
        {
            EvidenceReference item = ReviewRows.Item("item-a");
            _owners.InventoryPayload = PayloadOf(PayloadStatus.Bytes, item);
            ReviewEvidenceAnswer served = ReadPayload(item);

            _owners.InventoryPayload = new PayloadAnswer(PayloadStatus.Bytes, ImmutableArray.Create<byte>(9), item.Length, ReviewRows.Hex('b'), RetainedDataUnavailableReason.None);
            ReviewEvidenceAnswer otherDigest = ReadPayload(item);

            Assert.Equal(PayloadStatus.Bytes, served.Status);
            Assert.Equal(new byte[] { 1, 2, 3 }, served.Bytes);
            Assert.Equal(item.Sha256, served.Sha256);
            Assert.Equal(PayloadStatus.Unavailable, otherDigest.Status);
            Assert.Equal(RetainedDataUnavailableReason.DigestMismatch, otherDigest.Unavailable);
            Assert.Empty(otherDigest.Bytes);
        }

        // [Constraint] for a published execution: a sealed Unavailable entry stays Unavailable (the bundle is not read
        //   for it), a sealed Retired entry is Retired, a review copy is served from the bundle checked against the
        //   binding, and an entry without a review copy keeps the inventory's answer.
        [Fact]
        public void ReadEvidence_FollowsTheSealedEntry_WhenThePublishedInventoryNoLongerHoldsThePayload()
        {
            ScriptPublished();
            _owners.Foundation = FoundationOf(Manifest, Sealed("lost", SealedPayload.Unavailable, true), Sealed("retired", SealedPayload.Retired, false), Sealed("copied", SealedPayload.Present, true), Sealed("input", SealedPayload.Present, false));
            _owners.InventoryPayload = PayloadOf(PayloadStatus.Missing, ReviewRows.Item("lost"));
            _owners.PublishedPayload = PayloadOf(PayloadStatus.Bytes, ReviewRows.Item("copied"));

            ReviewEvidenceAnswer lost = ReadPayload(ReviewRows.Item("lost"));
            Assert.DoesNotContain("published-payload", _owners.Calls);
            ReviewEvidenceAnswer retired = ReadPayload(ReviewRows.Item("retired"));
            ReviewEvidenceAnswer copied = ReadPayload(ReviewRows.Item("copied"));
            ReviewEvidenceAnswer input = ReadPayload(ReviewRows.Item("input"));

            Assert.Equal(PayloadStatus.Unavailable, lost.Status);
            Assert.Equal(RetainedDataUnavailableReason.ExpectedDataMissing, lost.Unavailable);
            Assert.Empty(lost.Bytes);
            Assert.Equal(PayloadStatus.Retired, retired.Status);
            Assert.Equal(PayloadStatus.Bytes, copied.Status);
            Assert.Equal(ReviewRows.Item("copied").ItemId, _owners.PublishedPayloadRequest.Item.ItemId);
            Assert.Equal(PayloadStatus.Missing, input.Status);
        }

        [Fact]
        public void ReadEvidence_KeepsTheInventorysAnswer_WhenNothingWasPublished_AndRefusesAMissingItem()
        {
            EvidenceReference item = ReviewRows.Item("item-a");
            _owners.InventoryPayload = PayloadOf(PayloadStatus.Unavailable, item, RetainedDataUnavailableReason.Storage);
            _owners.Publication = PublicationRead(PublicationReadStatus.Absent);

            ReviewEvidenceAnswer answer = ReadPayload(item);

            Assert.Equal(PayloadStatus.Unavailable, answer.Status);
            Assert.Equal(RetainedDataUnavailableReason.Storage, answer.Unavailable);
            Assert.Equal(PayloadStatus.Refused, Review().ReadEvidence(new ReviewEvidenceRequest(Binding, null, 0, 10, Cut), CancellationToken.None).Status);
        }

        [Fact]
        public void UnitFactoryCreate_BuildsANewWorkingRetrievalOnEachCall()
        {
            ScriptLive();
            IReviewRead first = UnitFactory.Create(_owners, _owners, _owners, _owners);
            IReviewRead second = UnitFactory.Create(_owners, _owners, _owners, _owners);

            Assert.NotSame(first, second);
            Assert.Equal(ReviewStatus.Found, first.OpenReview(new OpenReviewRequest(Binding, Cut), CancellationToken.None).Status);
        }
    }
}
