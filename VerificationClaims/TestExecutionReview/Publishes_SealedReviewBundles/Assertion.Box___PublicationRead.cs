// ◆ The actual public read composition is portable and retains original unknown summary beside known use pages.
using System.Threading;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;
using Xunit;
namespace Mega.Tests.TestExecutionReview.Publishes_SealedReviewBundles
{
    public sealed class PublicationReadBoxTest
    {
        [Fact]
        public void PortableReadsRetainOriginalNullSummaryWithQualifiedEmptyUses_AfterTheSourceIsGone()
        {
            PublishesSealedReviewBundlesSetup.Run(s =>
            {
                PublicationResult result = s.Subject.Publish.PublishReview(s.Request(), CancellationToken.None);
                Assert.Equal(PublicationStatus.Completed, result.Status); int calls = s.Source.Calls;
                s.Source.FailIfRead = true;
                Assert.Equal(PublicationReadStatus.Found, s.Header().Status);
                PublicationPageAnswer index = s.Page(result.Publication, PublishedReviewList.Index);
                Assert.Equal(PublicationPageStatus.Page, index.Status); Assert.Null(Assert.Single(index.Page.Index).UseSummary);
                Assert.Equal(PublicationPageEnd.Complete, index.Page.End); Assert.Null(index.Page.Continuation);
                PublicationPageAnswer uses = s.Page(result.Publication, PublishedReviewList.ItemUses, true);
                Assert.Equal(PublicationPageStatus.Page, uses.Status); Assert.Equal(PublicationPageEnd.Complete, uses.Page.End); Assert.Empty(uses.Page.ItemUses);
                Assert.False(uses.Page.ItemUses.IsDefault); Assert.Null(uses.Page.Continuation);
                PayloadAnswer payload = s.Subject.Read.ReadPublishedPayload(new PayloadRequest(s.Source.Binding, s.Source.Item, 0, 1, s.Cut()), CancellationToken.None);
                Assert.Equal(PayloadStatus.Bytes, payload.Status); Assert.Equal((byte)42, Assert.Single(payload.Bytes));
                Assert.Equal(s.Source.Item.Length, payload.TotalLength); Assert.Equal(s.Source.Item.Sha256, payload.Sha256);
                Assert.Equal(PublicationStatus.Existing, s.Subject.Publish.PublishReview(s.Request(), CancellationToken.None).Status);
                Assert.Equal(calls, s.Source.Calls); Assert.Equal(0, s.Tail.Open);
            });
        }
    }
}
