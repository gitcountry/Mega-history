//◆ Checks bounded folder discovery and partial-read observations.
//◆ Best-known arts: counted-work testing; controlled failure injection.
//◇ Minimal sufficiency: The actual folder port needs no catalog, global fixture or public counter.
using System;
using System.IO;
using System.Threading;
using System.Collections.Immutable;
using Xunit;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionReview.Serves_ReviewReads;
using Mega.TestExecutionReview.Serves_ReviewReads.Locates_Executions;

namespace Mega.Tests.TestExecutionReview.Serves_ReviewReads.Locates_Executions
{
    public sealed class ExecutionDiscoveryTest
    {
        private static StorageRoot Root() { return new StorageRoot("C:/MW/t/rd14/locate-root"); }
        private static MonotonicCut Cut() { return new MonotonicCut(0L, TimeSpan.FromSeconds(30)); }
        private static ObservationTime At(long tick)
        {
            DateTimeOffset epoch = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
            return new ObservationTime("Test", true, tick, tick, Disposition.Observed, epoch, epoch, TimeShape.Point, TimeSpan.Zero);
        }
        private static ActivationSnapshot Activation(string executionId, string run, string test, string attempt)
        {
            ExecutionBinding binding = new ExecutionBinding(Root(), executionId, "act-1");
            return new ActivationSnapshot(binding, "invocation-1", new ExternalReferences(run, test, attempt),
                new LifecycleSettings(TimeSpan.FromMinutes(5), false, 3, false), null, null, null, null, At(1), 1L, "meaning-1");
        }

        //◆ Count the reached folder/read port; healthy admitted traversal and over-limit/failing input stay distinct.
        [Fact]
        public void LocateExecutions_BoundsFolderWorkAndPreservesActualPartialTraversal()
        {
            //◆ Two native pages: the configured profile's own SourcePageFacts/SourcePageBytes bound each ask,
            //◆ never the caller's larger MaximumItems/MaximumBytes.
            FolderPage first = new FolderPage(RecordReadStatus.Read,
                ImmutableArray.Create("exec-a", "exec-b"), "exec-b", false, ImmutableArray<string>.Empty);
            FolderPage second = new FolderPage(RecordReadStatus.Read,
                ImmutableArray.Create("exec-c"), "exec-c", true, ImmutableArray<string>.Empty);
            CountedExecutionFolders folders = new CountedExecutionFolders(first, second);

            CannedActivationRecord record = new CannedActivationRecord();
            record.Set("exec-a", new ActivationRead(RecordReadStatus.Read, RecordFault.None,
                Activation("exec-a", "run-1", "test-1", "attempt-1"), null));
            record.Set("exec-b", new ActivationRead(RecordReadStatus.Incomplete, RecordFault.IncompleteTail, null, null));
            record.Set("exec-c", new ActivationRead(RecordReadStatus.Read, RecordFault.None,
                Activation("exec-c", "run-1", "test-1", "attempt-2"), null));

            CannedReadiness review = new CannedReadiness();
            Readiness ready = new Readiness(ReadinessKind.Published, ImmutableArray<PendingWorkReason>.Empty,
                ImmutableArray<PendingJob>.Empty, ReadinessUnavailable.None, null, null);
            review.Set("exec-a", ready);
            review.Set("exec-c", ready);

            ReviewReadLimits limits = new ReviewReadLimits(2, 16, 64, 65536, 2, 4096);
            ExecutionDiscovery discovery = new ExecutionDiscovery(Root(), folders, record, review, limits);

            ExecutionSelector anyAttempt = new ExecutionSelector(null, new ExternalReferences("run-1", "test-1", null));
            LocateRequest request = new LocateRequest(Root(), anyAttempt, 10, 65536, null, Cut());
            LocateAnswer answer = discovery.LocateExecutions(request, CancellationToken.None);

            //◆ Both matching occurrences are found, in traversal order; the unreadable one is disclosed, not
            //◆ silently absent, and the overall answer is Partial because of it.
            Assert.Equal(LocateStatus.Partial, answer.Status);
            Assert.Equal(2, answer.Items.Length);
            Assert.Equal("exec-a", answer.Items[0].Binding.ExecutionId);
            Assert.Equal("exec-c", answer.Items[1].Binding.ExecutionId);
            Assert.Same(ready, answer.Items[0].Readiness);
            Assert.Equal(1, answer.UnreadableFolders.Length);
            Assert.Equal("exec-b", answer.UnreadableFolders[0]);
            Assert.True(answer.TraversalComplete);
            Assert.Null(answer.After);

            //◆ The native folder port was asked exactly twice -- once per configured page -- and never with a
            //◆ bound larger than the configured profile itself states.
            Assert.Equal(2, folders.Reads);
            Assert.True(folders.LargestItemsAsked <= limits.SourcePageFacts);
            Assert.True(folders.LargestBytesAsked <= limits.SourcePageBytes);
            Assert.Equal(3, record.DiscoverCalls);
            Assert.Equal(2, review.OpenReviewCalls);

            //◆ Over-limit/failing input is refused outright and never reaches the folder port at all, staying
            //◆ distinct from the healthy admitted traversal above.
            CountedExecutionFolders untouched = new CountedExecutionFolders();
            ExecutionDiscovery invalid = new ExecutionDiscovery(Root(), untouched, record, review, limits);
            LocateAnswer refused = invalid.LocateExecutions(
                new LocateRequest(Root(), anyAttempt, 0, 65536, null, Cut()), CancellationToken.None);
            Assert.Equal(LocateStatus.Refused, refused.Status);
            Assert.True(refused.Items.IsDefault);
            Assert.Equal(0, untouched.Reads);
        }

        //◆ A per-name cut-ended read never advances the cursor past that name: the prior cursor is retained so a
        //◆ fresh retry still reaches it, distinct from the native page-level Expired/Cancelled case above.
        [Fact]
        public void LocateExecutions_RetainsCursorOnCutEndedNameAndRetryReachesIt()
        {
            FolderPage first = new FolderPage(RecordReadStatus.Read,
                ImmutableArray.Create("exec-a", "exec-b"), "exec-b", true, ImmutableArray<string>.Empty);
            FolderPage retry = new FolderPage(RecordReadStatus.Read,
                ImmutableArray.Create("exec-b"), "exec-b", true, ImmutableArray<string>.Empty);
            CountedExecutionFolders folders = new CountedExecutionFolders(first, retry);

            CannedActivationRecord record = new CannedActivationRecord();
            record.Set("exec-a", new ActivationRead(RecordReadStatus.Read, RecordFault.None,
                Activation("exec-a", "run-1", "test-1", "attempt-1"), null));
            record.Set("exec-b", new ActivationRead(RecordReadStatus.Expired, RecordFault.None, null, null));

            CannedReadiness review = new CannedReadiness();
            Readiness ready = new Readiness(ReadinessKind.Published, ImmutableArray<PendingWorkReason>.Empty,
                ImmutableArray<PendingJob>.Empty, ReadinessUnavailable.None, null, null);
            review.Set("exec-a", ready);
            review.Set("exec-b", ready);

            ReviewReadLimits limits = new ReviewReadLimits(2, 16, 64, 65536, 16, 4096);
            ExecutionDiscovery discovery = new ExecutionDiscovery(Root(), folders, record, review, limits);
            ExecutionSelector anyAttempt = new ExecutionSelector(null, new ExternalReferences("run-1", "test-1", null));

            //◆ The first read's own cut ends exactly on exec-b: the answer discloses Expired, matches exec-a, and
            //◆ the returned cursor is still exec-a -- never exec-b, which was never actually examined to completion.
            LocateAnswer firstAnswer = discovery.LocateExecutions(
                new LocateRequest(Root(), anyAttempt, 10, 65536, null, Cut()), CancellationToken.None);
            Assert.Equal(LocateStatus.Expired, firstAnswer.Status);
            Assert.Equal(1, firstAnswer.Items.Length);
            Assert.Equal("exec-a", firstAnswer.Items[0].Binding.ExecutionId);
            Assert.NotNull(firstAnswer.After);
            Assert.Equal("exec-a", firstAnswer.After.AfterFolder);

            //◆ A fresh retry from that exact cursor, with exec-b's own read now actually surviving the cut, still
            //◆ reaches exec-b -- the earlier cut-ended attempt never made it permanently unreachable.
            record.Set("exec-b", new ActivationRead(RecordReadStatus.Read, RecordFault.None,
                Activation("exec-b", "run-1", "test-1", "attempt-2"), null));
            LocateAnswer retried = discovery.LocateExecutions(
                new LocateRequest(Root(), anyAttempt, 10, 65536, firstAnswer.After, Cut()), CancellationToken.None);
            Assert.Equal(LocateStatus.Page, retried.Status);
            Assert.Equal(1, retried.Items.Length);
            Assert.Equal("exec-b", retried.Items[0].Binding.ExecutionId);
            Assert.True(retried.TraversalComplete);
        }

        //◆ A leading-dot folder is this host's own private namespace, never a recorded execution: it must
        //◆  never surface in a page, while an ordinary, differently-invalid name is still retained so a later
        //◆  stage can disclose it as an honest unreadable gap, not silently dropped here too.
        [Fact]
        public void Read_OmitsLeadingDotPrivateNamespaceFoldersButRetainsOtherNames()
        {
            string root = Path.Combine(Path.GetTempPath(), "mi31-locate-dot-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                Directory.CreateDirectory(Path.Combine(root, ".private"));
                Directory.CreateDirectory(Path.Combine(root, "exec-a"));
                Directory.CreateDirectory(Path.Combine(root, "not a valid execution id"));

                ExecutionFolders folders = new ExecutionFolders(TimeProvider.System);
                //◆ This native case's cut must read elapsed from the SAME TimeProvider.System folders itself
                //◆  uses, not the controlled-clock cases' fixed zero entry timestamp.
                MonotonicCut cut = new MonotonicCut(TimeProvider.System.GetTimestamp(), TimeSpan.FromSeconds(30));
                FolderPage page = folders.Read(new StorageRoot(root), null, 10, 65536, cut, CancellationToken.None);

                Assert.Equal(RecordReadStatus.Read, page.Status);
                Assert.DoesNotContain(".private", page.Names);
                Assert.Contains("exec-a", page.Names);
                Assert.Contains("not a valid execution id", page.Names);
            }
            finally
            {
                Directory.Delete(root, true);
            }
        }

        //◆ é and ê cost two UTF-8 bytes per character, so only a name built from them -- never a plain ASCII
        //◆  one, where each character is already one byte -- can tell a byte bound from a character bound apart.
        [Fact]
        public void Read_BoundsByUtf8BytesNotCharactersAndRetryReachesEachNameWhole()
        {
            string root = Path.Combine(Path.GetTempPath(), "mi31-locate-bytes-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                Directory.CreateDirectory(Path.Combine(root, "a"));
                Directory.CreateDirectory(Path.Combine(root, "é"));
                Directory.CreateDirectory(Path.Combine(root, "ê"));

                ExecutionFolders folders = new ExecutionFolders(TimeProvider.System);
                StorageRoot storage = new StorageRoot(root);

                FolderPage first = folders.Read(storage, null, 10, 2,
                    new MonotonicCut(TimeProvider.System.GetTimestamp(), TimeSpan.FromSeconds(30)), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, first.Status);
                Assert.Equal(new[] { "a" }, first.Names);
                Assert.Equal("a", first.AfterFolder);
                Assert.False(first.Complete);

                FolderPage second = folders.Read(storage, first.AfterFolder, 10, 2,
                    new MonotonicCut(TimeProvider.System.GetTimestamp(), TimeSpan.FromSeconds(30)), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, second.Status);
                Assert.Equal(new[] { "é" }, second.Names);
                Assert.Equal("é", second.AfterFolder);
                Assert.False(second.Complete);

                FolderPage third = folders.Read(storage, second.AfterFolder, 10, 2,
                    new MonotonicCut(TimeProvider.System.GetTimestamp(), TimeSpan.FromSeconds(30)), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, third.Status);
                Assert.Equal(new[] { "ê" }, third.Names);
                Assert.Equal("ê", third.AfterFolder);
                Assert.True(third.Complete);
            }
            finally
            {
                Directory.Delete(root, true);
            }
        }
    }
}
