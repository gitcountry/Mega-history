// ◆ Public progress and actual elapsed observations for finite file-read fixtures; no aggregate-byte telemetry claim.
using System;
using System.Collections.Generic;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;
using Xunit;
using Xunit.Abstractions;

namespace Mega.Tests.TestExecutionReview.Publishes_SealedReviewBundles.Copies_SealedSource
{
    public sealed class PublicationReadCostUnitTest
    {
        private readonly ITestOutputHelper _output;
        public PublicationReadCostUnitTest(ITestOutputHelper output) { _output = output; }

        [Fact]
        public void SelectedPages_ReturnEveryOriginalRowWithinOneActualCut_AndReleaseTheirSingleReaderSlot()
        {
            using (var course = new PublicationReadCourse(false))
            {
                TimeProvider clock = TimeProvider.System;
                var cut = new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromSeconds(45));
                const long quantum = 8192; int calls = 0, scans = 0, pages = 0;
                long from = 0, priorPass = -1, priorOffset = -1, maximumPass = 0, maximumOffset = 0;
                PublicationReadCursor cursor = null, lastIssued = null;
                var observed = new List<IndexEntry>();
                try
                {
                    bool complete = false;
                    while (!complete)
                    {
                        Assert.True(++calls <= 256, "The declared read-call ceiling was exhausted.");
                        PublicationPageAnswer answer = course.Reader.ReadPublicationPage(new ReadPublicationPageRequest(course.Source.Binding,
                            course.Publication, PublishedReviewList.Index, from, new PublicationReadPageBudget(3, 65536),
                            new PublicationReadWorkBudget(quantum), cursor, cut), CancellationToken.None);
                        if (answer.Progress?.Continuation != null) lastIssued = answer.Progress.Continuation;
                        if (answer.Page?.Continuation != null) lastIssued = answer.Page.Continuation;
                        if (answer.Status == PublicationPageStatus.Scanning)
                        {
                            Assert.Null(answer.Page); AssertProgress(answer.Progress, ref priorPass, ref priorOffset);
                            maximumPass = Math.Max(maximumPass, priorPass); maximumOffset = Math.Max(maximumOffset, priorOffset);
                            cursor = answer.Progress.Continuation; lastIssued = cursor; scans++; continue;
                        }
                        Assert.Equal(PublicationPageStatus.Page, answer.Status); Assert.Equal(from, answer.Page.FromIndex);
                        Assert.Equal(3, answer.Page.Index.Length); observed.AddRange(answer.Page.Index); pages++;
                        from += answer.Page.Index.Length;
                        complete = answer.Page.End == PublicationPageEnd.Complete;
                        if (complete) Assert.Null(answer.Page.Continuation);
                        else { Assert.Equal(PublicationPageEnd.More, answer.Page.End); Assert.NotNull(answer.Page.Continuation); }
                        cursor = answer.Page.Continuation; if (cursor != null) lastIssued = cursor;
                    }
                    Assert.Equal(11, pages); Assert.Equal(33, observed.Count); Assert.True(scans > 0);
                    for (int at = 0; at < observed.Count; at++) Assert.Equal<string>(ReviewFieldView.Of(course.Source.Index[at]), ReviewFieldView.Of(observed[at]));
                    PublicationPageAnswer stale = course.Reader.ReadPublicationPage(new ReadPublicationPageRequest(course.Source.Binding,
                        course.Publication, PublishedReviewList.Index, from, new PublicationReadPageBudget(3, 65536),
                        new PublicationReadWorkBudget(quantum), lastIssued, cut), CancellationToken.None);
                    if (stale.Progress?.Continuation != null) lastIssued = stale.Progress.Continuation;
                    if (stale.Page?.Continuation != null) lastIssued = stale.Page.Continuation;
                    calls++; Assert.Equal(PublicationPageStatus.StaleContinuation, stale.Status);
                    cursor = null; PublicationAnswer healthy = null;
                    do
                    {
                        Assert.True(++calls <= 256, "The declared read-call ceiling was exhausted.");
                        healthy = course.Reader.ReadPublication(new ReadPublicationRequest(course.Source.Binding,
                            new PublicationReadWorkBudget(quantum), cursor, cut), CancellationToken.None);
                        if (healthy.Progress?.Continuation != null) lastIssued = healthy.Progress.Continuation;
                        if (healthy.Status == PublicationReadStatus.Scanning) { cursor = healthy.Progress.Continuation; lastIssued = cursor; scans++; }
                    } while (healthy.Status == PublicationReadStatus.Scanning);
                    Assert.Equal(PublicationReadStatus.Found, healthy.Status);
                    Assert.Equal(course.Publication.FoundationFile.Sha256, healthy.Publication.FoundationFile.Sha256);
                    Assert.Equal(CutEnd.None, cut.End(clock.GetElapsedTime(cut.EntryTimestamp), false));
                    Assert.Equal(0, course.Source.Tail.Open);
                }
                catch { course.Source.Root.Preserve(); throw; }
                finally
                {
                    course.Reader.ReleasePublicationRead(lastIssued);
                    _output.WriteLine("selected pages={0} calls={1} scans={2} maxObservedPass={3} maxObservedOffset={4} elapsedMs={5:F3} quantum=8192 quantaUpperBound={6} tableBytes={7} foundationBytes={8}",
                        pages, calls, scans, maximumPass, maximumOffset, clock.GetElapsedTime(cut.EntryTimestamp).TotalMilliseconds,
                        calls * quantum, course.TableBytes, course.Publication.FoundationFile.Length);
                }
            }
        }

        [Fact]
        public void OriginalUnsortedTable_CompletesQualifiedCandidatePassesWithinOneActualCut_AndReleasesItsReader()
        {
            using (var course = new PublicationReadCourse(true))
            {
                TimeProvider clock = TimeProvider.System;
                var cut = new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromSeconds(45));
                const long quantum = 8192; int calls = 0, scans = 0;
                long priorPass = -1, priorOffset = -1, maximumPass = 0, maximumOffset = 0;
                PublicationReadCursor cursor = null, lastIssued = null;
                try
                {
                    PublicationAnswer answer = null;
                    do
                    {
                        Assert.True(++calls <= 256, "The declared read-call ceiling was exhausted.");
                        answer = course.Reader.ReadPublication(new ReadPublicationRequest(course.Source.Binding,
                            new PublicationReadWorkBudget(quantum), cursor, cut), CancellationToken.None);
                        if (answer.Progress?.Continuation != null) lastIssued = answer.Progress.Continuation;
                        if (answer.Status == PublicationReadStatus.Scanning)
                        {
                            Assert.Null(answer.Publication); Assert.Null(answer.Failure);
                            AssertProgress(answer.Progress, ref priorPass, ref priorOffset);
                            maximumPass = Math.Max(maximumPass, priorPass); maximumOffset = Math.Max(maximumOffset, priorOffset);
                            cursor = answer.Progress.Continuation; lastIssued = cursor; scans++;
                        }
                    } while (answer.Status == PublicationReadStatus.Scanning);
                    Assert.Equal(PublicationReadStatus.Found, answer.Status); Assert.Equal(34L, answer.Publication.FileCount);
                    Assert.Equal(course.Publication.ManifestDigest, answer.Publication.ManifestDigest);
                    Assert.Equal(course.Publication.FoundationFile.Sha256, answer.Publication.FoundationFile.Sha256);
                    Assert.True(maximumPass >= 35, "The original table and34 uniqueness passes must be visible before the final foundation completes.");
                    Assert.True(scans > 0);
                    PublicationAnswer stale = course.Reader.ReadPublication(new ReadPublicationRequest(course.Source.Binding,
                        new PublicationReadWorkBudget(quantum), lastIssued, cut), CancellationToken.None);
                    if (stale.Progress?.Continuation != null) lastIssued = stale.Progress.Continuation;
                    calls++; Assert.Equal(PublicationReadStatus.StaleContinuation, stale.Status);
                    cursor = null;
                    do
                    {
                        Assert.True(++calls <= 256, "The declared read-call ceiling was exhausted.");
                        answer = course.Reader.ReadPublication(new ReadPublicationRequest(course.Source.Binding,
                            new PublicationReadWorkBudget(quantum), cursor, cut), CancellationToken.None);
                        if (answer.Progress?.Continuation != null) lastIssued = answer.Progress.Continuation;
                        if (answer.Status == PublicationReadStatus.Scanning) { cursor = answer.Progress.Continuation; lastIssued = cursor; scans++; }
                    } while (answer.Status == PublicationReadStatus.Scanning);
                    Assert.Equal(PublicationReadStatus.Found, answer.Status);
                    Assert.Equal(CutEnd.None, cut.End(clock.GetElapsedTime(cut.EntryTimestamp), false));
                    Assert.Equal(0, course.Source.Tail.Open);
                }
                catch { course.Source.Root.Preserve(); throw; }
                finally
                {
                    course.Reader.ReleasePublicationRead(lastIssued);
                    _output.WriteLine("unsorted fileCount=34 calls={0} scans={1} maxObservedPass={2} maxObservedOffset={3} elapsedMs={4:F3} quantum=8192 quantaUpperBound={5} tableBytes={6} foundationBytes={7}",
                        calls, scans, maximumPass, maximumOffset, clock.GetElapsedTime(cut.EntryTimestamp).TotalMilliseconds,
                        calls * quantum, course.TableBytes, course.Publication.FoundationFile.Length);
                }
            }
        }

        private static void AssertProgress(PublicationReadProgress progress, ref long pass, ref long offset)
        {
            Assert.NotNull(progress); Assert.NotNull(progress.Continuation);
            Assert.True(progress.CompletedPasses > pass || progress.CompletedPasses == pass && progress.NextInputOffset > offset);
            pass = progress.CompletedPasses; offset = progress.NextInputOffset;
        }
    }
}
