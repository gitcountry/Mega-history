// ◆ Unit cases for ReviewRetrieval over scripted owners: the published overview and slices, the labelled live summary
//   and slices, refusals and the filter-bound continuation, and the series and payload fallbacks to the bundle.
using System;
using System.Collections.Immutable;
using System.Linq;
using Mega.Tests.TestFacilities.Controls_TestTime;
using System.Threading;
using System.Threading.Tasks;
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
        private MonotonicCut Cut { get { return new MonotonicCut(_clock.GetTimestamp(), TimeSpan.FromSeconds(30)); } }

        private readonly ReviewItemRows _items = new ReviewItemRows();
        private readonly ScriptedReviewOwners _owners;
        private readonly UndeliveredTimerClock _clock = new UndeliveredTimerClock();
        private int _version = 100;
        private static readonly ReviewReadLimits Limits = new ReviewReadLimits(2, 32000000, 1000, 4000000,
            8000000, 7, 65536, 65536, 65536, 65536, 65536);
        public Reads_ReviewSlicesUnitTest()
        { _owners = new ScriptedReviewOwners(_items); }

        private IReviewRead Review()
        {
            _owners.Capture();
            return UnitFactory.Create(_owners, _owners, _owners, _owners, _clock, Limits);
        }

        [Fact]
        public void ReaderCapacity_RefusesWithoutSourceCalls_ThenProgressesAfterTheHeldReadAndAThrownOwnerJoin()
        {
            ScriptLive(); _owners.Capture();
            var single = new ReviewReadLimits(1, Limits.MaxRetainedBytesPerRead, Limits.MaxPageItems,
                Limits.MaxPagePayloadBytes, Limits.SourceQuantumBytes, Limits.SourceQuantumRevisions,
                Limits.HistoryTransferBytes, Limits.InventoryTransferBytes, Limits.PublicationTransferBytes,
                Limits.CatalogTransferBytes, Limits.ReadinessTransferBytes);
            IReviewRead subject = UnitFactory.Create(_owners, _owners, _owners, _owners, _clock, single);
            using (var entered = new ManualResetEventSlim())
            using (var release = new ManualResetEventSlim())
            {
                int first = 0;
                _owners.OnRead = call =>
                {
                    if (call.Read == "publication" && Interlocked.Increment(ref first) == 1)
                    {
                        entered.Set();
                        if (!release.Wait(TimeSpan.FromSeconds(10))) throw new InvalidOperationException("held test owner was not released");
                    }
                };
                Task<ReviewSlice> held = Task.Run(() => subject.ReadReview(Slice(ReviewRows.Filter(), 1, null), CancellationToken.None));
                try
                {
                    Assert.True(entered.Wait(TimeSpan.FromSeconds(10)), "actual source call entered");
                    int before = _owners.Calls.Length;
                    ReviewAnswer pressure = subject.OpenReview(new OpenReviewRequest(Binding, Cut), CancellationToken.None);
                    Assert.Equal(ReviewStatus.Unavailable, pressure.Status); Assert.Null(pressure.Live); Assert.Null(pressure.Overview);
                    Assert.Equal(before, _owners.Calls.Length);
                }
                finally { release.Set(); Assert.True(held.Wait(TimeSpan.FromSeconds(10)), "held read joined"); }
                Assert.Equal(ReviewStatus.Found, held.Result.Status);
            }
            _owners.OnRead = call => { throw new InvalidOperationException("actual owner failure"); };
            Assert.Throws<InvalidOperationException>(() => subject.ReadReview(Slice(ReviewRows.Filter(), 1, null), CancellationToken.None));
            _owners.OnRead = null;
            Assert.Equal(ReviewStatus.Found, subject.OpenReview(new OpenReviewRequest(Binding, Cut), CancellationToken.None).Status);
        }

        [Fact]
        public void ReadReview_ReleasesAReadyMoreCursorReturnedAfterTheCut_AndAFreshReadStillProgresses()
        {
            ScriptLive();
            int histories = 0;
            _owners.OnRead = call =>
            {
                if (call.Read == "history" && ++histories == 2) _clock.Advance(TimeSpan.FromSeconds(31));
            };
            IReviewRead subject = Review();
            ReviewSlice expired = subject.ReadReview(Slice(ReviewRows.Filter(), 1, null), CancellationToken.None);
            AssertNoRows(ReviewStatus.Expired, expired);
            Assert.Equal(2, histories);
            Assert.Contains(_owners.ReleasedHistory, cursor => cursor.Token == "h:1");
            _owners.OnRead = null;
            ReviewSlice healthy = subject.ReadReview(Slice(ReviewRows.Filter(), 1, null), CancellationToken.None);
            Assert.Equal(ReviewStatus.Found, healthy.Status);
            Assert.Single(healthy.Timeline);
            Assert.NotNull(healthy.Continuation);
        }

        private static Readiness Kind(ReadinessKind kind)
        {
            return new Readiness(kind, ImmutableArray<PendingWorkReason>.Empty, ImmutableArray<PendingJob>.Empty, null, ReadinessUnavailable.None, "");
        }

        [Fact]
        public void EndedReads_KeepExpiryBeforeWithdrawal_InEverySourceArm_AndReadNothing()
        {
            IReviewRead subject = Review();
            var item = ReviewRows.Item("cut-item");
            var failure = new PublicationFailure(PublicationFailureReason.SourcePayloadLost, Manifest, null,
                new PublishedFile("failure", 100, ReviewRows.Hex('a')), 2);
            using (var withdrawn = new CancellationTokenSource())
            {
                withdrawn.Cancel();
                foreach (bool lapsed in new[] { true, false })
                {
                    var cut = new MonotonicCut(_clock.GetTimestamp(), lapsed ? TimeSpan.Zero : TimeSpan.FromSeconds(30));
                    AssertNoRows(lapsed ? ReviewStatus.Expired : ReviewStatus.Cancelled,
                        subject.ReadReview(new ReadReviewRequest(Binding, ReviewRows.Filter(), 1, null, cut), withdrawn.Token));
                    Assert.Equal(lapsed ? SeriesReadStatus.Expired : SeriesReadStatus.Cancelled,
                        subject.ReadSeries(new ReadSeriesRequest(Binding, null, 0, 1, cut), withdrawn.Token).Status);
                    Assert.Equal(lapsed ? PayloadStatus.Expired : PayloadStatus.Cancelled,
                        subject.ReadEvidence(new ReviewEvidenceRequest(Binding, item, 0, 1, cut), withdrawn.Token).Status);
                    Assert.Equal(lapsed ? ReviewCoverageStatus.Expired : ReviewCoverageStatus.Cancelled,
                        subject.ReadCoverage(new ReadReviewCoverageRequest(Binding, Manifest, "foundation-f1", 0, 1, 4000000, cut), withdrawn.Token).Status);
                    Assert.Equal(lapsed ? ReviewFailureItemsStatus.Expired : ReviewFailureItemsStatus.Cancelled,
                        subject.ReadFailureItems(new ReadReviewFailureItemsRequest(Binding, failure, 0, 1, 4000000, cut), withdrawn.Token).Status);
                    Assert.Equal(lapsed ? ReviewItemUsesStatus.Expired : ReviewItemUsesStatus.Cancelled,
                        subject.ReadItemUses(new ReadReviewItemUsesRequest(Binding, new ReviewItemSource(Reference(Manifest)),
                            item, 0, 1, 4000000, cut), withdrawn.Token).Status);
                    Assert.Empty(_owners.Calls);
                }
            }
        }

        [Fact]
        public void OpenReview_EndedAdmissionReadsNothing_AndALateObservationCannotBecomeAFoundSummary()
        {
            ScriptLive();
            IReviewRead subject = Review();
            ReviewAnswer expired = subject.OpenReview(new OpenReviewRequest(Binding,
                new MonotonicCut(_clock.GetTimestamp(), TimeSpan.Zero)), CancellationToken.None);
            Assert.Equal(ReviewStatus.Expired, expired.Status); Assert.Null(expired.Live); Assert.Null(expired.Overview);
            Assert.Empty(_owners.Calls);
            using (var withdrawn = new CancellationTokenSource())
            {
                withdrawn.Cancel();
                Assert.Equal(ReviewStatus.Cancelled, subject.OpenReview(new OpenReviewRequest(Binding, Cut), withdrawn.Token).Status);
                Assert.Empty(_owners.Calls);
            }
            _owners.Derived = new Readiness(ReadinessKind.Unavailable, ImmutableArray<PendingWorkReason>.Empty,
                default(ImmutableArray<PendingJob>), null, ReadinessUnavailable.ReadFailed, "the observation's cut ended");
            _owners.OnRead = call => { if (call.Read == "readiness") _clock.Advance(TimeSpan.FromSeconds(31)); };
            ReviewAnswer late = subject.OpenReview(new OpenReviewRequest(Binding, Cut), CancellationToken.None);
            Assert.Equal(ReviewStatus.Expired, late.Status); Assert.Null(late.Live); Assert.Null(late.Overview);
            Assert.Equal(ReadinessKind.Unavailable, late.Readiness.Kind);
            Assert.Equal(new[] { "readiness" }, _owners.Calls);
            _owners.OnRead = null; _owners.Derived = Kind(ReadinessKind.Running);
            Assert.Equal(ReviewStatus.Found, subject.OpenReview(new OpenReviewRequest(Binding, Cut), CancellationToken.None).Status);
        }

        [Fact]
        public void ReadCoverage_KeepsQualifiedStringsNullsAndDigests_AndDistinguishesMissingFromEmpty()
        {
            ScriptPublished();
            ReviewHeader original = _owners.Foundation.Header;
            _owners.Coverage = ImmutableArray.Create("coverage-\u00E9", "", (string)null);
            _owners.Foundation = new FoundationAnswer(PublicationReadStatus.Found,
                new ReviewHeader(original.Publication, original.Content, original.Spine,
                    new PublishedReviewCounts(3, 2, 1, 1, 2, 3), null, null), null, PublicationReadIssue.None);
            IReviewRead subject = Review();
            ReviewCoveragePage first = subject.ReadCoverage(new ReadReviewCoverageRequest(Binding, Manifest, "foundation-f1",
                0, 1, 4000000, Cut), CancellationToken.None);
            Assert.Equal(ReviewCoverageStatus.Page, first.Status);
            Assert.Equal("coverage-\u00E9", Assert.Single(first.CoverageLimits));
            Assert.Equal(3, first.Total); Assert.Equal(1, first.NextIndex);
            ReviewCoveragePage last = subject.ReadCoverage(new ReadReviewCoverageRequest(Binding, Manifest, "foundation-f1",
                1, 2, 4000000, Cut), CancellationToken.None);
            Assert.Equal(new[] { "", null }, last.CoverageLimits.ToArray());
            Assert.Null(last.NextIndex); Assert.Equal(Manifest, last.SourceManifestDigest);
            Assert.Equal("foundation-f1", last.FoundationDigest);
            Assert.Equal(ReviewCoverageStatus.Refused, subject.ReadCoverage(new ReadReviewCoverageRequest(Binding,
                "foreign", "foundation-f1", 0, 1, 4000000, Cut), CancellationToken.None).Status);
            _owners.Coverage = default(ImmutableArray<string>);
            _owners.Foundation = new FoundationAnswer(PublicationReadStatus.Found,
                new ReviewHeader(original.Publication, original.Content, original.Spine,
                    new PublishedReviewCounts(3, 2, 1, 1, 2, null), null, null), null, PublicationReadIssue.None);
            ReviewCoveragePage missing = subject.ReadCoverage(new ReadReviewCoverageRequest(Binding, Manifest, "foundation-f1",
                0, 1, 4000000, Cut), CancellationToken.None);
            Assert.Equal(ReviewCoverageStatus.Missing, missing.Status); Assert.True(missing.CoverageLimits.IsDefault); Assert.Null(missing.Total);
            _owners.Coverage = ImmutableArray<string>.Empty;
            _owners.Foundation = new FoundationAnswer(PublicationReadStatus.Found,
                new ReviewHeader(original.Publication, original.Content, original.Spine,
                    new PublishedReviewCounts(3, 2, 1, 1, 2, 0), null, null), null, PublicationReadIssue.None);
            ReviewCoveragePage empty = subject.ReadCoverage(new ReadReviewCoverageRequest(Binding, Manifest, "foundation-f1",
                0, 1, 4000000, Cut), CancellationToken.None);
            Assert.Equal(ReviewCoverageStatus.Page, empty.Status); Assert.Empty(empty.CoverageLimits); Assert.Equal(0, empty.Total);
        }

        [Fact]
        public void ReadFailureItems_EchoesTheStoredParentAndUnknownCount_AndRejectsAChangedRecord()
        {
            var stored = new PublicationFailure(PublicationFailureReason.SourcePayloadLost, Manifest, null,
                new PublishedFile("failure", 317, ReviewRows.Hex('c')), 2);
            _owners.Publication = new PublicationAnswer(PublicationReadStatus.Failed, null, stored, null, PublicationReadIssue.None);
            EvidenceReference item = ReviewRows.Item("failure-item");
            _owners.FailureItems = ImmutableArray.Create(item, (EvidenceReference)null);
            var callerZero = new PublicationFailure(stored.Reason, stored.ManifestDigest, 0, stored.Record, stored.FormatVersion);
            IReviewRead subject = Review();
            ReviewFailureItemsPage first = subject.ReadFailureItems(new ReadReviewFailureItemsRequest(Binding,
                callerZero, 0, 1, 4000000, Cut), CancellationToken.None);
            Assert.Equal(ReviewFailureItemsStatus.Page, first.Status); Assert.Same(stored, first.Failure);
            Assert.Null(first.Total); Assert.Null(first.Failure.ItemCount); Assert.Same(item, Assert.Single(first.Items));
            Assert.Equal(1, first.NextIndex);
            ReviewFailureItemsPage last = subject.ReadFailureItems(new ReadReviewFailureItemsRequest(Binding,
                callerZero, 1, 1, 4000000, Cut), CancellationToken.None);
            Assert.Null(Assert.Single(last.Items)); Assert.Null(last.NextIndex); Assert.Null(last.Total);
            var changed = new PublicationFailure(stored.Reason, stored.ManifestDigest, null,
                new PublishedFile(stored.Record.RelativePath, stored.Record.Length + 1, stored.Record.Sha256), stored.FormatVersion);
            Assert.Equal(ReviewFailureItemsStatus.Refused, subject.ReadFailureItems(new ReadReviewFailureItemsRequest(Binding,
                changed, 0, 1, 4000000, Cut), CancellationToken.None).Status);
            _owners.FailureItems = default(ImmutableArray<EvidenceReference>);
            ReviewFailureItemsPage missing = subject.ReadFailureItems(new ReadReviewFailureItemsRequest(Binding,
                callerZero, 0, 1, 4000000, Cut), CancellationToken.None);
            Assert.Equal(ReviewFailureItemsStatus.Missing, missing.Status); Assert.True(missing.Items.IsDefault); Assert.Null(missing.Total);
        }

        [Fact]
        public void ReadItemUses_QualifiesActualPagesForAnUnknownSummary_WithoutRewritingItOrBorrowingAnotherParent()
        {
            ScriptPublished();
            IndexEntry entry = _items.Entry("unknown-parent", new[] { ReviewRows.Use(ItemRole.Diagnostic), ReviewRows.Use(ItemRole.VideoInput) });
            var unknown = new ItemUseSummary(entry.Item, ItemUseSetStanding.Unknown, null, null, null);
            _owners.Foundation = FoundationOf(Manifest, new IndexEntry(entry.Item, entry.Producer, entry.Occurrence, unknown, entry.Payload, entry.ReviewCopy));
            IReviewRead subject = Review();
            var source = new ReviewItemSource(Reference(Manifest));
            ReviewItemUsesPage first = subject.ReadItemUses(new ReadReviewItemUsesRequest(Binding, source,
                entry.Item, 0, 1, 4000000, Cut), CancellationToken.None);
            Assert.Equal(ReviewItemUsesStatus.Page, first.Status); Assert.Null(first.Total); Assert.Equal(1, first.NextIndex);
            Assert.Equal(ItemRole.Diagnostic, Assert.Single(first.ItemUses).Role);
            Assert.Same(_owners.Foundation.Header.Publication, first.Source.Publication);
            ReviewItemUsesPage last = subject.ReadItemUses(new ReadReviewItemUsesRequest(Binding, source,
                entry.Item, 1, 1, 4000000, Cut), CancellationToken.None);
            Assert.Equal(ReviewItemUsesStatus.Page, last.Status); Assert.Equal(2, last.Total); Assert.Null(last.NextIndex);
            Assert.Equal(ItemRole.VideoInput, Assert.Single(last.ItemUses).Role); Assert.Null(unknown.Count);
            Assert.Equal(ItemUseSetStanding.Unknown, unknown.Standing);
            var foreign = new EvidenceReference(entry.Item.ExecutionId, entry.Item.ItemId, entry.Item.InventoryRevision,
                "different-generation", entry.Item.Length, entry.Item.Sha256);
            Assert.Equal(ReviewItemUsesStatus.Absent, subject.ReadItemUses(new ReadReviewItemUsesRequest(Binding, source,
                foreign, 0, 1, 4000000, Cut), CancellationToken.None).Status);
        }

        [Fact]
        public void ReadItemUses_QualifiedRawMissingAndEmptyRemainDistinct_WithoutRewritingAnUnknownSummary()
        {
            foreach (bool published in new[] { true, false })
            {
                if (published) ScriptPublished(); else ScriptLive();
                IndexEntry missing = _items.Entry("missing-use-state", null);
                var unknown = new ItemUseSummary(missing.Item, ItemUseSetStanding.Unknown, null, null, null);
                missing = new IndexEntry(missing.Item, missing.Producer, missing.Occurrence,
                    unknown, missing.Payload, missing.ReviewCopy);
                IndexEntry empty = _items.Entry("empty-use-state", new ItemUse[0]);
                var unknownWithRows = new ItemUseSummary(empty.Item, ItemUseSetStanding.Unknown, null, null, null);
                empty = new IndexEntry(empty.Item, empty.Producer, empty.Occurrence, unknownWithRows, empty.Payload, empty.ReviewCopy);
                if (published) _owners.Foundation = FoundationOf(Manifest, missing, empty);
                else
                {
                    _owners.Evidence = EvidenceFound(2, 0, 0);
                    _owners.Items = ImmutableArray.Create(
                        new ItemSummary(missing.Item, missing.Producer, missing.Occurrence, unknown, false, false),
                        new ItemSummary(empty.Item, empty.Producer, empty.Occurrence, unknownWithRows, false, false));
                }
                IReviewRead subject = Review();
                ReviewItemSource source = published ? new ReviewItemSource(Reference(Manifest)) : new ReviewItemSource(_owners.Evidence.Page.Pin);
                ReviewItemUsesPage absent = subject.ReadItemUses(new ReadReviewItemUsesRequest(Binding, source,
                    missing.Item, 0, 1, 4000000, Cut), CancellationToken.None);
                Assert.Equal(ReviewItemUsesStatus.Missing, absent.Status); Assert.True(absent.ItemUses.IsDefault); Assert.Null(absent.Total);
                Assert.Same(missing.Item, absent.ParentItem);
                Assert.Equal(0, absent.FromIndex); Assert.Null(absent.NextIndex);
                if (published) Assert.Same(_owners.Foundation.Header.Publication, absent.Source.Publication);
                else Assert.Same(_owners.Evidence.Page.Pin, absent.Source.Inventory);
                ReviewItemUsesPage knownEmpty = subject.ReadItemUses(new ReadReviewItemUsesRequest(Binding, source,
                    empty.Item, 0, 1, 4000000, Cut), CancellationToken.None);
                Assert.Equal(ReviewItemUsesStatus.Page, knownEmpty.Status); Assert.False(knownEmpty.ItemUses.IsDefault);
                Assert.Empty(knownEmpty.ItemUses); Assert.Equal(0, knownEmpty.Total); Assert.Null(knownEmpty.NextIndex);
                Assert.Equal(ItemUseSetStanding.Unknown, unknown.Standing); Assert.Null(unknown.Count);
                Assert.Equal(ItemUseSetStanding.Unknown, unknownWithRows.Standing); Assert.Null(unknownWithRows.Count);
            }
        }

        [Fact]
        public void ReadItemUses_KeepsUnreadAndCapacityFailuresSeparateFromUnknown_ThenTheSameQualifiedEmptyBlockProgresses()
        {
            ScriptPublished();
            IndexEntry entry = _items.Entry("retry-empty-use-state", new ItemUse[0]);
            var original = new ItemUseSummary(entry.Item, ItemUseSetStanding.Unknown, null, null, null);
            _owners.Foundation = FoundationOf(Manifest, new IndexEntry(entry.Item, entry.Producer, entry.Occurrence,
                original, entry.Payload, entry.ReviewCopy));
            IReviewRead subject = Review();
            var request = new ReadReviewItemUsesRequest(Binding, new ReviewItemSource(Reference(Manifest)), entry.Item, 0, 1, 4000000, Cut);
            foreach (PublicationPageStatus failure in new[] { PublicationPageStatus.Unavailable, PublicationPageStatus.Incomplete, PublicationPageStatus.Refused })
            {
                int entered = 0;
                _owners.PublicationPageOverride = read =>
                {
                    if (read.List != PublishedReviewList.ItemUses) return null;
                    entered++;
                    return new PublicationPageAnswer(failure, null, null,
                        failure == PublicationPageStatus.Unavailable ? PublicationReadIssue.ReaderCapacity : PublicationReadIssue.None);
                };
                try
                {
                    Assert.Equal(ReviewItemUsesStatus.Unavailable, subject.ReadItemUses(request, CancellationToken.None).Status);
                    Assert.Equal(1, entered);
                }
                finally { _owners.PublicationPageOverride = null; }
                ReviewItemUsesPage healthy = subject.ReadItemUses(request, CancellationToken.None);
                Assert.Equal(ReviewItemUsesStatus.Page, healthy.Status); Assert.False(healthy.ItemUses.IsDefault);
                Assert.Empty(healthy.ItemUses); Assert.Equal(0, healthy.Total); Assert.Same(entry.Item, healthy.ParentItem);
                Assert.Equal(ItemUseSetStanding.Unknown, original.Standing); Assert.Null(original.Count);
            }
        }

        [Fact]
        public void ReadItemUses_LiveAsciiExecutionAliasKeepsTheOriginalParentPinAndUseOrder()
        {
            ScriptLive();
            ItemSummary original = _owners.Items[0];
            var uses = ImmutableArray.Create(ReviewRows.Use(ItemRole.Diagnostic), ReviewRows.Use(ItemRole.VideoInput, 1, "window-alias"));
            _items.Set(original.Item, uses);
            _owners.Items = _owners.Items.SetItem(0, new ItemSummary(original.Item, original.Producer, original.Occurrence,
                ReviewItemRows.Summary(original.Item, uses), false, false));
            InventoryReadPin pin = _owners.Evidence.Page.Pin;
            var alias = new EvidenceReference("EXEC-R7", original.Item.ItemId, original.Item.InventoryRevision,
                original.Item.Generation, original.Item.Length, original.Item.Sha256);
            var source = new ReviewItemSource(pin);
            MonotonicCut cut = Cut;
            IReviewRead subject = Review();

            ReviewItemUsesPage first = subject.ReadItemUses(new ReadReviewItemUsesRequest(Binding, source,
                alias, 0, 1, 4000000, cut), CancellationToken.None);
            Assert.Equal(ReviewItemUsesStatus.Page, first.Status);
            Assert.Same(original.Item, first.ParentItem); Assert.Same(pin, first.Source.Inventory);
            Assert.Equal(0, first.FromIndex); Assert.Equal(2, first.Total); Assert.Equal(1, first.NextIndex);
            Assert.Same(uses[0], Assert.Single(first.ItemUses));
            ReviewItemUsesPage last = subject.ReadItemUses(new ReadReviewItemUsesRequest(Binding, source,
                alias, 1, 1, 4000000, cut), CancellationToken.None);
            Assert.Equal(ReviewItemUsesStatus.Page, last.Status);
            Assert.Same(original.Item, last.ParentItem); Assert.Same(pin, last.Source.Inventory);
            Assert.Equal(1, last.FromIndex); Assert.Equal(2, last.Total); Assert.Null(last.NextIndex);
            Assert.Same(uses[1], Assert.Single(last.ItemUses));
            Assert.Equal(new[] { "evidence", "evidence", "evidence", "evidence" }, _owners.Calls);
            Assert.All(_owners.Seen, call => Assert.Equal(cut.EntryTimestamp, call.Cut.EntryTimestamp));
        }

        [Fact]
        public void ReadReview_DoesNotTurnALaterMissingUsePageIntoAKnownNegative_AndItsHealthyTwinFindsTheRole()
        {
            ScriptPublished();
            IndexEntry entry = _items.Entry("late-use", new[] { ReviewRows.Use(ItemRole.Diagnostic), ReviewRows.Use(ItemRole.VideoInput) });
            _owners.Foundation = FoundationOf(Manifest, new IndexEntry(entry.Item, entry.Producer, entry.Occurrence,
                new ItemUseSummary(entry.Item, ItemUseSetStanding.Unknown, null, null, null), entry.Payload, entry.ReviewCopy));
            _owners.PublicationPageOverride = request => request.List == PublishedReviewList.ItemUses && request.FromIndex == 1 ?
                new PublicationPageAnswer(PublicationPageStatus.Missing, null, null, PublicationReadIssue.None) : null;
            IReviewRead subject = Review();
            ReviewFilter filter = ReviewRows.Filter(roles: new[] { ItemRole.VideoInput });
            AssertNoRows(ReviewStatus.Unavailable, subject.ReadReview(Slice(filter, 10, null), CancellationToken.None));
            _owners.PublicationPageOverride = null;
            ReviewSlice healthy = subject.ReadReview(Slice(filter, 10, null), CancellationToken.None);
            Assert.Equal(ReviewStatus.Found, healthy.Status); Assert.Same(entry.Item, Assert.Single(healthy.Index).Item);
        }

        [Fact]
        public void ReadReview_AnUnavailableOldPrefixCannotBorrowCurrentData_WhileAFreshTraversalProgresses()
        {
            ScriptLive();
            ReviewFilter filter = ReviewRows.Filter();
            ReviewSlice first = Review().ReadReview(Slice(filter, 1, null), CancellationToken.None);
            Assert.NotNull(first.Continuation);
            ScriptLive(); _owners.ForgetCapturedPrefixes();
            IReviewRead subject = Review();
            AssertNoRows(ReviewStatus.Unavailable, subject.ReadReview(Slice(filter, 1, first.Continuation), CancellationToken.None));
            ReviewSlice fresh = subject.ReadReview(Slice(filter, 1, null), CancellationToken.None);
            Assert.Equal(ReviewStatus.Found, fresh.Status); Assert.Single(fresh.Timeline); Assert.NotNull(fresh.Continuation);
        }

        private ReadExecutionResult HistoryFound(int commands, int events)
        {
            var commandFacts = new CommandFact[commands];
            for (int i = 0; i < commands; i++) commandFacts[i] = ReviewRows.Command(i + 1, 10 * (i + 1)).Command;
            var eventFacts = new LifecycleFact[events];
            for (int i = 0; i < events; i++) eventFacts[i] = ReviewRows.Fact("life-" + i, 10 * i + 5);
            var terminal = new TerminalSnapshot("terminal-r", TerminalOutcome.Failed, 3, 40, ReviewRows.At(900), new TerminalBasis(BasisKind.Lifecycle, "life-0"));
            _owners.Commands = ImmutableArray.Create(commandFacts); _owners.Events = ImmutableArray.Create(eventFacts);
            long version = ++_version;
            return new ReadExecutionResult(new ExecutionReadPage(new ExecutionHistoryPin(Binding, version, 1000 + version,
                version.ToString("x64", System.Globalization.CultureInfo.InvariantCulture)), ExecutionReadSelection.ForSummary(),
                new ExecutionSummary(null, terminal, null, commands, commands, events, null, false)));
        }

        // [Constraint] the source is gone: the record contract answers a missing expected record Unavailable (Absent means
        //   no activation was frozen yet).
        private static ReadExecutionResult HistoryGone()
        {
            return new ReadExecutionResult(ReadExecutionStatus.Unavailable, ReadUnavailableReason.ExpectedRecordMissing, RefusalExplanation.None);
        }

        private static ReadExecutionResult HistoryRead(ReadExecutionStatus status)
        {
            return new ReadExecutionResult(status, ReadUnavailableReason.None, RefusalExplanation.None);
        }

        private EvidenceAnswer EvidenceFound(int items, int jobs, int gaps)
        {
            var itemSummaries = new ItemSummary[items];
            for (int i = 0; i < items; i++)
            {
                IndexEntry entry = _items.Entry("item-" + i, new[] { ReviewRows.Use(ItemRole.AdmittedStill, 1) });
                itemSummaries[i] = new ItemSummary(entry.Item, entry.Producer, entry.Occurrence, entry.UseSummary, false, false);
            }
            var jobSummaries = new JobSummary[jobs];
            for (int i = 0; i < jobs; i++)
            {
                SealedJob job = ReviewRows.Job("job-" + i, "trigger-" + i, null, ReviewRows.Item("item-0"));
                jobSummaries[i] = new JobSummary(job.Job, job.Producer, job.TriggerClass, JobDisposition.Pending, PendingReason.CpuBusy, null, null, job.Windows, null, new AttemptSummary(0, 0, 0, null, null));
            }
            var gapList = new EvidenceGap[gaps];
            for (int i = 0; i < gaps; i++) gapList[i] = ReviewRows.Gap("gap-" + i);
            _owners.Items = ImmutableArray.Create(itemSummaries); _owners.Jobs = ImmutableArray.Create(jobSummaries); _owners.Gaps = ImmutableArray.Create(gapList);
            long version = ++_version;
            var pin = new InventoryReadPin(Binding, version, 2000 + version, version.ToString("x64", System.Globalization.CultureInfo.InvariantCulture));
            return new EvidenceAnswer(EvidenceReadStatus.Ready, new EvidenceReadPage(pin, EvidenceReadSelection.ForSummary(),
                new EvidenceSummary(EvidenceStage.HandoffBound, null, null, null, Completeness.Unknown,
                    new EvidenceReadCounts(0, items, gaps, jobs, jobs, 0))), null, null, SourceReadIssue.None);
        }

        private static EvidenceAnswer EvidenceRead(EvidenceReadStatus status)
        {
            return new EvidenceAnswer(status, null, null, null, SourceReadIssue.None);
        }

        private static PublicationAnswer Published()
        {
            return new PublicationAnswer(PublicationReadStatus.Found, Reference(Manifest), null, null, PublicationReadIssue.None);
        }

        private static PublicationAnswer PublicationRead(PublicationReadStatus status)
        {
            return new PublicationAnswer(status, null, null, null, PublicationReadIssue.None);
        }

        private static PublicationRef Reference(string manifest)
        { return new PublicationRef(ReviewRows.ExecutionId, "ns-r", manifest,
            new PublishedFile("foundation", 900, "foundation-f1"), 1, 4); }

        private static readonly SampleSeriesReference SealedSeries = new SampleSeriesReference(60, ReviewRows.Hex('6'), 30);

        private FoundationAnswer FoundationOf(string manifest, params IndexEntry[] index)
        {
            return FoundationOf(SealedSeries, manifest, index);
        }

        private FoundationAnswer FoundationOf(SampleSeriesReference series, string manifest, params IndexEntry[] index)
        {
            var spine = new ExecutionSpine(ReviewRows.ExecutionId, null, null, series, null, Completeness.Complete);
            _owners.Timeline = ImmutableArray.Create(ReviewRows.Command(1, 10), ReviewRows.Command(2, 20), ReviewRows.Lifecycle("life-1", 15, 1));
            _owners.Index = ImmutableArray.Create(index);
            _owners.PublishedJobs = ImmutableArray.Create(ReviewRows.Job("job-1", "trigger-1", null, ReviewRows.Item("item-a")));
            _owners.Triggers = ImmutableArray.Create(ReviewRows.Trigger("trigger-1", 1, 400, null, "job-1"));
            _owners.PublishedGaps = ImmutableArray.Create(ReviewRows.Gap("gap-1"), ReviewRows.Gap("gap-2"));
            return new FoundationAnswer(PublicationReadStatus.Found,
                new ReviewHeader(Reference(manifest), ContentKind.FailureOrInterruption, spine,
                    new PublishedReviewCounts(3, index.Length, 1, 1, 2, 0), null, null), null, PublicationReadIssue.None);
        }

        private IndexEntry Sealed(string itemId, SealedPayload payload, bool reviewCopy)
        {
            IndexEntry entry = _items.Entry(itemId, new[] { ReviewRows.Use(ItemRole.AdmittedStill, 1) }, "producer-frames", null, 200, ReviewRows.Domain, payload);
            return new IndexEntry(entry.Item, entry.Producer, entry.Occurrence, entry.UseSummary, payload, reviewCopy);
        }

        private void ScriptPublished()
        {
            _owners.History = HistoryGone();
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

        private ReadReviewRequest Slice(ReviewFilter filter, int maxItems, string continuation)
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
            Assert.Same(_owners.Foundation.Header.Spine, answer.Overview.Spine);
            Assert.Equal(Manifest, answer.Overview.SourceManifestDigest);
            Assert.Equal("foundation-f1", answer.Overview.FoundationDigest);
            ReviewCounts counts = answer.Overview.Counts;
            Assert.Equal(new long?[] { 3, 2, 1, 1, 2 }, new[] { counts.Timeline, counts.Index, counts.Jobs, counts.Triggers, counts.Gaps });
        }

        [Fact]
        public void OpenReview_ServesNoOverview_WhenTheFoundationIsNotBoundToThePublicationOrIsUnread()
        {
            ScriptPublished();
            _owners.Foundation = FoundationOf("manifest-other", Sealed("item-a", SealedPayload.Present, true));
            ReviewAnswer unbound = Review().OpenReview(new OpenReviewRequest(Binding, Cut), CancellationToken.None);
            _owners.Foundation = new FoundationAnswer(PublicationReadStatus.Expired, null, null, PublicationReadIssue.None);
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
            Assert.Same(_owners.History.Page.Summary.Terminal, answer.Live.Terminal);
            Assert.Equal(Completeness.Unknown, answer.Live.Completeness);
            ReviewCounts counts = answer.Live.Counts;
            Assert.Equal(new long?[] { 3, 3, 1, 0, 2 }, new[] { counts.Timeline, counts.Index, counts.Jobs, counts.Triggers, counts.Gaps });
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
            _owners.History = HistoryRead(ReadExecutionStatus.ExecutionAbsent);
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
        //   malformed one is Refused; one of another source (a live continuation, now published, or another manifest)
        //   is Refused as well, never Found with no rows and no continuation, which would look like the end of the
        //   selection.
        [Fact]
        public void ReadReview_RefusesAContinuationOfAnotherFilterSourceOrMalformed_AndResumesItsOwn()
        {
            ScriptPublished();
            ReviewFilter filter = ReviewRows.Filter(1, 2);
            ReviewSlice first = Review().ReadReview(Slice(filter, 1, null), CancellationToken.None);
            Assert.NotNull(first.Continuation);

            AssertNoRows(ReviewStatus.Refused, Review().ReadReview(Slice(ReviewRows.Filter(1, 3), 1, first.Continuation), CancellationToken.None));
            AssertNoRows(ReviewStatus.Refused, Review().ReadReview(Slice(filter, 1, "rr1|nonsense"), CancellationToken.None));
            ScriptLive();
            string liveToken = Review().ReadReview(Slice(filter, 1, null), CancellationToken.None).Continuation;
            ScriptPublished();
            AssertNoRows(ReviewStatus.Refused, Review().ReadReview(Slice(filter, 1, liveToken), CancellationToken.None));
            string sourceKey = ReviewContinuation.Parse(first.Continuation, Binding).Resume.Source;
            string otherManifest = first.Continuation.Replace(sourceKey, ReviewContinuation.PublicationKey(Reference("manifest-other")));
            AssertNoRows(ReviewStatus.Refused, Review().ReadReview(Slice(filter, 1, otherManifest), CancellationToken.None));
            Assert.Equal(1, Review().ReadReview(Slice(filter, 1, first.Continuation), CancellationToken.None).Timeline.Length);
        }

        // [Constraint] before publication: a continuation of the published source (the traversal crossed the seal the
        //   other way) is Refused, and a live continuation of one execution is never resumed inside another execution
        //   or activation, which would silently skip that one's earlier rows; the same execution resumes.
        [Fact]
        public void ReadReview_RefusesAPublishedContinuationAndAnotherExecutionsLiveOne_AndResumesItsOwn_BeforePublication()
        {
            ScriptLive();
            ReviewFilter filter = ReviewRows.Filter();
            ReviewSlice first = Review().ReadReview(Slice(filter, 1, null), CancellationToken.None);
            Assert.NotNull(first.Continuation);
            ScriptPublished();
            string publishedToken = Review().ReadReview(Slice(filter, 1, null), CancellationToken.None).Continuation;
            ScriptLive();
            var otherExecution = new ExecutionBinding(Binding.Root, "exec-other", Binding.ActivationId);
            var otherActivation = new ExecutionBinding(Binding.Root, Binding.ExecutionId, "act-other");

            AssertNoRows(ReviewStatus.Refused, Review().ReadReview(Slice(filter, 1, publishedToken), CancellationToken.None));
            AssertNoRows(ReviewStatus.Refused, Review().ReadReview(new ReadReviewRequest(otherExecution, filter, 1, first.Continuation, Cut), CancellationToken.None));
            AssertNoRows(ReviewStatus.Refused, Review().ReadReview(new ReadReviewRequest(otherActivation, filter, 1, first.Continuation, Cut), CancellationToken.None));
            ReviewSlice second = Review().ReadReview(Slice(filter, 1, first.Continuation), CancellationToken.None);
            Assert.Equal(ReviewStatus.Found, second.Status);
            Assert.Single(second.Timeline);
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
            _owners.History = HistoryRead(ReadExecutionStatus.ExecutionAbsent);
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
            _owners.Publication = PublicationRead(PublicationReadStatus.Absent);

            SeriesAnswer answer = Review().ReadSeries(new ReadSeriesRequest(Binding, null, 0, 50, Cut), CancellationToken.None);

            Assert.Same(_owners.InventorySeries, answer);
            Assert.Null(_owners.InventorySeriesRequest.Expected);
            Assert.Equal(new[] { "publication", "series" }, _owners.Calls);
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
            _owners.Publication = PublicationRead(PublicationReadStatus.Absent);
            foreach (RetainedDataUnavailableReason reason in new[] { RetainedDataUnavailableReason.ExpectedDataMissing, RetainedDataUnavailableReason.ReaderCapacity })
            {
                _owners.InventorySeries = SeriesOf(SeriesReadStatus.Unavailable, reason);
                SeriesAnswer answer = Review().ReadSeries(new ReadSeriesRequest(Binding, SealedSeries, 0, 10, Cut), CancellationToken.None);
                Assert.Same(_owners.InventorySeries, answer);
                Assert.Equal(reason, answer.Unavailable);
            }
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
            _owners.Publication = PublicationRead(PublicationReadStatus.Absent);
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

        private static readonly PublicationReadStatus[] UnsettledReads = { PublicationReadStatus.Unavailable, PublicationReadStatus.Expired, PublicationReadStatus.Cancelled };
        private static readonly ReviewStatus[] UnsettledReviews = { ReviewStatus.Unavailable, ReviewStatus.Expired, ReviewStatus.Cancelled };
        private static readonly PayloadStatus[] UnsettledPayloads = { PayloadStatus.Unavailable, PayloadStatus.Expired, PayloadStatus.Cancelled };
        private static readonly SeriesReadStatus[] UnsettledSeries = { SeriesReadStatus.Unavailable, SeriesReadStatus.Expired, SeriesReadStatus.Cancelled };

        // [Constraint] M1: a publication read that is Unavailable, Expired, Cancelled or unanswered is answered as
        //   read; it is never "not published", so the live reads are not served in its place (their history and
        //   inventory are readable here and would answer Found).
        [Fact]
        public void OpenReviewAndReadReview_AnswerAnUnreadablePublicationAsRead_WithoutFallingToTheLiveReads()
        {
            ScriptLive();
            for (int i = 0; i < UnsettledReads.Length; i++)
            {
                _owners.Publication = PublicationRead(UnsettledReads[i]);
                ReviewAnswer open = Review().OpenReview(new OpenReviewRequest(Binding, Cut), CancellationToken.None);
                int before = _owners.Calls.Length;
                ReviewSlice slice = Review().ReadReview(Slice(ReviewRows.Filter(), 10, null), CancellationToken.None);

                Assert.True(UnsettledReviews[i] == open.Status, UnsettledReads[i] + ": open " + open.Status);
                Assert.Null(open.Live);
                Assert.Null(open.Overview);
                Assert.False(open.Final);
                AssertNoRows(UnsettledReviews[i], slice);
                Assert.Equal(new[] { "publication" }, _owners.Calls.Skip(before).ToArray());
            }
            _owners.Silence("publication");
            _owners.Silence("readiness");
            ReviewAnswer unanswered = Review().OpenReview(new OpenReviewRequest(Binding, Cut), CancellationToken.None);
            AssertNoRows(ReviewStatus.Unavailable, Review().ReadReview(Slice(ReviewRows.Filter(), 10, null), CancellationToken.None));
            Assert.Equal(ReviewStatus.Unavailable, unanswered.Status);
            Assert.Null(unanswered.Live);
            Assert.Equal(ReadinessKind.Unavailable, unanswered.Readiness.Kind);
        }

        // [Constraint] M1 control: only Absent, Failed and Incomplete are a settled "not published", and the source is
        //   then served as before.
        [Fact]
        public void OpenReviewReadReviewAndReadEvidence_ServeTheSource_WhenThePublicationIsAbsentFailedOrIncomplete()
        {
            ScriptLive();
            EvidenceReference item = ReviewRows.Item("item-a");
            PublicationReadStatus[] settled = { PublicationReadStatus.Absent, PublicationReadStatus.Failed, PublicationReadStatus.Incomplete };
            foreach (PublicationReadStatus status in settled)
            {
                _owners.Publication = PublicationRead(status);
                ReviewAnswer open = Review().OpenReview(new OpenReviewRequest(Binding, Cut), CancellationToken.None);
                ReviewSlice slice = Review().ReadReview(Slice(ReviewRows.Filter(), 10, null), CancellationToken.None);
                _owners.InventoryPayload = PayloadOf(PayloadStatus.Bytes, item);
                ReviewEvidenceAnswer bytes = ReadPayload(item);
                _owners.InventoryPayload = PayloadOf(PayloadStatus.Missing, item);
                ReviewEvidenceAnswer missing = ReadPayload(item);

                Assert.True(ReviewStatus.Found == open.Status && open.Live != null, status + ": open " + open.Status);
                Assert.True(ReviewStatus.Found == slice.Status && slice.Timeline.Length == 3, status + ": slice " + slice.Status);
                Assert.Equal(PayloadStatus.Bytes, bytes.Status);
                Assert.True(PayloadStatus.Missing == missing.Status, status + ": " + missing.Status);
            }
        }

        // [Constraint] M1: an unreadable publication never turns the inventory's Missing into the answer for a payload
        //   (the bundle may hold the verified copy), and no inventory byte is served without the seal being read.
        [Fact]
        public void ReadEvidence_AnswersAnUnreadablePublicationAsRead_NeverTheInventorysMissingOrItsBytes()
        {
            ScriptPublished();
            EvidenceReference item = ReviewRows.Item("item-a");
            PayloadStatus[] inventory = { PayloadStatus.Missing, PayloadStatus.Bytes };
            foreach (PayloadStatus held in inventory)
            {
                _owners.InventoryPayload = PayloadOf(held, item);
                for (int i = 0; i < UnsettledReads.Length; i++)
                {
                    _owners.Publication = PublicationRead(UnsettledReads[i]);
                    ReviewEvidenceAnswer answer = ReadPayload(item);
                    Assert.True(UnsettledPayloads[i] == answer.Status, held + ", publication " + UnsettledReads[i] + ": " + answer.Status);
                    Assert.Empty(answer.Bytes);
                }
            }
            _owners.InventoryPayload = PayloadOf(PayloadStatus.Missing, item);
            _owners.Silence("publication");
            ReviewEvidenceAnswer unanswered = ReadPayload(item);
            Assert.Equal(PayloadStatus.Unavailable, unanswered.Status);
            Assert.Equal(RetainedDataUnavailableReason.Storage, unanswered.Unavailable);
        }

        [Fact]
        public void ReadEvidence_KeepsTheInventorysUnavailableReason_WhenThePublicationIsUnreadable()
        {
            ScriptPublished();
            EvidenceReference item = ReviewRows.Item("item-a");
            _owners.Publication = PublicationRead(PublicationReadStatus.Unavailable);
            foreach (RetainedDataUnavailableReason reason in new[] { RetainedDataUnavailableReason.ExpectedDataMissing, RetainedDataUnavailableReason.ReaderCapacity })
            {
                _owners.InventoryPayload = PayloadOf(PayloadStatus.Unavailable, item, reason);
                ReviewEvidenceAnswer answer = ReadPayload(item);
                Assert.Equal(PayloadStatus.Unavailable, answer.Status);
                Assert.Equal(reason, answer.Unavailable);
            }
        }

        // [Constraint] M1: a published execution whose foundation cannot be read or is not bound to the publication is
        //   answered as read, not as the inventory's Missing; so is a bundle copy that was not answered.
        [Fact]
        public void ReadEvidenceAndReadSeries_AnswerAnUnreadFoundationOrBundleAsRead_NeverTheInventorysMissing()
        {
            ScriptPublished();
            EvidenceReference copied = ReviewRows.Item("copied");
            _owners.InventoryPayload = PayloadOf(PayloadStatus.Missing, copied);
            _owners.InventorySeries = SeriesOf(SeriesReadStatus.Missing);
            int[] kinds = { 0, 1, 2, 0 };
            FoundationAnswer[] unread =
            {
                new FoundationAnswer(PublicationReadStatus.Unavailable, null, null, PublicationReadIssue.None),
                new FoundationAnswer(PublicationReadStatus.Expired, null, null, PublicationReadIssue.None),
                new FoundationAnswer(PublicationReadStatus.Cancelled, null, null, PublicationReadIssue.None),
                FoundationOf("manifest-other", Sealed("copied", SealedPayload.Present, true)),
            };
            for (int i = 0; i < unread.Length; i++)
            {
                _owners.Foundation = unread[i];
                int kind = kinds[i];
                ReviewEvidenceAnswer payload = ReadPayload(copied);
                SeriesAnswer series = Review().ReadSeries(new ReadSeriesRequest(Binding, null, 0, 10, Cut), CancellationToken.None);
                Assert.True(UnsettledPayloads[kind] == payload.Status, "foundation " + i + ": payload " + payload.Status);
                Assert.True(UnsettledSeries[kind] == series.Status, "foundation " + i + ": series " + series.Status);
            }

            _owners.Foundation = FoundationOf(Manifest, Sealed("copied", SealedPayload.Present, true));
            _owners.Silence("published-payload");
            _owners.Silence("published-series");
            ReviewEvidenceAnswer noCopy = ReadPayload(copied);
            SeriesAnswer noSeries = Review().ReadSeries(new ReadSeriesRequest(Binding, SealedSeries, 0, 10, Cut), CancellationToken.None);
            Assert.Equal(PayloadStatus.Unavailable, noCopy.Status);
            Assert.Equal(RetainedDataUnavailableReason.Storage, noCopy.Unavailable);
            Assert.Equal(SeriesReadStatus.Unavailable, noSeries.Status);
            Assert.Equal(RetainedDataUnavailableReason.Storage, noSeries.Unavailable);
        }

        // [Constraint] M1: an unreadable publication never turns the inventory's Missing into the series answer, for a
        //   read that names the series and for one that does not.
        [Fact]
        public void ReadSeries_AnswersAnUnreadablePublicationAsRead_NeverTheInventorysMissing()
        {
            _owners.InventorySeries = SeriesOf(SeriesReadStatus.Missing);
            SampleSeriesReference[] named = { null, SealedSeries };
            foreach (SampleSeriesReference expected in named)
            {
                for (int i = 0; i < UnsettledReads.Length; i++)
                {
                    _owners.Publication = PublicationRead(UnsettledReads[i]);
                    SeriesAnswer answer = Review().ReadSeries(new ReadSeriesRequest(Binding, expected, 0, 10, Cut), CancellationToken.None);
                    Assert.True(UnsettledSeries[i] == answer.Status, (expected == null ? "unpinned" : "pinned") + ", publication " + UnsettledReads[i] + ": " + answer.Status);
                    Assert.Empty(answer.Samples);
                }
            }
            _owners.Silence("publication");
            Assert.Equal(SeriesReadStatus.Unavailable, Review().ReadSeries(new ReadSeriesRequest(Binding, SealedSeries, 0, 10, Cut), CancellationToken.None).Status);
            Assert.Equal(SeriesReadStatus.Unavailable, Review().ReadSeries(new ReadSeriesRequest(Binding, null, 0, 10, Cut), CancellationToken.None).Status);
        }

        // [Constraint] L3: for a published execution the sealed entry is checked before the inventory's bytes are
        //   served: a sealed Unavailable entry stays Unavailable and a sealed Retired entry stays Retired, the bundle
        //   is not read for them, and an entry that is sealed Present (or not listed) is served digest-checked.
        [Fact]
        public void ReadEvidence_ChecksTheSealBeforeServingTheInventorysBytes_ForAPublishedExecution()
        {
            ScriptPublished();
            _owners.Foundation = FoundationOf(Manifest, Sealed("lost", SealedPayload.Unavailable, true), Sealed("retired", SealedPayload.Retired, false), Sealed("held", SealedPayload.Present, true));
            _owners.InventoryPayload = PayloadOf(PayloadStatus.Bytes, ReviewRows.Item("held"));

            ReviewEvidenceAnswer lost = ReadPayload(ReviewRows.Item("lost"));
            ReviewEvidenceAnswer retired = ReadPayload(ReviewRows.Item("retired"));
            ReviewEvidenceAnswer held = ReadPayload(ReviewRows.Item("held"));
            ReviewEvidenceAnswer unlisted = ReadPayload(ReviewRows.Item("unlisted"));

            Assert.Equal(PayloadStatus.Unavailable, lost.Status);
            Assert.Equal(RetainedDataUnavailableReason.ExpectedDataMissing, lost.Unavailable);
            Assert.Empty(lost.Bytes);
            Assert.Equal(PayloadStatus.Retired, retired.Status);
            Assert.Empty(retired.Bytes);
            Assert.Equal(PayloadStatus.Bytes, held.Status);
            Assert.Equal(new byte[] { 1, 2, 3 }, held.Bytes);
            Assert.Equal(PayloadStatus.Bytes, unlisted.Status);
            Assert.DoesNotContain("published-payload", _owners.Calls);
        }

        // [Constraint] L4: a series read that names no series is pinned to the sealed series of a published execution,
        //   so the live series is never returned unchecked; a spine that holds none answers Missing without reading
        //   either series.
        [Fact]
        public void ReadSeries_PinsAnUnpinnedRead_ToTheSealedSeries_AndAnswersMissingWhenTheSealHoldsNone()
        {
            ScriptPublished();
            _owners.InventorySeries = SeriesOf(SeriesReadStatus.Read);

            SeriesAnswer pinned = Review().ReadSeries(new ReadSeriesRequest(Binding, null, 5, 10, Cut), CancellationToken.None);

            Assert.Same(_owners.InventorySeries, pinned);
            Assert.Same(SealedSeries, _owners.InventorySeriesRequest.Expected);
            Assert.Equal(5, _owners.InventorySeriesRequest.FromIndex);
            Assert.Equal(10, _owners.InventorySeriesRequest.MaxItems);

            var sealedWithoutSeries = new ScriptedReviewOwners(_items) { Publication = Published(), Foundation = FoundationOf((SampleSeriesReference)null, Manifest) };
            SeriesAnswer none = UnitFactory.Create(sealedWithoutSeries, sealedWithoutSeries, sealedWithoutSeries, sealedWithoutSeries,
                _clock, Limits).ReadSeries(new ReadSeriesRequest(Binding, null, 0, 10, Cut), CancellationToken.None);
            Assert.Equal(SeriesReadStatus.Missing, none.Status);
            Assert.Equal(new[] { "publication", "foundation" }, sealedWithoutSeries.Calls);
        }

        private MonotonicCut OwnCut { get { return new MonotonicCut(_clock.GetTimestamp(), TimeSpan.FromSeconds(7)); } }

        // [Constraint] L2: every owner read an operation makes carries the request's own cut and the caller's
        //   cancellation token, never a default or None; each named read was in fact made.
        private void AssertForwarded(CancellationToken token, params string[] reads)
        {
            foreach (string read in reads) Assert.Contains(read, _owners.Calls);
            foreach (SeenCall call in _owners.Seen)
            {
                if (call.Read == "derive") continue;
                Assert.True(OwnCut.EntryTimestamp == call.Cut.EntryTimestamp && OwnCut.Bound == call.Cut.Bound, call.Read + " got another cut");
                Assert.True(token == call.Token, call.Read + " got another cancellation token");
            }
        }

        [Fact]
        public void OpenReview_ForwardsItsCutAndCancellation_ToEveryRead()
        {
            using (var source = new CancellationTokenSource())
            {
                ScriptPublished();
                Review().OpenReview(new OpenReviewRequest(Binding, OwnCut), source.Token);
                AssertForwarded(source.Token, "readiness", "foundation");
                ScriptLive();
                Review().OpenReview(new OpenReviewRequest(Binding, OwnCut), source.Token);
                AssertForwarded(source.Token, "readiness");
            }
        }

        [Fact]
        public void ReadReview_ForwardsItsCutAndCancellation_ToEveryRead()
        {
            using (var source = new CancellationTokenSource())
            {
                ScriptPublished();
                Review().ReadReview(new ReadReviewRequest(Binding, ReviewRows.Filter(), 10, null, OwnCut), source.Token);
                AssertForwarded(source.Token, "publication", "foundation");
                ScriptLive();
                Review().ReadReview(new ReadReviewRequest(Binding, ReviewRows.Filter(), 10, null, OwnCut), source.Token);
                AssertForwarded(source.Token, "history", "evidence");
            }
        }

        [Fact]
        public void ReadSeries_ForwardsItsCutAndCancellation_ToEveryRead()
        {
            using (var source = new CancellationTokenSource())
            {
                ScriptPublished();
                _owners.InventorySeries = SeriesOf(SeriesReadStatus.Missing);
                _owners.PublishedSeries = SeriesOf(SeriesReadStatus.Read);
                Review().ReadSeries(new ReadSeriesRequest(Binding, null, 0, 10, OwnCut), source.Token);
                Review().ReadSeries(new ReadSeriesRequest(Binding, SealedSeries, 0, 10, OwnCut), source.Token);
                AssertForwarded(source.Token, "publication", "foundation", "series", "published-series");
                Assert.Equal(OwnCut.EntryTimestamp, _owners.InventorySeriesRequest.Cut.EntryTimestamp);
                Assert.Equal(OwnCut.EntryTimestamp, _owners.PublishedSeriesRequest.Cut.EntryTimestamp);
            }
        }

        [Fact]
        public void ReadEvidence_ForwardsItsCutAndCancellation_ToEveryRead()
        {
            using (var source = new CancellationTokenSource())
            {
                ScriptPublished();
                EvidenceReference copied = ReviewRows.Item("copied");
                _owners.Foundation = FoundationOf(Manifest, Sealed("copied", SealedPayload.Present, true));
                _owners.InventoryPayload = PayloadOf(PayloadStatus.Missing, copied);
                _owners.PublishedPayload = PayloadOf(PayloadStatus.Bytes, copied);
                Review().ReadEvidence(new ReviewEvidenceRequest(Binding, copied, 0, 4096, OwnCut), source.Token);
                AssertForwarded(source.Token, "payload", "publication", "foundation", "published-payload");
                Assert.Equal(OwnCut.EntryTimestamp, _owners.PublishedPayloadRequest.Cut.EntryTimestamp);
            }
        }

        [Fact]
        public void UnitFactoryCreate_BuildsANewWorkingRetrievalOnEachCall()
        {
            ScriptLive();
            IReviewRead first = UnitFactory.Create(_owners, _owners, _owners, _owners, _clock, Limits);
            IReviewRead second = UnitFactory.Create(_owners, _owners, _owners, _owners, _clock, Limits);

            Assert.NotSame(first, second);
            Assert.Equal(ReviewStatus.Found, first.OpenReview(new OpenReviewRequest(Binding, Cut), CancellationToken.None).Status);
        }
    }
}
