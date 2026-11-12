//◆ Scope: Checks bounded folder discovery and partial-read observations.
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

        //◆ Scope:        Count the folder and header asks through controlled ports, including a refusal before any ask.
        [Fact]
        public void LocateExecutions_BoundsFolderWorkAndPreservesActualPartialTraversal()
        {
            //◆ Invariant:    The configured source limits bound each ask even when the caller's output limits are
            //◆               larger.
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

            Assert.Equal(LocateStatus.Partial, answer.Status);
            Assert.Equal(2, answer.Items.Length);
            Assert.Equal("exec-a", answer.Items[0].Binding.ExecutionId);
            Assert.Equal("exec-c", answer.Items[1].Binding.ExecutionId);
            Assert.Same(ready, answer.Items[0].Readiness);
            Assert.Equal(1, answer.UnreadableFolders.Length);
            Assert.Equal("exec-b", answer.UnreadableFolders[0]);
            Assert.True(answer.TraversalComplete);
            Assert.Null(answer.After);

            Assert.Equal(2, folders.Reads);
            Assert.True(folders.LargestItemsAsked <= limits.SourcePageFacts);
            Assert.True(folders.LargestBytesAsked <= limits.SourcePageBytes);
            Assert.Equal(3, record.DiscoverCalls);
            Assert.Equal(2, review.OpenReviewCalls);

            CountedExecutionFolders untouched = new CountedExecutionFolders();
            ExecutionDiscovery invalid = new ExecutionDiscovery(Root(), untouched, record, review, limits);
            LocateAnswer refused = invalid.LocateExecutions(
                new LocateRequest(Root(), anyAttempt, 0, 65536, null, Cut()), CancellationToken.None);
            Assert.Equal(LocateStatus.Refused, refused.Status);
            Assert.True(refused.Items.IsDefault);
            Assert.Equal(0, untouched.Reads);
        }

        //◆ Scope:
        //◆   Covers:     Expire one header read after a valid prior cursor. Feed back the cursor on a fresh cut.
        //◆   Excludes:   Expiry of the native folder page itself.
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

            LocateAnswer firstAnswer = discovery.LocateExecutions(
                new LocateRequest(Root(), anyAttempt, 10, 65536, null, Cut()), CancellationToken.None);
            Assert.Equal(LocateStatus.Expired, firstAnswer.Status);
            Assert.Equal(1, firstAnswer.Items.Length);
            Assert.Equal("exec-a", firstAnswer.Items[0].Binding.ExecutionId);
            Assert.NotNull(firstAnswer.After);
            Assert.Equal("exec-a", firstAnswer.After.AfterFolder);

            record.Set("exec-b", new ActivationRead(RecordReadStatus.Read, RecordFault.None,
                Activation("exec-b", "run-1", "test-1", "attempt-2"), null));
            LocateAnswer retried = discovery.LocateExecutions(
                new LocateRequest(Root(), anyAttempt, 10, 65536, firstAnswer.After, Cut()), CancellationToken.None);
            Assert.Equal(LocateStatus.Page, retried.Status);
            Assert.Equal(1, retried.Items.Length);
            Assert.Equal("exec-b", retried.Items[0].Binding.ExecutionId);
            Assert.True(retried.TraversalComplete);
        }

        //◆ Scope:
        //◆   Covers:     A native page that stops before reading (here, Unavailable) carries its own tentative,
        //◆               unexamined AfterFolder. Discovery must keep the last name actually passed through
        //◆               DiscoverActivation instead, then a healthy retry over that preserved key must still reach
        //◆               the tentative name rather than skip it forever.
        //◆   Excludes:   Expiry of an individual header read, covered above.
        [Fact]
        public void LocateExecutions_PreservesTheLastCommittedKeyWhenANativePageStopsBeforeReadingAndRetryReachesTheSkippedName()
        {
            FolderPage committed = new FolderPage(RecordReadStatus.Read,
                ImmutableArray.Create("exec-a"), "exec-a", false, ImmutableArray<string>.Empty);
            //◆ Invariant:    "exec-z" here is a tentative native candidate never offered to DiscoverActivation; its
            //◆               presence in Names, not just AfterFolder, proves the branch stops before examining it.
            FolderPage uncommittedStop = new FolderPage(RecordReadStatus.Unavailable,
                ImmutableArray.Create("exec-z"), "exec-z", false, ImmutableArray<string>.Empty);
            //◆ Invariant:    "exec-zz" (not an earlier name like "exec-c") keeps this page in the ordinal order a
            //◆               healthy native page actually returns after "exec-z".
            FolderPage retryPage = new FolderPage(RecordReadStatus.Read,
                ImmutableArray.Create("exec-z", "exec-zz"), "exec-zz", true, ImmutableArray<string>.Empty);
            CountedExecutionFolders folders = new CountedExecutionFolders(committed, uncommittedStop, retryPage);

            CannedActivationRecord record = new CannedActivationRecord();
            record.Set("exec-a", new ActivationRead(RecordReadStatus.Read, RecordFault.None,
                Activation("exec-a", "run-1", "test-1", "attempt-1"), null));
            record.Set("exec-z", new ActivationRead(RecordReadStatus.Read, RecordFault.None,
                Activation("exec-z", "run-1", "test-1", "attempt-2"), null));
            record.Set("exec-zz", new ActivationRead(RecordReadStatus.Read, RecordFault.None,
                Activation("exec-zz", "run-1", "test-1", "attempt-3"), null));

            CannedReadiness review = new CannedReadiness();
            Readiness ready = new Readiness(ReadinessKind.Published, ImmutableArray<PendingWorkReason>.Empty,
                ImmutableArray<PendingJob>.Empty, ReadinessUnavailable.None, null, null);
            review.Set("exec-a", ready);
            review.Set("exec-z", ready);
            review.Set("exec-zz", ready);

            ReviewReadLimits limits = new ReviewReadLimits(2, 16, 64, 65536, 16, 4096);
            ExecutionDiscovery discovery = new ExecutionDiscovery(Root(), folders, record, review, limits);
            ExecutionSelector anyAttempt = new ExecutionSelector(null, new ExternalReferences("run-1", "test-1", null));

            LocateAnswer firstAnswer = discovery.LocateExecutions(
                new LocateRequest(Root(), anyAttempt, 10, 65536, null, Cut()), CancellationToken.None);
            Assert.Equal(LocateStatus.Unavailable, firstAnswer.Status);
            Assert.Equal(1, firstAnswer.Items.Length);
            Assert.Equal("exec-a", firstAnswer.Items[0].Binding.ExecutionId);
            //◆ Invariant:    The emitted cursor is the last committed name, never the uncommitted page's own
            //◆               tentative "exec-z".
            Assert.NotNull(firstAnswer.After);
            Assert.Equal("exec-a", firstAnswer.After.AfterFolder);
            Assert.Equal(1, record.DiscoverCalls);

            LocateAnswer retried = discovery.LocateExecutions(
                new LocateRequest(Root(), anyAttempt, 10, 65536, firstAnswer.After, Cut()), CancellationToken.None);
            Assert.Equal(LocateStatus.Page, retried.Status);
            Assert.Equal(2, retried.Items.Length);
            Assert.Equal("exec-z", retried.Items[0].Binding.ExecutionId);
            Assert.Equal("exec-zz", retried.Items[1].Binding.ExecutionId);
            Assert.True(retried.TraversalComplete);
            Assert.Equal(3, record.DiscoverCalls);
        }

        //◆ Scope:
        //◆   Covers:     No name has yet been committed to the cursor when the very first header read expires.
        //◆   Excludes:   Expiry after at least one name is already committed, covered above.
        [Fact]
        public void LocateExecutions_EmitsNoContinuationWhenExpiryPrecedesAnyCommittedName()
        {
            FolderPage first = new FolderPage(RecordReadStatus.Read,
                ImmutableArray.Create("exec-a"), "exec-a", true, ImmutableArray<string>.Empty);
            CountedExecutionFolders folders = new CountedExecutionFolders(first);

            CannedActivationRecord record = new CannedActivationRecord();
            record.Set("exec-a", new ActivationRead(RecordReadStatus.Expired, RecordFault.None, null, null));

            CannedReadiness review = new CannedReadiness();
            ReviewReadLimits limits = new ReviewReadLimits(2, 16, 64, 65536, 16, 4096);
            ExecutionDiscovery discovery = new ExecutionDiscovery(Root(), folders, record, review, limits);
            ExecutionSelector anyAttempt = new ExecutionSelector(null, new ExternalReferences("run-1", "test-1", null));

            LocateAnswer answer = discovery.LocateExecutions(
                new LocateRequest(Root(), anyAttempt, 10, 65536, null, Cut()), CancellationToken.None);

            Assert.Equal(LocateStatus.Expired, answer.Status);
            Assert.Equal(0, answer.Items.Length);
            Assert.Null(answer.After);
        }

        //◆ Scope:
        //◆   Covers:     Through the native folder mechanism, omit private leading-dot folders and retain an invalid
        //◆               ordinary name.
        //◆   Excludes:   A protocol retry from that invalid name.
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
                //◆ Precondition: Use a cut from the same system clock as the native folder owner.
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

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use accented folder names in the byte-bound control.
        //◇   Because:    Their two-byte UTF-8 encoding distinguishes a byte allowance from a character count.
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
