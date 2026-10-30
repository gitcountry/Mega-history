// ◆ Protocol assertions over its real bounded store and explicit source-page scripts, including healthy retry.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles.Copies_SealedSource;
using TimelineOrderKey = Mega.TestExecutionReview.Publishes_SealedReviewBundles.Derives_ReviewFoundation.TimelineOrderKey;
using Xunit;
namespace Mega.Tests.TestExecutionReview.Publishes_SealedReviewBundles.Copies_SealedSource
{
    public sealed class Copies_SealedSourceUnitTest
    {
        [Fact]
        public void Construct_CallsNoCollaborator()
        { using (var s = new SourceCopy()) { Assert.Empty(s.Evidence.Calls); Assert.Empty(s.Store.Calls); Assert.Equal(0, s.Projection.Calls); Assert.Empty(s.Tail.Begun); } }

        [Fact]
        public void PublishReview_KeepsTheOriginalQueryStart_WhenTimelinePagesAdvance_AndQualifiedReadbackIsComplete()
        { PublishWithBoundSourceCourses(1); }

        [Fact]
        public void PublishReview_KeepsTheOriginalQueryStart_WhenParentAndUsePagesAdvance_AndQualifiedReadbackIsComplete()
        { PublishWithBoundSourceCourses(2); }

        [Fact]
        public void PublishReview_RejectsALaterEntryPageOrdinal_ReleasesItsNewestCursor_AndHealthyRetryPublishes()
        { RejectLaterPageOrdinal(SealedSourceList.Entries); }

        [Fact]
        public void PublishReview_RejectsALaterUsePageOrdinal_ReleasesItsNewestCursor_AndHealthyRetryPublishes()
        { RejectLaterPageOrdinal(SealedSourceList.ItemUses); }

        private static void RejectLaterPageOrdinal(SealedSourceList wanted)
        {
            using (var s = new SourceCopy())
            {
                bool failed = true, changed = false;
                SourceReadCursor newest = null;
                var replacements = new Dictionary<string, SourceReadCursor>();
                Func<ReadSourcePageRequest, SourcePageAnswer> serve = s.Evidence.OnReadSourcePage;
                Action<SourceReadCursor> release = s.Evidence.OnReleaseSourceRead;
                if (wanted == SealedSourceList.ItemUses)
                {
                    s.ItemUses = s.ItemUses.Add(new ItemUse(ItemRole.Diagnostic, Mega.TestExecutionEvidence.Resolves_EvidenceSettings.EvidenceRequirement.Optional, null, "", null))
                        .Add(new ItemUse(ItemRole.Lifecycle, Mega.TestExecutionEvidence.Resolves_EvidenceSettings.EvidenceRequirement.Required, null, "", null));
                    s.Index = s.Index.Select(entry => new IndexEntry(entry.Item, entry.Producer, entry.Occurrence,
                        new ItemUseSummary(entry.Item, ItemUseSetStanding.Present, s.ItemUses.Length, true, false), entry.Payload, entry.ReviewCopy)).ToImmutableArray();
                }
                var copy = s.NewCopy(s.Store);
                try
                {
                    // [Constraint] this producer-fault script preserves the immutable query and row bytes. On its
                    //   second More page only the reply ordinal is wrong; a replacement token still owns that course.
                    //   A caller that ignores the ordinal can finish, so a later stale-token answer cannot mask it.
                    s.Evidence.OnReadSourcePage = query =>
                    {
                        SourceReadCursor original;
                        ReadSourcePageRequest delivered = query;
                        if (query.Continuation != null && replacements.TryGetValue(query.Continuation.Token, out original))
                            delivered = query.List == SealedSourceList.ItemUses
                                ? new ReadSourcePageRequest(query.Source, query.ParentItem, query.FromIndex, query.PageBudget, query.WorkBudget, original, query.Cut)
                                : new ReadSourcePageRequest(query.Source, query.List, query.FromIndex, query.PageBudget, query.WorkBudget, original, query.Cut);
                        SourcePageAnswer answer = serve(delivered);
                        SealedSourcePage page = answer.Page;
                        if (!changed && query.List == wanted && query.Continuation != null && page != null && page.End == SourcePageEnd.More)
                        {
                            changed = true;
                            newest = new SourceReadCursor("replacement-" + Guid.NewGuid().ToString("N"));
                            replacements.Add(newest.Token, page.Continuation);
                            SealedSourcePage malformed = wanted == SealedSourceList.ItemUses
                                ? new SealedSourcePage(page.Source, page.ParentItem, page.FromIndex + 1, page.ItemUses, page.End, newest)
                                : new SealedSourcePage(page.Source, page.FromIndex + 1, page.Entries, page.End, newest);
                            return new SourcePageAnswer(SourcePageStatus.Page, malformed, null, SourceReadIssue.None);
                        }
                        if (query.Continuation != null && page != null && page.End == SourcePageEnd.Complete)
                            replacements.Remove(query.Continuation.Token);
                        return answer;
                    };
                    s.Evidence.OnReleaseSourceRead = cursor =>
                    {
                        SourceReadCursor original;
                        if (cursor != null && replacements.TryGetValue(cursor.Token, out original))
                        { replacements.Remove(cursor.Token); release(original); }
                        else release(cursor);
                    };
                    PublishRequest request = s.Request();
                    PublicationResult rejected;
                    try { rejected = copy.PublishReview(request, CancellationToken.None); }
                    finally { s.Evidence.OnReadSourcePage = serve; s.Evidence.OnReleaseSourceRead = release; }
                    Assert.True(changed); Assert.NotNull(newest);
                    Assert.Equal(PublicationStatus.Unavailable, rejected.Status);
                    Assert.Null(rejected.Publication); Assert.Null(rejected.Failure);
                    Assert.Single(s.Evidence.Released.Where(cursor => cursor != null && cursor.Token == newest.Token));
                    Assert.Empty(replacements); Assert.Equal(0, s.SourceCoursesHeld); Assert.Empty(s.ForeignSourceQueries);
                    Assert.Equal(0, s.Tail.Open); Assert.Empty(s.Root.Entries());
                    Assert.All(s.Evidence.SourcePages, query =>
                    {
                        Assert.Equal(0, query.FromIndex);
                        Assert.Equal(request.Cut.EntryTimestamp, query.Cut.EntryTimestamp); Assert.Equal(request.Cut.Bound, query.Cut.Bound);
                    });
                    PublicationResult healthy = copy.PublishReview(s.Request(), CancellationToken.None);
                    Assert.Equal(PublicationStatus.Completed, healthy.Status); Assert.NotNull(healthy.Publication);
                    Assert.Equal(0, s.SourceCoursesHeld); Assert.Equal(0, s.Tail.Open);
                    FoundationAnswer header = s.Header(); Assert.Equal(PublicationReadStatus.Found, header.Status);
                    Assert.Equal(s.Manifest.Reference.ManifestDigest, header.Header.Source.ManifestDigest);
                    Assert.Equal(3L, header.Header.Counts.Timeline); Assert.Equal(s.Index.Length, header.Header.Counts.Index);
                    PublicationPageAnswer index = s.Page(healthy.Publication, PublishedReviewList.Index);
                    Assert.Equal(PublicationPageStatus.Page, index.Status); Assert.Equal(PublicationPageEnd.Complete, index.Page.End);
                    Assert.Equal(s.Index.Length, index.Page.Index.Length);
                    for (int at = 0; at < s.Index.Length; at++)
                    {
                        AssertFields(ReviewFieldView.Of(s.Index[at]), ReviewFieldView.Of(index.Page.Index[at]), "index" + at);
                        PublicationPageAnswer uses = s.Page(healthy.Publication, PublishedReviewList.ItemUses, parent: s.Index[at].Item);
                        Assert.Equal(PublicationPageStatus.Page, uses.Status); Assert.Equal(PublicationPageEnd.Complete, uses.Page.End);
                        Assert.Equal(s.ItemUses.Length, uses.Page.ItemUses.Length);
                        for (int ordinal = 0; ordinal < s.ItemUses.Length; ordinal++)
                            AssertFields(ReviewFieldView.Of(s.ItemUses[ordinal]), ReviewFieldView.Of(uses.Page.ItemUses[ordinal]), "use" + at + "/" + ordinal);
                    }
                    PayloadAnswer payload = s.RealStore.ReadPublishedPayload(new PayloadRequest(s.Binding, s.A, 0, s.A.Length, s.Cut()), CancellationToken.None);
                    Assert.Equal(PayloadStatus.Bytes, payload.Status); Assert.Equal(s.A.Length, payload.TotalLength);
                    Assert.Equal(s.A.Sha256, payload.Sha256); Assert.Equal(SourceCopy.PayloadA, payload.Bytes);
                    failed = false;
                }
                finally { if (failed) s.Root.Preserve(); }
            }
        }
        private static void PublishWithBoundSourceCourses(int runRows)
        {
            using (var s = new SourceCopy())
            {
                bool failed = true;
                try
                {
                    PublishRequest request = s.Request();
                    PublicationResult result = s.NewCopy(s.Store, rows: runRows).PublishReview(request, CancellationToken.None);
                    Assert.True(result.Status == PublicationStatus.Completed,
                        "expected Completed, actual=" + result.Status + "; producer Refused(Foreign)=" + s.ForeignSourceQueries.Count);
                    Assert.Empty(s.ForeignSourceQueries); Assert.Equal(0, s.SourceCoursesHeld);
                    Assert.All(s.Evidence.SourcePages, query =>
                    {
                        Assert.Equal(0, query.FromIndex);
                        Assert.Equal(request.Cut.EntryTimestamp, query.Cut.EntryTimestamp); Assert.Equal(request.Cut.Bound, query.Cut.Bound);
                    });
                    SealedSourceList firstPaged = runRows == 1 ? SealedSourceList.Lifecycle : SealedSourceList.ItemUses;
                    Assert.Contains(s.Evidence.SourceAnswers, answer => answer.Page != null && answer.Page.List == firstPaged && answer.Page.FromIndex > 0);
                    Assert.Contains(s.Evidence.SourceAnswers, answer => answer.Page != null && answer.Page.List == SealedSourceList.Entries && answer.Page.FromIndex > 0);
                    foreach (SourceReadCursor issued in s.Evidence.SourceAnswers.Where(answer => answer.Page != null && answer.Page.End == SourcePageEnd.More).Select(answer => answer.Page.Continuation))
                        Assert.Contains(s.Evidence.Released, released => released != null && released.Token == issued.Token);
                    Assert.Single(s.Tail.Begun); Assert.Equal(0, s.Tail.Open);

                    int sourceCalls = s.Evidence.Calls.Count;
                    s.Evidence.OnOpenSource = query => throw new InvalidOperationException("the source is gone");
                    s.Evidence.OnReadSourcePage = query => throw new InvalidOperationException("the source is gone");
                    FoundationAnswer header = s.Header(); Assert.Equal(PublicationReadStatus.Found, header.Status);
                    Assert.Equal(3L, header.Header.Counts.Timeline); Assert.Equal(5L, header.Header.Counts.Index);
                    Assert.Equal(s.Manifest.Reference.ManifestDigest, header.Header.Source.ManifestDigest);
                    Assert.Equal(result.Publication.FoundationFile.Sha256, s.Read().Publication.FoundationFile.Sha256);
                    PublicationPageAnswer timeline = s.Page(result.Publication, PublishedReviewList.Timeline);
                    Assert.Equal(PublicationPageStatus.Page, timeline.Status); Assert.Equal(PublicationPageEnd.Complete, timeline.Page.End);
                    Assert.Equal(3, timeline.Page.Timeline.Length);
                    AssertFields(ReviewFieldView.Of(new TimelineEntry(TimelineEntryKind.Command, s.Commands[0], null)), ReviewFieldView.Of(timeline.Page.Timeline[0]), "command");
                    for (int at = 0; at < s.Lifecycle.Length; at++) AssertFields(ReviewFieldView.Of(new TimelineEntry(TimelineEntryKind.Lifecycle, null, s.Lifecycle[at])), ReviewFieldView.Of(timeline.Page.Timeline[at + 1]), "lifecycle" + at);
                    PublicationPageAnswer index = s.Page(result.Publication, PublishedReviewList.Index);
                    Assert.Equal(PublicationPageStatus.Page, index.Status); Assert.Equal(PublicationPageEnd.Complete, index.Page.End);
                    Assert.Equal(s.Index.Length, index.Page.Index.Length);
                    for (int at = 0; at < s.Index.Length; at++)
                    {
                        AssertFields(ReviewFieldView.Of(s.Index[at]), ReviewFieldView.Of(index.Page.Index[at]), "index" + at);
                        PublicationPageAnswer uses = s.Page(result.Publication, PublishedReviewList.ItemUses, parent: s.Index[at].Item);
                        Assert.Equal(PublicationPageStatus.Page, uses.Status); Assert.Equal(PublicationPageEnd.Complete, uses.Page.End);
                        Assert.Equal(s.ItemUses.Length, uses.Page.ItemUses.Length);
                        for (int ordinal = 0; ordinal < s.ItemUses.Length; ordinal++) AssertFields(ReviewFieldView.Of(s.ItemUses[ordinal]), ReviewFieldView.Of(uses.Page.ItemUses[ordinal]), "use" + at + "/" + ordinal);
                    }
                    PayloadAnswer payload = s.RealStore.ReadPublishedPayload(new PayloadRequest(s.Binding, s.A, 0, s.A.Length, s.Cut()), CancellationToken.None);
                    Assert.Equal(PayloadStatus.Bytes, payload.Status); Assert.Equal(s.A.Sha256, payload.Sha256);
                    Assert.Equal(s.A.Length, payload.TotalLength); Assert.Equal(SourceCopy.PayloadA, payload.Bytes);
                    Assert.Equal(sourceCalls, s.Evidence.Calls.Count); Assert.Equal(0, s.SourceCoursesHeld);
                    failed = false;
                }
                finally { if (failed) s.Root.Preserve(); }
            }
        }

        private static void AssertFields(ImmutableArray<string> expected, ImmutableArray<string> actual, string row)
        {
            Assert.True(expected.Length == actual.Length, row + " field count expected=" + expected.Length + " actual=" + actual.Length);
            for (int field = 0; field < expected.Length; field++)
                Assert.True(expected[field] == actual[field], row + " field" + field + " expected=" + expected[field] + " actual=" + actual[field]);
        }

        [Fact]
        public void PublishReview_ReleasesTheTimelineMoreCursor_WhenCancellationWinsAtTheStageBoundary_AndAFreshCallPublishes()
        { CancelAfterMorePage(SealedSourceList.Lifecycle); }

        [Fact]
        public void PublishReview_ReleasesTheParentAndUseMoreCursors_WhenCancellationWinsAtTheUseBoundary_AndAFreshCallPublishes()
        { CancelAfterMorePage(SealedSourceList.ItemUses); }

        private static void CancelAfterMorePage(SealedSourceList wanted)
        {
            using (var s = new SourceCopy())
            using (var caller = new CancellationTokenSource())
            {
                bool failed = true, armed = false;
                var issued = new List<SourceReadCursor>();
                Func<ReadSourcePageRequest, SourcePageAnswer> serve = s.Evidence.OnReadSourcePage;
                var copy = s.NewCopy(s.Store, rows: wanted == SealedSourceList.Lifecycle ? 1 : 2);
                try
                {
                    s.Evidence.OnReadSourcePage = request =>
                    {
                        SourcePageAnswer answer = serve(request);
                        if (answer.Page != null && answer.Page.End == SourcePageEnd.More)
                        {
                            issued.Add(answer.Page.Continuation);
                            if (request.List == wanted && !armed)
                            {
                                armed = true;
                                s.Clock.OnRead = read => { s.Clock.OnRead = null; caller.Cancel(); };
                            }
                        }
                        return answer;
                    };
                    PublicationResult cancelled;
                    try { cancelled = copy.PublishReview(s.Request(), caller.Token); }
                    finally { s.Clock.OnRead = null; s.Evidence.OnReadSourcePage = serve; }

                    Assert.True(armed);
                    Assert.Equal(PublicationStatus.Cancelled, cancelled.Status);
                    Assert.Null(cancelled.Publication); Assert.Null(cancelled.Failure);
                    Assert.Equal(wanted == SealedSourceList.Lifecycle ? 1 : 2, issued.Count);
                    foreach (SourceReadCursor token in issued)
                    {
                        Assert.NotNull(token);
                        Assert.Contains(s.Evidence.Released, released => released != null && released.Token == token.Token);
                    }
                    Assert.Empty(s.Tail.Begun); Assert.Empty(s.Root.Entries());

                    PublicationResult healthy = copy.PublishReview(s.Request(), CancellationToken.None);
                    Assert.Equal(PublicationStatus.Completed, healthy.Status);
                    Assert.Single(s.Tail.Begun); Assert.Equal(0, s.Tail.Open);
                    FoundationAnswer readback = s.Header();
                    Assert.Equal(PublicationReadStatus.Found, readback.Status);
                    Assert.Equal(3, readback.Header.Counts.Timeline);
                    Assert.Equal(s.Manifest.Reference.ManifestDigest, readback.Header.Publication.ManifestDigest);
                    failed = false;
                }
                finally
                {
                    s.Clock.OnRead = null; s.Evidence.OnReadSourcePage = serve;
                    if (failed) s.Root.Preserve();
                }
            }
        }

        [Fact]
        public void Create_OffersOneCopyAsPublishAndRead_WithoutTouchingRootOrCollaborators()
        {
            using (var s = new SourceCopy())
            {
                IReviewPublication publish; IPublicationRead read;
                UnitFactory.Create(s.Evidence, s.Projection, Path.Combine(s.Root.Path, "missing"), s.Tail, s.Clock,
                    SourceCopy.ReadLimits(), new SourceReadPageBudget(2, 81920), new SourceReadWorkBudget(8 * 1024 * 1024),
                    1024 * 1024, 1, 16 * 1024 * 1024, 16 * 1024 * 1024, 2, out publish, out read);
                Assert.NotNull(publish); Assert.NotNull(read); Assert.Empty(s.Evidence.Calls); Assert.Empty(s.Tail.Begun); Assert.Empty(s.Root.Entries());
            }
        }

        [Fact]
        public void PublishReview_FirstAliasCopiesTheUnchangedSeal_AndFreshReadsKeepItsBytes()
        {
            using (var s = new SourceCopy())
            {
                SourceManifest original = s.Manifest;
                var alias = new ExecutionBinding(s.Binding.Root, "EXEC-1", s.Binding.ActivationId);
                var aliasRequest = new PublishRequest(new WriterGrant(alias, "holder", 3, "fence", GrantPurpose.Recovery), original.Reference.ManifestDigest, s.Cut());
                PublicationResult result = s.Copy.PublishReview(aliasRequest, CancellationToken.None);
                Assert.Equal(PublicationStatus.Completed, result.Status); Assert.Same(original, s.Manifest);
                FoundationAnswer header = s.Header(); Assert.Equal(PublicationReadStatus.Found, header.Status);
                Assert.Equal(original.Reference.ManifestDigest, header.Header.Source.ManifestDigest); Assert.Equal(original.Reference.ManifestEncoding, header.Header.Source.ManifestEncoding);
                Assert.Equal(original.Reference.Binding.ActivationId, header.Header.Source.Binding.ActivationId);
                Assert.Equal("exec-1", header.Header.Source.Binding.ExecutionId);
                PublicationAnswer aliasRead = s.RealStore.ReadPublication(new ReadPublicationRequest(alias, new PublicationReadWorkBudget(8 * 1024 * 1024), null, s.Cut()), CancellationToken.None);
                Assert.Equal(PublicationReadStatus.Found, aliasRead.Status);
                Assert.Equal(result.Publication.FoundationFile.Sha256, s.Read().Publication.FoundationFile.Sha256);
            }
        }

        [Fact]
        public void PublishReview_CopiesExactlyTheSealedReviewSource_AndCompletes()
        {
            using (var s = new SourceCopy(true))
            {
                PublicationResult result = s.Copy.PublishReview(s.Request(), CancellationToken.None); Assert.Equal(PublicationStatus.Completed, result.Status);
                PublicationPageAnswer index = s.Page(result.Publication, PublishedReviewList.Index); Assert.Equal(PublicationPageStatus.Page, index.Status);
                Assert.Equal(5, index.Page.Index.Length);
                for (int at = 0; at < 5; at++)
                {
                    ImmutableArray<string> expected = ReviewFieldView.Of(s.Index[at]), actual = ReviewFieldView.Of(index.Page.Index[at]);
                    Assert.Equal(expected.Length, actual.Length);
                    for (int field = 0; field < expected.Length; field++)
                        Assert.True(expected[field] == actual[field], "Index row " + at + " field " + field + ": " + expected[field] + " != " + actual[field]);
                }
                Assert.Equal(SourceCopy.PayloadA, File.ReadAllBytes(Path.Combine(s.Root.Namespace("exec-1"), ReviewBundleFormat.PayloadPath(s.A))));
                Assert.False(File.Exists(Path.Combine(s.Root.Namespace("exec-1"), ReviewBundleFormat.PayloadPath(s.B))));
                Assert.False(File.Exists(Path.Combine(s.Root.Namespace("exec-1"), ReviewBundleFormat.PayloadPath(s.C))));
                Assert.Equal(SourceCopy.PayloadE, File.ReadAllBytes(Path.Combine(s.Root.Namespace("exec-1"), ReviewBundleFormat.PayloadPath(s.E))));
            }
        }

        [Fact]
        public void Reads_AnswerFromThePublishedBundleAlone_AfterTheSourceIsGone()
        {
            using (var s = new SourceCopy(true))
            {
                Assert.Equal(PublicationStatus.Completed, s.Copy.PublishReview(s.Request(), CancellationToken.None).Status);
                int sourceCalls = s.Evidence.Calls.Count;
                s.Evidence.OnOpenSource = request => throw new InvalidOperationException("The source is gone.");
                Assert.Equal(PublicationReadStatus.Found, s.Read().Status); Assert.Equal(PublicationReadStatus.Found, s.Header().Status);
                Assert.Equal(SeriesReadStatus.Read, s.RealStore.ReadPublishedSeries(new ReadSeriesRequest(s.Binding, s.Manifest.Series, 2, 2, s.Cut()), CancellationToken.None).Status);
                Assert.Equal(PayloadStatus.Bytes, s.RealStore.ReadPublishedPayload(new PayloadRequest(s.Binding, s.A, 1, 2, s.Cut()), CancellationToken.None).Status);
                Assert.Equal(sourceCalls, s.Evidence.Calls.Count);
            }
        }

        [Fact]
        public void PublishReview_AnswersExistingOnRetry_WithoutReadingTheSource()
        {
            using (var s = new SourceCopy())
            {
                Assert.Equal(PublicationStatus.Completed, s.Copy.PublishReview(s.Request(), CancellationToken.None).Status); int calls = s.Evidence.Calls.Count;
                s.Evidence.OnOpenSource = request => throw new InvalidOperationException("Retry must use the standing publication.");
                Assert.Equal(PublicationStatus.Existing, s.Copy.PublishReview(s.Request(), CancellationToken.None).Status);
                Assert.Equal(calls, s.Evidence.Calls.Count); Assert.Single(s.Tail.Begun);
            }
        }

        [Fact]
        public void PublishReview_RecoversFromStorageUncertainty_WithoutRecordingAFailure()
        {
            foreach (RetainedDataUnavailableReason reason in new[] { RetainedDataUnavailableReason.Storage, RetainedDataUnavailableReason.ReaderCapacity }) using (var s = new SourceCopy())
            {
                s.PayloadScripts[s.A.ItemId] = request => new PayloadAnswer(PayloadStatus.Unavailable, default(ImmutableArray<byte>), 0, null, reason);
                Assert.Equal(PublicationStatus.Unavailable, s.Copy.PublishReview(s.Request(), CancellationToken.None).Status); Assert.Empty(s.Root.Entries()); Assert.Equal(0, s.Tail.Open);
                s.PayloadScripts.Clear(); Assert.Equal(PublicationStatus.Completed, s.Copy.PublishReview(s.Request(), CancellationToken.None).Status);
            }
        }

        [Fact]
        public void PublishReview_RecordsNothing_ForAnyNonDefinitiveSourceAnswer()
        {
            foreach (SourceStatus status in new[] { SourceStatus.NotSealed, SourceStatus.Unavailable, SourceStatus.Refused, SourceStatus.StaleContinuation }) using (var s = new SourceCopy())
            {
                s.Evidence.OnOpenSource = request => new SourceAnswer(status, null, null, SourceReadIssue.ReaderCapacity);
                Assert.Equal(PublicationStatus.Unavailable, s.Copy.PublishReview(s.Request(), CancellationToken.None).Status); Assert.Empty(s.Root.Entries()); Assert.Empty(s.Tail.Begun);
                s.Evidence.OnOpenSource = request => new SourceAnswer(SourceStatus.Opened, s.Manifest, null, SourceReadIssue.None);
                Assert.Equal(PublicationStatus.Completed, s.Copy.PublishReview(s.Request(), CancellationToken.None).Status);
            }
        }

        [Fact]
        public void PublishReview_RecordsADefinitivePayloadLoss_AndItsReasonSurvivesPublishedReads()
        {
            foreach (RetainedDataUnavailableReason reason in new[] { RetainedDataUnavailableReason.ExpectedDataMissing, RetainedDataUnavailableReason.DigestMismatch }) using (var s = new SourceCopy())
            {
                s.PayloadScripts[s.A.ItemId] = request => new PayloadAnswer(PayloadStatus.Unavailable, default(ImmutableArray<byte>), 0, null, reason);
                PublicationResult result = s.Copy.PublishReview(s.Request(), CancellationToken.None);
                Assert.Equal(PublicationStatus.Failed, result.Status); Assert.Equal(reason == RetainedDataUnavailableReason.DigestMismatch ? PublicationFailureReason.SourcePayloadMismatch : PublicationFailureReason.SourcePayloadLost, result.Failure.Reason);
                Assert.Equal(result.Failure.Reason, s.Read().Failure.Reason); Assert.Equal(1, result.Failure.ItemCount); Assert.Equal(0, s.Tail.Open);
            }
        }

        [Fact]
        public void PublishReview_RecordsTheDefinitiveLoss_WhenAnotherReadIsOnlyUncertain()
        {
            using (var s = new SourceCopy())
            {
                s.PayloadScripts[s.A.ItemId] = request => new PayloadAnswer(PayloadStatus.Missing, default(ImmutableArray<byte>), 0, null, RetainedDataUnavailableReason.None);
                s.PayloadScripts[s.E.ItemId] = request => new PayloadAnswer(PayloadStatus.Unavailable, default(ImmutableArray<byte>), 0, null, RetainedDataUnavailableReason.ReaderCapacity);
                PublicationResult result = s.Copy.PublishReview(s.Request(), CancellationToken.None);
                Assert.Equal(PublicationStatus.Failed, result.Status); Assert.Equal(PublicationFailureReason.SourcePayloadLost, result.Failure.Reason); Assert.Equal(1, result.Failure.ItemCount);
            }
        }

        [Fact]
        public void PublishReview_RecordsALostOrChangedPinnedSeries_AndItsReasonSurvivesPublishedReads()
        {
            foreach (RetainedDataUnavailableReason reason in new[] { RetainedDataUnavailableReason.ExpectedDataMissing, RetainedDataUnavailableReason.DigestMismatch }) using (var s = new SourceCopy(true))
            {
                s.SeriesScript = request => new SeriesAnswer(SeriesReadStatus.Unavailable, default(ImmutableArray<Mega.TestExecution.Observes_HostMachine.MachineSample>), 0, false, reason);
                PublicationResult result = s.Copy.PublishReview(s.Request(), CancellationToken.None); Assert.Equal(PublicationStatus.Failed, result.Status);
                Assert.Equal(reason == RetainedDataUnavailableReason.DigestMismatch ? PublicationFailureReason.SeriesMismatch : PublicationFailureReason.SeriesUnreadable, result.Failure.Reason);
                Assert.Equal(result.Failure.Reason, s.Read().Failure.Reason); Assert.Equal(0, result.Failure.ItemCount);
            }
        }

        [Fact]
        public void PublishReview_RecordsOnlyTheFirstCause_AndInfersNoOtherItemsOrSeriesCause()
        {
            using (var s = new SourceCopy(true))
            {
                s.PayloadScripts[s.A.ItemId] = request => new PayloadAnswer(PayloadStatus.Missing, default(ImmutableArray<byte>), 0, null, RetainedDataUnavailableReason.None);
                s.PayloadScripts[s.E.ItemId] = request => new PayloadAnswer(PayloadStatus.Unavailable, default(ImmutableArray<byte>), 0, null, RetainedDataUnavailableReason.DigestMismatch);
                PublicationResult result = s.Copy.PublishReview(s.Request(), CancellationToken.None);
                Assert.Equal(PublicationStatus.Failed, result.Status); Assert.Equal(PublicationFailureReason.SourcePayloadLost, result.Failure.Reason); Assert.Equal(2, result.Failure.ItemCount);
            }
        }

        [Fact]
        public void PublishReview_TreatsASeriesOfAnotherTotalAsUncertain()
        {
            using (var s = new SourceCopy(true))
            {
                s.SeriesScript = request => new SeriesAnswer(SeriesReadStatus.Read, ImmutableArray.Create(s.Samples[0]), 100, false, RetainedDataUnavailableReason.None);
                Assert.Equal(PublicationStatus.Unavailable, s.Copy.PublishReview(s.Request(), CancellationToken.None).Status); Assert.Empty(s.Root.Entries());
                s.SeriesScript = null; Assert.Equal(PublicationStatus.Completed, s.Copy.PublishReview(s.Request(), CancellationToken.None).Status);
            }
        }

        [Fact]
        public void PublishReview_PublishesWithoutASeriesFile_WhenTheSealedSourceNamesNone_AndReadsAnswerMissing()
        {
            using (var s = new SourceCopy())
            {
                PublicationResult result = s.Copy.PublishReview(s.Request(), CancellationToken.None); Assert.Equal(PublicationStatus.Completed, result.Status);
                Assert.Equal(3, result.Publication.FileCount); Assert.Empty(s.Evidence.SeriesPages);
                Assert.Equal(SeriesReadStatus.Missing, s.RealStore.ReadPublishedSeries(new ReadSeriesRequest(s.Binding, null, 0, 1, s.Cut()), CancellationToken.None).Status);
            }
        }

        [Fact]
        public void PublishReview_PublishesNothing_UnlessTheRequestedSealOpens()
        {
            using (var s = new SourceCopy())
            {
                SourceManifest original = s.Manifest;
                s.Manifest = new SourceManifest(new SealedSourceReference(original.Reference.Binding, "other", 40, 6), original.Counts, original.Policy, original.Series, original.Completeness, original.Execution);
                PublishRequest request = new PublishRequest(s.Request().Grant, original.Reference.ManifestDigest, s.Cut());
                Assert.Equal(PublicationStatus.Unavailable, s.Copy.PublishReview(request, CancellationToken.None).Status); Assert.Empty(s.Root.Entries()); Assert.Empty(s.Tail.Begun);
                s.Manifest = original; Assert.Equal(PublicationStatus.Completed, s.Copy.PublishReview(s.Request(), CancellationToken.None).Status);
            }
        }

        [Fact]
        public void PublishReview_MapsTheStoresUnsettledAnswers()
        {
            foreach (PublicationStageAdmission admission in new[] { PublicationStageAdmission.Unavailable, PublicationStageAdmission.StaleAuthority, PublicationStageAdmission.Expired, PublicationStageAdmission.Cancelled }) using (var s = new SourceCopy())
            {
                s.Store.Admission = admission; PublicationResult result = s.Copy.PublishReview(s.Request(), CancellationToken.None);
                Assert.Equal(admission == PublicationStageAdmission.StaleAuthority ? PublicationStatus.StaleAuthority : admission == PublicationStageAdmission.Expired ? PublicationStatus.Expired : admission == PublicationStageAdmission.Cancelled ? PublicationStatus.Cancelled : PublicationStatus.Unavailable, result.Status);
                Assert.Empty(s.Evidence.Calls); Assert.Empty(s.Root.Entries());
                s.Store.Admission = null; Assert.Equal(PublicationStatus.Completed, s.Copy.PublishReview(s.Request(), CancellationToken.None).Status);
            }
        }

        [Fact]
        public void PublishReview_AdoptsNoOtherSealsBundleOrFailureRecord()
        {
            using (var s = new SourceCopy())
            {
                PublicationResult published = s.Copy.PublishReview(s.Request(), CancellationToken.None); Assert.Equal(PublicationStatus.Completed, published.Status);
                PublishRequest request = s.Request(); Assert.Equal(PublicationStatus.Unavailable, s.Copy.PublishReview(new PublishRequest(request.Grant, "foreign", request.Cut), CancellationToken.None).Status);
                Assert.Equal(published.Publication.ManifestDigest, s.Read().Publication.ManifestDigest); Assert.Single(s.Tail.Begun);
            }
        }

        [Fact]
        public void PublishReview_SettlesACompetitorsWrite_FromTheNamespaceReadBack()
        {
            using (var s = new SourceCopy())
            {
                s.Store.BeforeAdmit = () => { PublicationResult competitor = s.NewCopy(s.NewStore(s.Root.Path)).PublishReview(s.Request(), CancellationToken.None); if (competitor.Status != PublicationStatus.Completed) throw new InvalidOperationException("The competitor did not publish."); };
                Assert.Equal(PublicationStatus.Existing, s.Copy.PublishReview(s.Request(), CancellationToken.None).Status); Assert.Equal(PublicationReadStatus.Found, s.Read().Status); Assert.Equal(0, s.Tail.Open);
            }
        }

        [Fact]
        public void VerifiedButUndecodableFiles_AreIncompleteOrDigestMismatch_NeverStorage()
        {
            using (var s = new SourceCopy())
            {
                Directory.CreateDirectory(s.Root.Namespace("exec-1")); byte[] bytes = { 1, 2, 3 }; string digest = SealedSourceValues.Sha(bytes);
                File.WriteAllBytes(Path.Combine(s.Root.Namespace("exec-1"), "foundation"), bytes);
                File.WriteAllText(Path.Combine(s.Root.Namespace("exec-1"), ".bundle-index"), "mega-bundle-index/1\n" + digest + " 3 foundation\nend 1\n");
                PublicationAnswer answer = s.Read(); Assert.Equal(PublicationReadStatus.Incomplete, answer.Status); Assert.NotEqual(PublicationReadIssue.Storage, answer.Issue); Assert.Null(answer.Publication);
            }
        }

        [Fact]
        public void ReadPublishedPayload_ServesOnlyTheBindingsExecutionAndTheRequestedRevision()
        {
            using (var s = new SourceCopy())
            {
                Assert.Equal(PublicationStatus.Completed, s.Copy.PublishReview(s.Request(), CancellationToken.None).Status);
                var foreign = new EvidenceReference("other", s.A.ItemId, s.A.InventoryRevision, s.A.Generation, s.A.Length, s.A.Sha256);
                Assert.NotEqual(PayloadStatus.Bytes, s.RealStore.ReadPublishedPayload(new PayloadRequest(s.Binding, foreign, 0, 1, s.Cut()), CancellationToken.None).Status);
                var revision = new EvidenceReference(s.A.ExecutionId, s.A.ItemId, s.A.InventoryRevision + 1, s.A.Generation, s.A.Length, s.A.Sha256);
                Assert.NotEqual(PayloadStatus.Bytes, s.RealStore.ReadPublishedPayload(new PayloadRequest(s.Binding, revision, 0, 1, s.Cut()), CancellationToken.None).Status);
                Assert.Equal(PayloadStatus.Bytes, s.RealStore.ReadPublishedPayload(new PayloadRequest(s.Binding, s.A, 0, 1, s.Cut()), CancellationToken.None).Status);
            }
        }

        [Fact]
        public void ItemsBeyondTheArrayBound_AnswerAStatus_AndAreNeverRequested()
        {
            using (var s = new SourceCopy())
            {
                PublicationStore small = s.NewStore(s.Root.Path, 1024);
                Assert.Equal(PublicationStatus.Unavailable, s.NewCopy(small, long.MaxValue / 4).PublishReview(s.Request(), CancellationToken.None).Status);
                Assert.Empty(s.Evidence.Calls); Assert.Empty(s.Root.Entries()); Assert.Empty(s.Tail.Begun);
                Assert.Equal(PublicationStatus.Completed, s.Copy.PublishReview(s.Request(), CancellationToken.None).Status);
            }
        }

        [Fact]
        public void Staging_StartsOnlyAfterTheSourceAndCompleteSizingPassAreQualified()
        {
            using (var s = new SourceCopy())
            {
                s.Evidence.OnReadSourcePage = request => new SourcePageAnswer(SourcePageStatus.Unavailable, null, null, SourceReadIssue.ReaderCapacity);
                Assert.Equal(PublicationStatus.Unavailable, s.Copy.PublishReview(s.Request(), CancellationToken.None).Status);
                Assert.NotEmpty(s.Evidence.SourcePages); Assert.Empty(s.Tail.Begun); Assert.Empty(s.Root.Entries());
            }
        }

        [Fact]
        public void PublishReview_AtARootBeyondThePathBudget_IsUnavailable_AndRecordsNoFailure()
        {
            using (var s = new SourceCopy())
            {
                string deep = Path.Combine(s.Root.Path, new string('r', 150)); Directory.CreateDirectory(deep);
                Assert.Equal(PublicationStatus.Unavailable, s.NewCopy(s.NewStore(deep)).PublishReview(s.Request(), CancellationToken.None).Status); Assert.Empty(Directory.GetFileSystemEntries(deep)); Assert.Empty(s.Tail.Begun);
            }
        }

        [Fact]
        public void PublishReview_RequestsPayloadPagesWithinTheConfiguredByteBudget()
        {
            using (var s = new SourceCopy())
            {
                Assert.Equal(PublicationStatus.Completed, s.Copy.PublishReview(s.Request(), CancellationToken.None).Status);
                Assert.True(s.Evidence.Payloads.Count > 2);
                foreach (PayloadRequest request in s.Evidence.Payloads) { Assert.InRange(request.MaxBytes, 1, 81920); Assert.InRange(request.Offset, 0, request.Item.Length); }
                Assert.Contains(s.Evidence.Payloads, request => request.Offset > 0);
            }
        }

        [Fact]
        public void Reads_RefuseAChangedOrRemovedPublishedFile_AndARetryNeverRestagesOverIt()
        {
            using (var s = new SourceCopy())
            {
                PublicationResult result = s.Copy.PublishReview(s.Request(), CancellationToken.None); Assert.Equal(PublicationStatus.Completed, result.Status);
                File.Delete(Path.Combine(s.Root.Namespace("exec-1"), ReviewBundleFormat.PayloadPath(s.A)));
                Assert.NotEqual(PayloadStatus.Bytes, s.RealStore.ReadPublishedPayload(new PayloadRequest(s.Binding, s.A, 0, 1, s.Cut()), CancellationToken.None).Status);
                Assert.Equal(PublicationStatus.Incomplete, s.Copy.PublishReview(s.Request(), CancellationToken.None).Status); Assert.Single(s.Tail.Begun);
            }
        }

        [Fact]
        public void ReadPublishedSeriesAndPayload_RefuseMalformedRequests_AndAdmitExactlyPermittedOnes()
        {
            using (var s = new SourceCopy(true))
            {
                Assert.Equal(PublicationStatus.Completed, s.Copy.PublishReview(s.Request(), CancellationToken.None).Status);
                Assert.NotEqual(PayloadStatus.Bytes, s.RealStore.ReadPublishedPayload(new PayloadRequest(s.Binding, s.A, -1, 1, s.Cut()), CancellationToken.None).Status);
                Assert.NotEqual(SeriesReadStatus.Read, s.RealStore.ReadPublishedSeries(new ReadSeriesRequest(s.Binding, s.Manifest.Series, 0, 0, s.Cut()), CancellationToken.None).Status);
                Assert.Equal(PayloadStatus.Bytes, s.RealStore.ReadPublishedPayload(new PayloadRequest(s.Binding, s.A, s.A.Length, 1, s.Cut()), CancellationToken.None).Status);
                SeriesAnswer answer = s.RealStore.ReadPublishedSeries(new ReadSeriesRequest(s.Binding, s.Manifest.Series, 4, 1, s.Cut()), CancellationToken.None);
                Assert.Equal(SeriesReadStatus.Read, answer.Status); Assert.True(answer.Exhausted); Assert.Single(answer.Samples);
            }
        }

        [Fact]
        public void PublishReview_PreservesEmptyAndSingleKindHistoryWithoutInventingRows()
        {
            foreach (int arm in new[] { 0, 1, 2 }) using (var s = new SourceCopy())
            {
                if (arm != 1) s.Commands = ImmutableArray<CommandFact>.Empty;
                if (arm != 2) s.Lifecycle = ImmutableArray<LifecycleFact>.Empty;
                if (arm == 0) s.Index = ImmutableArray<IndexEntry>.Empty;
                SourceManifest source = s.Manifest;
                s.Manifest = new SourceManifest(source.Reference, new SealedSourceCounts(s.Commands.Length, s.Lifecycle.Length,
                    s.Index.Length, s.Jobs.Length, s.Triggers.Length, s.Gaps.Length), source.Policy, source.Series, source.Completeness, source.Execution);
                PublicationResult result = s.Copy.PublishReview(s.Request(), CancellationToken.None);
                Assert.Equal(PublicationStatus.Completed, result.Status);
                PublicationPageAnswer page = s.Page(result.Publication, PublishedReviewList.Timeline);
                Assert.Equal(PublicationPageStatus.Page, page.Status); Assert.Equal(s.Commands.Length + s.Lifecycle.Length, page.Page.Timeline.Length);
                foreach (TimelineEntry row in page.Page.Timeline) Assert.Equal(arm == 1 ? TimelineEntryKind.Command : TimelineEntryKind.Lifecycle, row.Kind);
                if (arm == 0) Assert.Empty(s.Page(result.Publication, PublishedReviewList.Index).Page.Index);
                Assert.Equal(s.Manifest.Reference.ManifestDigest, s.Header().Header.Source.ManifestDigest);
            }
        }

        [Fact]
        public void PublishReview_MissingSourceLedgerNeverBecomesEmpty_AndHealthyRetryCompletes()
        {
            using (var s = new SourceCopy())
            {
                Func<ReadSourcePageRequest, SourcePageAnswer> healthy = s.Evidence.OnReadSourcePage;
                s.Evidence.OnReadSourcePage = request => request.List == SealedSourceList.Commands
                    ? new SourcePageAnswer(SourcePageStatus.Missing, null, null, SourceReadIssue.None) : healthy(request);
                Assert.Equal(PublicationStatus.Unavailable, s.Copy.PublishReview(s.Request(), CancellationToken.None).Status);
                Assert.NotEmpty(s.Evidence.SourcePages); Assert.Empty(s.Tail.Begun); Assert.Empty(s.Root.Entries());
                s.Evidence.OnReadSourcePage = healthy;
                Assert.Equal(PublicationStatus.Completed, s.Copy.PublishReview(s.Request(), CancellationToken.None).Status);
                Assert.Equal(3, s.Header().Header.Counts.Timeline);
            }
        }

        [Fact]
        public void ActingPublication_StaysChargedWhileAnotherRootCompletes_ThenFailureCleanupAllowsHealthyRetry()
        {
            using (var course = new PublicationInterleaving())
            {
                Assert.True(course.WaitHeld()); Assert.Equal(1, course.First.Tail.Open);
                int calls = course.First.Evidence.Calls.Count;
                Assert.Equal(PublicationStatus.Unavailable, course.First.Copy.PublishReview(course.First.Request(), CancellationToken.None).Status);
                Assert.Equal(calls, course.First.Evidence.Calls.Count);
                Assert.Equal(PublicationStatus.Completed, course.Second.Copy.PublishReview(course.Second.Request(), CancellationToken.None).Status);
                Assert.True(course.ReleaseAndJoin()); Assert.IsType<IOException>(course.Failure);
                Assert.Equal(0, course.First.Tail.Open); Assert.Empty(course.First.Root.Entries());
                Assert.Equal(PublicationReadStatus.Found, course.Second.Read().Status);
                course.First.PayloadScripts.Clear();
                Assert.Equal(PublicationStatus.Completed, course.First.Copy.PublishReview(course.First.Request(), CancellationToken.None).Status);
            }
        }

        [Fact]
        public void OriginalUnknownOrNullUseSummarySurvivesCompleteTraversal_WithoutBecomingAnInventedAggregate()
        {
            foreach (bool missing in new[] { false, true }) using (var s = new SourceCopy())
            {
                IndexEntry original = s.Index[0];
                ItemUseSummary summary = missing ? null : new ItemUseSummary(original.Item, ItemUseSetStanding.Unknown, null, null, null);
                s.Index = s.Index.SetItem(0, new IndexEntry(original.Item, original.Producer, original.Occurrence, summary, original.Payload, original.ReviewCopy));
                PublicationResult result = s.Copy.PublishReview(s.Request(), CancellationToken.None); Assert.Equal(PublicationStatus.Completed, result.Status);
                IndexEntry actual = s.Page(result.Publication, PublishedReviewList.Index).Page.Index[0];
                if (missing) Assert.Null(actual.UseSummary);
                else { Assert.Equal(ItemUseSetStanding.Unknown, actual.UseSummary.Standing); Assert.Null(actual.UseSummary.Count); Assert.Null(actual.UseSummary.HasAdmittedStill); Assert.Null(actual.UseSummary.AllVideoInput); }
                PublicationPageAnswer uses = s.Page(result.Publication, PublishedReviewList.ItemUses, parent: original.Item);
                Assert.Equal(PublicationPageStatus.Page, uses.Status); Assert.Equal(3, uses.Page.ItemUses.Length);
            }
        }

        [Fact]
        public void Timeline_MergesMoreThanThreeUnsortedRunsByAdmissionRevision_WithoutDroppingOrDuplicatingRows()
        {
            using (var s = new SourceCopy())
            {
                var commandRevisions = new[] { 8, 2, 8, 4, 18, 6, 2, 16, 10 };
                var lifecycleRevisions = new[] { 8, 1, 8, 3, 15, 5, 2, 7, 11 };
                var commands = new CommandFact[commandRevisions.Length]; var events = new LifecycleFact[lifecycleRevisions.Length];
                CommandFact c = s.Commands[0]; LifecycleFact l = s.Lifecycle[0];
                for (int at = 0; at < commands.Length; at++)
                {
                    var admission = new CommandAdmission(new CommandReference(s.Binding.ExecutionId, "command-" + at, at + 1), c.Admission.Meaning, c.Admission.Classification, c.Admission.Started, commandRevisions[at]);
                    commands[at] = new CommandFact(admission, c.Stage, c.Issuance, c.Result, c.Uncertainty, c.Observations, c.Continuation, c.SoftFailureCount, 500 + at);
                    events[at] = new LifecycleFact("life-" + at, l.Kind, l.Boundary, l.Observation, l.Effect, l.Delivery, l.ParticipantId, l.Participant, l.Command, l.Observed, l.Source, l.OwnClosureBegan, l.ClosureScope, l.ClosureTarget, l.Session, l.AuthorityEnd, lifecycleRevisions[at]);
                }
                s.Commands = ImmutableArray.Create(commands); s.Lifecycle = ImmutableArray.Create(events);
                SourceManifest source = s.Manifest;
                s.Manifest = new SourceManifest(source.Reference, new SealedSourceCounts(9, 9, s.Index.Length, s.Jobs.Length, s.Triggers.Length, s.Gaps.Length), source.Policy, source.Series, source.Completeness, source.Execution);
                var expectedKeys = new[]
                {
                    new TimelineOrderKey(1, TimelineEntryKind.Lifecycle, 1),
                    new TimelineOrderKey(2, TimelineEntryKind.Command, 1), new TimelineOrderKey(2, TimelineEntryKind.Command, 6), new TimelineOrderKey(2, TimelineEntryKind.Lifecycle, 6),
                    new TimelineOrderKey(3, TimelineEntryKind.Lifecycle, 3), new TimelineOrderKey(4, TimelineEntryKind.Command, 3),
                    new TimelineOrderKey(5, TimelineEntryKind.Lifecycle, 5), new TimelineOrderKey(6, TimelineEntryKind.Command, 5), new TimelineOrderKey(7, TimelineEntryKind.Lifecycle, 7),
                    new TimelineOrderKey(8, TimelineEntryKind.Command, 0), new TimelineOrderKey(8, TimelineEntryKind.Command, 2),
                    new TimelineOrderKey(8, TimelineEntryKind.Lifecycle, 0), new TimelineOrderKey(8, TimelineEntryKind.Lifecycle, 2),
                    new TimelineOrderKey(10, TimelineEntryKind.Command, 8), new TimelineOrderKey(11, TimelineEntryKind.Lifecycle, 8),
                    new TimelineOrderKey(15, TimelineEntryKind.Lifecycle, 4), new TimelineOrderKey(16, TimelineEntryKind.Command, 7), new TimelineOrderKey(18, TimelineEntryKind.Command, 4)
                };
                Func<TimelineOrderKey, int> rank = key =>
                {
                    for (int at = 0; at < expectedKeys.Length; at++)
                        if (key.Revision == expectedKeys[at].Revision && key.Kind == expectedKeys[at].Kind && key.SourceOrdinal == expectedKeys[at].SourceOrdinal) return at;
                    throw new InvalidOperationException("The case did not arrange this key.");
                };
                s.Projection.OnCompare = (first, second) => rank(first).CompareTo(rank(second));
                s.Projection.OnOrder = keys => Enumerable.Range(0, keys.Length).OrderBy(at => rank(keys[at])).ToImmutableArray();
                PublicationResult result = s.Copy.PublishReview(s.Request(), CancellationToken.None); Assert.Equal(PublicationStatus.Completed, result.Status);
                PublicationPageAnswer page = s.Page(result.Publication, PublishedReviewList.Timeline, items: 32);
                Assert.Equal(PublicationPageStatus.Page, page.Status); Assert.Equal(18, page.Page.Timeline.Length);
                Assert.Equal(PublicationPageEnd.Complete, page.Page.End); Assert.Null(page.Page.Continuation);
                var expectedIds = new[] { "life-1", "command-1", "command-6", "life-6", "life-3", "command-3", "life-5", "command-5", "life-7", "command-0", "command-2", "life-0", "life-2", "command-8", "life-8", "life-4", "command-7", "command-4" };
                for (int at = 0; at < 18; at++)
                {
                    TimelineEntry row = page.Page.Timeline[at];
                    Assert.Equal(expectedKeys[at].Kind, row.Kind);
                    Assert.Equal(expectedKeys[at].Revision, row.Kind == TimelineEntryKind.Command ? row.Command.Admission.Revision : row.Lifecycle.Revision);
                    Assert.Equal(expectedIds[at], row.Kind == TimelineEntryKind.Command ? row.Command.Admission.Reference.AdmissionId : row.Lifecycle.Identity);
                    int ordinal = (int)expectedKeys[at].SourceOrdinal;
                    var expected = row.Kind == TimelineEntryKind.Command ? new TimelineEntry(TimelineEntryKind.Command, commands[ordinal], null)
                        : new TimelineEntry(TimelineEntryKind.Lifecycle, null, events[ordinal]);
                    Assert.Equal<string>(ReviewFieldView.Of(expected), ReviewFieldView.Of(row));
                }
                Assert.Equal(10, s.Evidence.SourcePages.Count(request => request.List == SealedSourceList.Commands));
                Assert.Equal(10, s.Evidence.SourcePages.Count(request => request.List == SealedSourceList.Lifecycle));
                Assert.Empty(Directory.GetDirectories(s.Root.Path, ".staging-*")); Assert.Equal(0, s.Tail.Open);
            }
        }
    }
}
