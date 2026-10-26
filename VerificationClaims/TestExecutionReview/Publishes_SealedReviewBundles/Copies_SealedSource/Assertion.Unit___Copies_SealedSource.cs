// ◆ Cases for Copies_SealedSource: inert construction of the copy and of its factory wiring; publication and read
//   cases are owed.
using System;
using System.IO;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles.Copies_SealedSource;
using Xunit;

namespace Mega.Tests.TestExecutionReview.Publishes_SealedReviewBundles.Copies_SealedSource
{
    // [Constraint] Owed: recovered Storage uncertainty later publishes without Failed; confirmed expected
    //   missing/count/digest mismatch records definitive failure; payload and pinned-series reasons survive published
    //   reads; closure scope/target survives sealed timeline with unordered-time disclosure.
    public sealed class Copies_SealedSourceUnitTest
    {
        [Fact]
        public void Construct_CallsNoCollaborator()
        {
            var evidence = new RecordingEvidenceRead();
            var projection = new RecordingProjectionRules();
            var store = new RecordingPublicationStore();

            var copy = new VerifiedSourceCopy(evidence, projection, store);

            Assert.NotNull(copy);
            Assert.Empty(evidence.Calls);
            Assert.Empty(projection.Derived);
            Assert.Empty(store.Calls);
        }

        // [Constraint] UnitFactory.Create is the path every runtime root takes: one copy offered as both publication
        //   and read, built over a store that has not touched its root or the write authority.
        [Fact]
        public void Create_OffersOneCopyAsPublishAndRead_WithoutTouchingRootOrCollaborators()
        {
            string root = Path.Combine(Path.GetTempPath(), "ssc-factory-" + Guid.NewGuid().ToString("N"));
            var evidence = new RecordingEvidenceRead();
            var projection = new RecordingProjectionRules();
            var tail = new RecordingExecutionWriteTail();

            UnitFactory.Create(evidence, projection, root, tail, TimeProvider.System, out IReviewPublication publish, out IPublicationRead read);

            Assert.IsType<VerifiedSourceCopy>(publish);
            Assert.Same(publish, read);
            Assert.False(Directory.Exists(root));
            Assert.Empty(evidence.Calls);
            Assert.Empty(projection.Derived);
            Assert.Empty(tail.Begun);
        }
    }
}
