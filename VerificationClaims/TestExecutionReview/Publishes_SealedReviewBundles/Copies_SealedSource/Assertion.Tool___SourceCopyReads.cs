// ◆ Actual selected-page courses in the local source-copy arrangement retain cursor custody through each return.
using System.Threading;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;
using Xunit;

namespace Mega.Tests.TestExecutionReview.Publishes_SealedReviewBundles.Copies_SealedSource
{
    public sealed class SourceCopyReadsToolTest
    {
        [Fact]
        public void SelectedPageCourses_ReleaseIssuedCursors_AndKeepEveryOriginalIndexRowReadable()
        {
            using (var source = new SourceCopy())
            {
                bool failed = true;
                try
                {
                    PublicationResult published = source.Copy.PublishReview(source.Request(), CancellationToken.None);
                    Assert.Equal(PublicationStatus.Completed, published.Status);
                    Assert.Equal(5, source.Index.Length);
                    for (int from = 0; from < source.Index.Length; from++)
                    {
                        PublicationPageAnswer answer = source.Page(published.Publication, PublishedReviewList.Index,
                            from, items: 1);
                        Assert.Equal(PublicationPageStatus.Page, answer.Status);
                        Assert.Equal(from, answer.Page.FromIndex);
                        Assert.Equal(PublishedReviewList.Index, answer.Page.List);
                        Assert.Equal(published.Publication.ManifestDigest, answer.Page.Publication.ManifestDigest);
                        Assert.Equal(source.Index[from].Item.ItemId, Assert.Single(answer.Page.Index).Item.ItemId);
                        Assert.Equal(from == source.Index.Length - 1 ? PublicationPageEnd.Complete : PublicationPageEnd.More,
                            answer.Page.End);
                        if (from == source.Index.Length - 1) Assert.Null(answer.Page.Continuation);
                        else Assert.NotNull(answer.Page.Continuation);
                        Assert.Equal<string>(ReviewFieldView.Of(source.Index[from]), ReviewFieldView.Of(answer.Page.Index[0]));
                    }
                    FoundationAnswer healthy = source.Header();
                    Assert.Equal(PublicationReadStatus.Found, healthy.Status);
                    Assert.Equal(5, healthy.Header.Counts.Index);
                    Assert.Equal(published.Publication.FoundationFile.Sha256, healthy.Header.Publication.FoundationFile.Sha256);
                    failed = false;
                }
                finally { if (failed) source.Root.Preserve(); }
            }
        }
    }
}
