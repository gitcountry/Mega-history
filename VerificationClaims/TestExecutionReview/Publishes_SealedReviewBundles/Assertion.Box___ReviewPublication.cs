// ◆ Actual SRB public composition; source/tail are explicit bounded neighbours, with no real EI claim.
using System.IO;
using System.Threading;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;
using Xunit;
namespace Mega.Tests.TestExecutionReview.Publishes_SealedReviewBundles
{
    public sealed class ReviewPublicationBoxTest
    {
        [Fact]
        public void PublicComposition_PublishesTheOriginalAliasSourceAndGloballyOrdersItsRows()
        {
            PublishesSealedReviewBundlesSetup.Run(s =>
            {
                PublicationResult result = s.Subject.Publish.PublishReview(s.Request(true), CancellationToken.None);
                Assert.Equal(PublicationStatus.Completed, result.Status); Assert.Equal(2, result.Publication.FileCount);
                FoundationAnswer header = s.Header(); Assert.Equal(PublicationReadStatus.Found, header.Status);
                Assert.Equal("exec-box", header.Header.Source.Binding.ExecutionId);
                Assert.Equal(s.Source.Manifest.Reference.ManifestDigest, header.Header.Publication.ManifestDigest);
                Assert.Equal("run-雪\uD800", header.Header.Spine.ExternalReferences.Run);
                PublicationPageAnswer rows = s.Page(result.Publication, PublishedReviewList.Timeline);
                Assert.Equal(PublicationPageStatus.Page, rows.Status); Assert.Equal(2, rows.Page.Timeline.Length);
                Assert.Equal(PublicationPageEnd.Complete, rows.Page.End); Assert.Null(rows.Page.Continuation);
                Assert.Equal(TimelineEntryKind.Lifecycle, rows.Page.Timeline[0].Kind);
                Assert.Equal(2, rows.Page.Timeline[0].Lifecycle.Revision); Assert.Equal("end", rows.Page.Timeline[0].Lifecycle.Identity);
                Assert.Equal(7002, rows.Page.Timeline[0].Lifecycle.Participant.Pid);
                Assert.Equal(5, rows.Page.Timeline[1].Command.Admission.Revision); Assert.Equal(8, rows.Page.Timeline[1].Command.Revision);
                Assert.Equal("command", rows.Page.Timeline[1].Command.Admission.Reference.AdmissionId);
                Assert.Equal("authored-雪\uD800", rows.Page.Timeline[1].Command.Admission.Meaning.AuthoredId);
                Assert.Equal(1, s.Tail.Begun); Assert.Equal(0, s.Tail.Open); Assert.True(s.Source.PayloadCalls > 0);
                Assert.Empty(Directory.GetDirectories(s.Root, ".staging-*"));
            });
        }
        [Fact]
        public void MissingSourceLedgerCreatesNoNamespace_AndAHealthyRetryCompletes()
        {
            PublishesSealedReviewBundlesSetup.Run(s =>
            {
                s.Source.MissingCommands = true;
                Assert.Equal(PublicationStatus.Unavailable, s.Subject.Publish.PublishReview(s.Request(), CancellationToken.None).Status);
                Assert.Equal(1, s.Source.UnqualifiedOpens);
                Assert.True(s.Source.Calls > 0); Assert.Empty(Directory.GetFileSystemEntries(s.Root)); Assert.Equal(0, s.Tail.Begun);
                s.Source.MissingCommands = false;
                Assert.Equal(PublicationStatus.Completed, s.Subject.Publish.PublishReview(s.Request(), CancellationToken.None).Status);
                Assert.Equal(2, s.Header().Header.Counts.Timeline); Assert.Equal(0, s.Tail.Open);
            });
        }
    }
}
