//◆ Scope: Checks bounded folder discovery, exact-execution lookup and partial-read observations.
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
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
        private static Readiness Ready()
        {
            return new Readiness(ReadinessKind.Published, ImmutableArray<PendingWorkReason>.Empty,
                ImmutableArray<PendingJob>.Empty, ReadinessUnavailable.None, null, null);
        }
        private static ReviewReadLimits Limits() { return new ReviewReadLimits(2, 16, 64, 65536, 16, 4096); }
        private static FolderPage Whole(params string[] names)
        {
            return new FolderPage(RecordReadStatus.Read, ImmutableArray.Create(names), names[names.Length - 1], true,
                ImmutableArray<string>.Empty);
        }
        private static ActivationRead Activated(ActivationSnapshot activation)
        {
            return new ActivationRead(RecordReadStatus.Read, RecordFault.None, activation, null);
        }
        //◆ Invariant:    A lookup that does not wait on the held read returns well inside this bound, and the bound
        //◆               stays below CannedActivationRecord.HoldBound so a waiting lookup is observed still held.
        private static readonly TimeSpan ProgressBound = TimeSpan.FromSeconds(10);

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
        //◆   Covers:     An exact execution selector with unrelated torn and damaged folders on both sides of the
        //◆               healthy target in one complete native page.
        //◆   Excludes:   Native enumeration, exercised by the Box locate cases.
        [Fact]
        public void LocateExecutions_AnswersAnExactSelectorAsAPage_WhenUnrelatedFoldersAreUnreadable()
        {
            CountedExecutionFolders folders = new CountedExecutionFolders(Whole("exec-a", "exec-b", "exec-c"));
            CannedActivationRecord record = new CannedActivationRecord();
            ActivationSnapshot target = Activation("exec-b", "run-1", "test-1", "attempt-1");
            record.Set("exec-a", new ActivationRead(RecordReadStatus.Incomplete, RecordFault.IncompleteTail, null, null));
            record.Set("exec-b", Activated(target));
            record.Set("exec-c", new ActivationRead(RecordReadStatus.Unavailable, RecordFault.Corrupt, null, null));
            CannedReadiness review = new CannedReadiness();
            Readiness ready = Ready();
            review.Set("exec-b", ready);
            ExecutionDiscovery discovery = new ExecutionDiscovery(Root(), folders, record, review, Limits());

            LocateAnswer answer = discovery.LocateExecutions(new LocateRequest(Root(),
                new ExecutionSelector("exec-b", null), 10, 65536, null, Cut()), CancellationToken.None);

            Assert.Equal(LocateStatus.Page, answer.Status);
            Assert.Equal(1, answer.Items.Length);
            Assert.Same(target.Binding, answer.Items[0].Binding);
            Assert.Same(target, answer.Items[0].Activation);
            Assert.Same(ready, answer.Items[0].Readiness);
            Assert.True(answer.UnreadableFolders.IsDefaultOrEmpty);
            Assert.True(answer.TraversalComplete);
            Assert.Null(answer.After);
            Assert.Equal(new[] { "exec-b" }, record.Asked());
        }

        //◆ Scope:
        //◆   Covers:     Two exact requests, one after the other, while an unrelated folder's header read sorts
        //◆               before the target and stays held.
        //◆   Excludes:   A held read of the target itself, which spends the target's own cut.
        //◆ Invariant:    The hold is released in finally, so a lookup that waits on it still ends.
        [Fact]
        public void LocateExecutions_ReturnsExactSelectors_WhileAnUnrelatedHeaderReadIsHeld()
        {
            CountedExecutionFolders folders = new CountedExecutionFolders(Whole("exec-a", "exec-b"), Whole("exec-a", "exec-b"));
            CannedActivationRecord record = new CannedActivationRecord();
            record.Set("exec-a", Activated(Activation("exec-a", "run-1", "test-1", "attempt-1")));
            record.Set("exec-b", Activated(Activation("exec-b", "run-1", "test-1", "attempt-2")));
            CannedReadiness review = new CannedReadiness();
            review.Set("exec-b", Ready());
            ExecutionDiscovery discovery = new ExecutionDiscovery(Root(), folders, record, review, Limits());
            LocateRequest request = new LocateRequest(Root(), new ExecutionSelector("exec-b", null), 10, 65536, null,
                Cut());

            Task<LocateAnswer> first;
            Task<LocateAnswer> second = null;
            bool firstReturned;
            bool secondReturned = false;
            using (ManualResetEventSlim release = new ManualResetEventSlim(false))
            {
                record.Hold("exec-a", release);
                first = Task.Run(() => discovery.LocateExecutions(request, CancellationToken.None));
                try
                {
                    firstReturned = first.Wait(ProgressBound);
                    if (firstReturned)
                    {
                        second = Task.Run(() => discovery.LocateExecutions(request, CancellationToken.None));
                        secondReturned = second.Wait(ProgressBound);
                    }
                }
                finally { release.Set(); }
                first.Wait(CannedActivationRecord.HoldBound);
                if (second != null) second.Wait(CannedActivationRecord.HoldBound);
            }

            Assert.True(firstReturned, "the exact lookup did not return while an unrelated header read was held");
            Assert.True(secondReturned, "a later exact lookup did not return while an unrelated header read was held");
            foreach (LocateAnswer answer in new[] { first.Result, second.Result })
            {
                Assert.Equal(LocateStatus.Page, answer.Status);
                Assert.Equal(1, answer.Items.Length);
                Assert.Equal("exec-b", answer.Items[0].Binding.ExecutionId);
                Assert.True(answer.TraversalComplete);
            }
            Assert.DoesNotContain("exec-a", record.Asked());
        }

        //◆ Scope:
        //◆   Covers:     The exact target's own torn, foreign, damaged and missing header answers, and the scripted
        //◆               refusal and unreachable data root Record can answer, for a target selected in uppercase.
        //◆   Excludes:   The real missing-root path; a root removed after startup admission has no arrangement.
        [Fact]
        public void LocateExecutions_DisclosesAnUnreadableOrForeignExactTargetAsPartial()
        {
            ActivationRead[] targetAnswers =
            {
                new ActivationRead(RecordReadStatus.Incomplete, RecordFault.IncompleteTail, null, null),
                new ActivationRead(RecordReadStatus.Refused, RecordFault.ForeignBinding, null, null),
                new ActivationRead(RecordReadStatus.Unavailable, RecordFault.Corrupt, null, null),
                new ActivationRead(RecordReadStatus.Refused, RecordFault.Invalid, null, null),
                new ActivationRead(RecordReadStatus.Unavailable, RecordFault.Unestablished, null, null),
                null,
            };
            foreach (ActivationRead targetAnswer in targetAnswers)
            {
                CountedExecutionFolders folders = new CountedExecutionFolders(Whole("exec-b"));
                CannedActivationRecord record = new CannedActivationRecord();
                record.Set("exec-b", targetAnswer);
                CannedReadiness review = new CannedReadiness();
                ExecutionDiscovery discovery = new ExecutionDiscovery(Root(), folders, record, review, Limits());

                LocateAnswer answer = discovery.LocateExecutions(new LocateRequest(Root(),
                    new ExecutionSelector("EXEC-B", null), 10, 65536, null, Cut()), CancellationToken.None);

                Assert.Equal(LocateStatus.Partial, answer.Status);
                Assert.Equal(0, answer.Items.Length);
                Assert.Equal(new[] { "exec-b" }, answer.UnreadableFolders);
                Assert.True(answer.TraversalComplete);
                Assert.Null(answer.After);
                Assert.Equal(0, review.OpenReviewCalls);
                Assert.Equal(new[] { "EXEC-B" }, record.Asked());
            }
        }

        //◆ Scope:
        //◆   Covers:     An exact selector Record gives no folder key, with and without a continuation.
        //◆   Excludes:   Record's own validation, proved at Record; this key is scripted.
        [Fact]
        public void LocateExecutions_ListsTheRequestedTextAndReadsNothing_WhenRecordGivesTheSelectorNoKey()
        {
            foreach (LocateContinuation after in new[] { null, new LocateContinuation("a", true) })
            {
                CannedActivationRecord record = new CannedActivationRecord();
                record.SetKey("Bad Id", null);
                record.Set("bad id", Activated(Activation("bad id", "run-1", "test-1", "attempt-1")));
                CannedReadiness review = new CannedReadiness();
                ExecutionDiscovery discovery = new ExecutionDiscovery(Root(), new CountedExecutionFolders(),
                    record, review, Limits());

                LocateAnswer answer = discovery.LocateExecutions(new LocateRequest(Root(),
                    new ExecutionSelector("Bad Id", null), 10, 65536, after, Cut()), CancellationToken.None);

                Assert.Equal(LocateStatus.Partial, answer.Status);
                Assert.Equal(0, answer.Items.Length);
                Assert.Equal(new[] { "Bad Id" }, answer.UnreadableFolders);
                Assert.True(answer.TraversalComplete);
                Assert.Null(answer.After);
                Assert.Empty(record.Asked());
                Assert.Equal(0, review.OpenReviewCalls);
            }
        }

        //◆ Scope:
        //◆   Covers:     A valid never-activated exact target selected through an ASCII case alias, and an exact
        //◆               target with no folder beside a healthy unrelated one.
        //◆   Excludes:   A folder whose Commands stream is missing, which Record also answers Absent.
        [Fact]
        public void LocateExecutions_KeepsTheNoActivationAndNotFoundAnswersForAnExactTarget()
        {
            StorageRoot root = Root();
            CannedActivationRecord record = new CannedActivationRecord();
            record.Set("exec-never", new ActivationRead(RecordReadStatus.NoActivation, RecordFault.None, null, null));
            record.Set("exec-a", Activated(Activation("exec-a", "run-1", "test-1", "attempt-1")));
            CannedReadiness review = new CannedReadiness();
            Readiness ready = Ready();
            review.Set("exec-never", ready);

            ExecutionDiscovery never = new ExecutionDiscovery(root, new CountedExecutionFolders(Whole("exec-never")),
                record, review, Limits());
            LocateAnswer found = never.LocateExecutions(new LocateRequest(root,
                new ExecutionSelector("EXEC-NEVER", null), 10, 65536, null, Cut()), CancellationToken.None);
            Assert.Equal(LocateStatus.Page, found.Status);
            Assert.Equal(1, found.Items.Length);
            Assert.Same(root, found.Items[0].Binding.Root);
            Assert.Equal("exec-never", found.Items[0].Binding.ExecutionId);
            Assert.Null(found.Items[0].Binding.ActivationId);
            Assert.Null(found.Items[0].Activation);
            Assert.Same(ready, found.Items[0].Readiness);
            Assert.True(found.UnreadableFolders.IsDefaultOrEmpty);
            Assert.True(found.TraversalComplete);
            Assert.Null(found.After);
            Assert.Equal(new[] { "EXEC-NEVER" }, record.Asked());

            ExecutionDiscovery absent = new ExecutionDiscovery(root, new CountedExecutionFolders(Whole("exec-a")),
                record, review, Limits());
            LocateAnswer notFound = absent.LocateExecutions(new LocateRequest(root,
                new ExecutionSelector("exec-z", null), 10, 65536, null, Cut()), CancellationToken.None);
            Assert.Equal(LocateStatus.Page, notFound.Status);
            Assert.Equal(0, notFound.Items.Length);
            Assert.True(notFound.UnreadableFolders.IsDefaultOrEmpty);
            Assert.True(notFound.TraversalComplete);
            Assert.Null(notFound.After);
        }

        //◆ Scope:
        //◆   Covers:     Continuations at the exact target, clean and not clean so far, and a case-aliased target
        //◆               that still sorts after the continuation.
        //◆   Excludes:   A continuation emitted by a cut-ended exact read, covered below.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Serve only names after the continuation, as the native folder page does.
        //◇   Because:    A canned page holding the target would let a whole-root walk return it again.
        [Fact]
        public void LocateExecutions_ReturnsNoExactItemAgain_WhenTheContinuationIsAtTheTarget()
        {
            foreach (bool clean in new[] { true, false })
            {
                CannedActivationRecord record = new CannedActivationRecord();
                record.Set("exec-b", Activated(Activation("exec-b", "run-1", "test-1", "attempt-1")));
                record.Set("exec-c", Activated(Activation("exec-c", "run-1", "test-1", "attempt-2")));
                CannedReadiness review = new CannedReadiness();
                ExecutionDiscovery discovery = new ExecutionDiscovery(Root(), new CountedExecutionFolders(Whole("exec-c")),
                    record, review, Limits());

                LocateAnswer answer = discovery.LocateExecutions(new LocateRequest(Root(),
                    new ExecutionSelector("exec-b", null), 10, 65536, new LocateContinuation("exec-b", clean), Cut()),
                    CancellationToken.None);

                Assert.Equal(clean ? LocateStatus.Page : LocateStatus.Partial, answer.Status);
                Assert.Equal(0, answer.Items.Length);
                Assert.True(answer.UnreadableFolders.IsDefaultOrEmpty);
                Assert.True(answer.TraversalComplete);
                Assert.Null(answer.After);
                Assert.DoesNotContain("exec-b", record.Asked());
            }

            CannedActivationRecord later = new CannedActivationRecord();
            later.Set("exec-c", Activated(Activation("exec-c", "run-1", "test-1", "attempt-2")));
            ExecutionDiscovery afterCursor = new ExecutionDiscovery(Root(), new CountedExecutionFolders(Whole("exec-c")),
                later, new CannedReadiness(), Limits());
            LocateAnswer stillAhead = afterCursor.LocateExecutions(new LocateRequest(Root(),
                new ExecutionSelector("EXEC-C", null), 10, 65536, new LocateContinuation("exec-b", true), Cut()),
                CancellationToken.None);
            Assert.Equal(LocateStatus.Page, stillAhead.Status);
            Assert.Equal(1, stillAhead.Items.Length);
            Assert.Equal("exec-c", stillAhead.Items[0].Binding.ExecutionId);
        }

        //◆ Scope:
        //◆   Covers:     Continuations that name the target in another ASCII case, as a traversal over a folder
        //◆               displayed in that case emits them, against lowercase, uppercase and mixed-case selectors.
        //◆   Excludes:   Ordering against a different name, covered by the continuation case above.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Pair each continuation with a selector spelled in a different case.
        //◇   Because:    Ordinal order puts lowercase after uppercase, so a cursor check by order alone reads the
        //◇               passed target again.
        [Fact]
        public void LocateExecutions_ReturnsNoExactItemAgain_WhenTheContinuationNamesTheTargetInAnotherCase()
        {
            string[][] pairs =
            {
                new[] { "EXEC-B", "exec-b" }, new[] { "Exec-b", "EXEC-B" }, new[] { "EXEC-B", "eXeC-b" },
            };
            foreach (string[] pair in pairs)
            {
                CannedActivationRecord record = new CannedActivationRecord();
                record.Set("exec-b", Activated(Activation("exec-b", "run-1", "test-1", "attempt-1")));
                CannedReadiness review = new CannedReadiness();
                ExecutionDiscovery discovery = new ExecutionDiscovery(Root(), new CountedExecutionFolders(),
                    record, review, Limits());

                LocateAnswer answer = discovery.LocateExecutions(new LocateRequest(Root(),
                    new ExecutionSelector(pair[1], null), 10, 65536, new LocateContinuation(pair[0], true), Cut()),
                    CancellationToken.None);

                Assert.True(answer.Items.Length == 0, "after " + pair[0] + " returned " + pair[1] + " again");
                Assert.Equal(LocateStatus.Page, answer.Status);
                Assert.True(answer.TraversalComplete);
                Assert.Null(answer.After);
                Assert.Empty(record.Asked());
                Assert.Equal(0, review.OpenReviewCalls);
            }
        }

        //◆ Scope:
        //◆   Covers:     Continuations past the target, as the folder walk the exact branch replaced emitted after
        //◆               returning the target and ending at a later folder, including a later name that only
        //◆               ordinal order places past the target.
        //◆   Excludes:   Emitting such a continuation; the exact branch now emits none.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Pair the key exec_1 with the continuation execa.
        //◇   Because:    Ordinal order puts '_' before 'a' but a case-insensitive order puts it after 'A', so a
        //◇               case-insensitive cursor check would read the passed target again.
        [Fact]
        public void LocateExecutions_ReturnsNoExactItemAgain_WhenAnEarlierWalkContinuationLiesPastTheTarget()
        {
            string[][] pairs =
            {
                new[] { "exec-b", "exec-a" }, new[] { "exec-b", "EXEC-A" }, new[] { "execa", "exec_1" },
                new[] { "execa", "EXEC_1" },
            };
            foreach (string[] pair in pairs)
            {
                CannedActivationRecord record = new CannedActivationRecord();
                string key = pair[1].ToLowerInvariant();
                record.Set(key, Activated(Activation(key, "run-1", "test-1", "attempt-1")));
                CannedReadiness review = new CannedReadiness();
                ExecutionDiscovery discovery = new ExecutionDiscovery(Root(), new CountedExecutionFolders(),
                    record, review, Limits());

                LocateAnswer answer = discovery.LocateExecutions(new LocateRequest(Root(),
                    new ExecutionSelector(pair[1], null), 10, 65536, new LocateContinuation(pair[0], true), Cut()),
                    CancellationToken.None);

                Assert.True(answer.Items.Length == 0, "after " + pair[0] + " returned " + pair[1] + " again");
                Assert.Equal(LocateStatus.Page, answer.Status);
                Assert.True(answer.TraversalComplete);
                Assert.Null(answer.After);
                Assert.Empty(record.Asked());
            }
        }

        //◆ Scope:        Cut end and withdrawal during the exact target's own header read, with and without a prior
        //◆               continuation.
        [Fact]
        public void LocateExecutions_KeepsThePriorContinuation_WhenTheExactTargetReadEnds()
        {
            CannedActivationRecord expiring = new CannedActivationRecord();
            expiring.Set("exec-b", new ActivationRead(RecordReadStatus.Expired, RecordFault.None, null, null));
            ExecutionDiscovery expired = new ExecutionDiscovery(Root(), new CountedExecutionFolders(Whole("exec-b")),
                expiring, new CannedReadiness(), Limits());
            LocateAnswer ended = expired.LocateExecutions(new LocateRequest(Root(),
                new ExecutionSelector("exec-b", null), 10, 65536, new LocateContinuation("exec-a", true), Cut()),
                CancellationToken.None);
            Assert.Equal(LocateStatus.Expired, ended.Status);
            Assert.Equal(0, ended.Items.Length);
            Assert.False(ended.TraversalComplete);
            Assert.NotNull(ended.After);
            Assert.Equal("exec-a", ended.After.AfterFolder);
            Assert.True(ended.After.CleanSoFar);

            CannedActivationRecord withdrawing = new CannedActivationRecord();
            withdrawing.Set("exec-b", new ActivationRead(RecordReadStatus.Cancelled, RecordFault.None, null, null));
            ExecutionDiscovery cancelled = new ExecutionDiscovery(Root(), new CountedExecutionFolders(Whole("exec-b")),
                withdrawing, new CannedReadiness(), Limits());
            LocateAnswer withdrawn = cancelled.LocateExecutions(new LocateRequest(Root(),
                new ExecutionSelector("exec-b", null), 10, 65536, null, Cut()), CancellationToken.None);
            Assert.Equal(LocateStatus.Cancelled, withdrawn.Status);
            Assert.Equal(0, withdrawn.Items.Length);
            Assert.False(withdrawn.TraversalComplete);
            Assert.Null(withdrawn.After);
        }

        //◆ Scope:        Run-only, test-only and attempt-only selectors over one page holding an unreadable folder.
        [Fact]
        public void LocateExecutions_TraversesAndDisclosesUnreadableFolders_ForEachExternalReferenceSelector()
        {
            ExternalReferences[] selectors =
            {
                new ExternalReferences("run-1", null, null),
                new ExternalReferences(null, "test-1", null),
                new ExternalReferences(null, null, "attempt-2"),
            };
            string[][] expected = { new[] { "exec-a", "exec-c" }, new[] { "exec-a", "exec-c" }, new[] { "exec-c" } };
            for (int s = 0; s < selectors.Length; s++)
            {
                CannedActivationRecord record = new CannedActivationRecord();
                record.Set("exec-a", Activated(Activation("exec-a", "run-1", "test-1", "attempt-1")));
                record.Set("exec-b", new ActivationRead(RecordReadStatus.Incomplete, RecordFault.IncompleteTail, null, null));
                record.Set("exec-c", Activated(Activation("exec-c", "run-1", "test-1", "attempt-2")));
                ExecutionDiscovery discovery = new ExecutionDiscovery(Root(),
                    new CountedExecutionFolders(Whole("exec-a", "exec-b", "exec-c")), record, new CannedReadiness(), Limits());

                LocateAnswer answer = discovery.LocateExecutions(new LocateRequest(Root(),
                    new ExecutionSelector(null, selectors[s]), 10, 65536, null, Cut()), CancellationToken.None);

                Assert.Equal(LocateStatus.Partial, answer.Status);
                Assert.Equal(expected[s].Length, answer.Items.Length);
                for (int i = 0; i < expected[s].Length; i++)
                    Assert.Equal(expected[s][i], answer.Items[i].Binding.ExecutionId);
                Assert.Equal(new[] { "exec-b" }, answer.UnreadableFolders);
                Assert.True(answer.TraversalComplete);
                Assert.Equal(new[] { "exec-a", "exec-b", "exec-c" }, record.Asked());
            }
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
