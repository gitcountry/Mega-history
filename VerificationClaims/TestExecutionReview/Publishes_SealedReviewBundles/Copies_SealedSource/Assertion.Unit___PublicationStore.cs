// ◆ Cases for PublicationStore: inert construction; its stage, verify, rename, failure-record and read cases are owed.
using System;
using System.IO;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles.Copies_SealedSource;
using Xunit;

namespace Mega.Tests.TestExecutionReview.Publishes_SealedReviewBundles.Copies_SealedSource
{
    public sealed class PublicationStoreUnitTest
    {
        // [Constraint] Every runtime root builds the store while composing its records, so construction touches
        //   neither the publication root nor the write authority.
        [Fact]
        public void Construct_CreatesNoRootAndBeginsNoTail_WhenTheRootDoesNotExist()
        {
            string root = Path.Combine(Path.GetTempPath(), "ssc-ctor-" + Guid.NewGuid().ToString("N"));
            var tail = new RecordingExecutionWriteTail();

            var store = new PublicationStore(root, tail, TimeProvider.System);

            Assert.NotNull(store);
            Assert.False(Directory.Exists(root));
            Assert.False(File.Exists(root));
            Assert.Empty(tail.Begun);
        }
    }
}
