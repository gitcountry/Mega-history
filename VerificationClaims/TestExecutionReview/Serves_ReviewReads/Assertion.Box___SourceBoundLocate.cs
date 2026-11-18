//◆ Scope: Checks exact execution occurrence lookup and honest traversal coverage.
using System;
using System.IO;
using System.Threading;
using Xunit;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionReview.Serves_ReviewReads;

namespace Mega.Tests.TestExecutionReview.Serves_ReviewReads
{
    public sealed class SourceBoundLocateTest
    {
        //◆ Scope:        Inject assertion and retirement failures; retain their diagnostic root and check every exit.
        [Fact]
        public void LocateWaitRoot_AttemptsEveryRegisteredRetirementAndPreservesAssertionAndCleanupFailures()
        {
            LocateWaitRoot root = new LocateWaitRoot("cleanup-failures");
            InvalidOperationException primary = new InvalidOperationException("injected assertion");
            CleanupRetirement throwing = new CleanupRetirement(ReaderCloseStatus.Retired,
                new InvalidOperationException("injected retirement"));
            CleanupRetirement owing = new CleanupRetirement(ReaderCloseStatus.Owed);
            CleanupRetirement healthy = new CleanupRetirement(ReaderCloseStatus.Retired);
            AggregateException answer = Assert.Throws<AggregateException>(() => root.Run(owned =>
            {
                owned.RegisterRetirements(new IReviewRetirement[] { throwing, owing, healthy });
                throw primary;
            }));
            Assert.Same(primary, answer.InnerExceptions[0]);
            Assert.Contains("injected retirement", answer.InnerExceptions[1].Message);
            Assert.Contains("Owed", answer.InnerExceptions[1].Message);
            Assert.Equal(1, throwing.Calls);
            Assert.Equal(1, owing.Calls);
            Assert.Equal(1, healthy.Calls);
        }

        //◆ Scope:        Classify an actual file used as the folder root; keep absent and healthy traversal distinct.
        [Fact]
        public void LocateExecutions_ReturnsUnavailableWhenNativeEnumerationCannotAcquireItsRoot()
        {
            new LocateWaitRoot("locate-acquisition").Run(root =>
            {
                root.WriteArtifact("exec-file", "not-a-folder", new byte[] { 1 });
                BoxRecordSource record = new BoxRecordSource();
                StorageRoot file = new StorageRoot(Path.Combine(root.Physical.Identity, "exec-file", "not-a-folder"));
                ReviewReadsOffer denied = ReviewReadsBox.Create(file, record, Limits(16), TimeProvider.System);
                root.RegisterRetirements(denied.Retirements);
                ExecutionSelector selector = new ExecutionSelector(null, new ExternalReferences("run-1", null, null));
                LocateAnswer failed = denied.Locate.LocateExecutions(
                    new LocateRequest(file, selector, 10, 65536, null, Cut()), CancellationToken.None);
                Assert.Equal(LocateStatus.Unavailable, failed.Status);
                Assert.False(failed.TraversalComplete);
                Assert.Empty(failed.Items);

                StorageRoot absent = new StorageRoot(Path.Combine(root.Physical.Identity, "absent"));
                ReviewReadsOffer missing = ReviewReadsBox.Create(absent, record, Limits(16), TimeProvider.System);
                root.RegisterRetirements(missing.Retirements);
                LocateAnswer empty = missing.Locate.LocateExecutions(
                    new LocateRequest(absent, selector, 10, 65536, null, Cut()), CancellationToken.None);
                Assert.Equal(LocateStatus.Page, empty.Status);
                Assert.True(empty.TraversalComplete);
                Assert.Empty(empty.Items);

                record.SetDiscovered("exec-file", new ActivationRead(RecordReadStatus.Read, RecordFault.None,
                    Activation(root.Physical, "exec-file", "run-1", "test-1", "attempt-1"), null));
                ReviewReadsOffer healthy = ReviewReadsBox.Create(root.Physical, record, Limits(16), TimeProvider.System);
                root.RegisterRetirements(healthy.Retirements);
                LocateAnswer found = healthy.Locate.LocateExecutions(
                    new LocateRequest(root.Physical, selector, 10, 65536, null, Cut()), CancellationToken.None);
                Assert.Equal(LocateStatus.Page, found.Status);
                Assert.True(found.TraversalComplete);
                Assert.Equal("exec-file", Assert.Single(found.Items).Binding.ExecutionId);
            });
        }

        //◆ Precondition: Construct the cut from the same live clock as the composed subject.
        private static MonotonicCut Cut() { return new MonotonicCut(TimeProvider.System.GetTimestamp(), TimeSpan.FromSeconds(30)); }
        private static ReviewReadLimits Limits(int sourcePageFacts)
        { return new ReviewReadLimits(2, 16, 64, 65536, sourcePageFacts, 65536); }
        private static ActivationSnapshot Activation(StorageRoot root, string executionId, string run, string test, string attempt)
        {
            return new ActivationSnapshot(new ExecutionBinding(root, executionId, "act-1"), "invocation-1",
                new ExternalReferences(run, test, attempt), new LifecycleSettings(TimeSpan.FromMinutes(5), false, 3, false),
                null, null, null, null, null, 1L, "meaning-1");
        }

        //◆ Scope:        Exercise exact run and occurrence lookup with repeated test names and separator-rich
        //◆               references.
        [Fact]
        public void LocateExecutions_ResolvesRepeatedEscapedTestNamesToExactRunOccurrences()
        {
            new LocateWaitRoot("locate-exact-occurrence").Run(root =>
            {
                root.Folder("exec-1");
                root.Folder("exec-2");
                BoxRecordSource record = new BoxRecordSource();
                const string SharedTest = "a \"quoted, separator\" test";
                record.SetDiscovered("exec-1", new ActivationRead(RecordReadStatus.Read, RecordFault.None,
                    Activation(root.Physical, "exec-1", "run-1", SharedTest, "attempt-1"), null));
                record.SetDiscovered("exec-2", new ActivationRead(RecordReadStatus.Read, RecordFault.None,
                    Activation(root.Physical, "exec-2", "run-1", SharedTest, "attempt-2"), null));

                ReviewReadsOffer offer = ReviewReadsBox.Create(root.Physical, record, Limits(16), TimeProvider.System);
                root.RegisterRetirements(offer.Retirements);
                ExecutionSelector exact = new ExecutionSelector(null, new ExternalReferences("run-1", SharedTest, "attempt-2"));
                LocateAnswer answer = offer.Locate.LocateExecutions(
                    new LocateRequest(root.Physical, exact, 10, 65536, null, Cut()), CancellationToken.None);

                Assert.True(answer.Status == LocateStatus.Page, "locate answered " + answer.Status);
                Assert.Equal(1, answer.Items.Length);
                Assert.Equal("exec-2", answer.Items[0].Binding.ExecutionId);
            });
        }

        //◆ Scope:
        //◆   Covers:     Feed returned continuations through real stable folders and assert exact occurrence order.
        //◆   Excludes:   Insertion or removal during the traversal.
        [Fact]
        public void LocateExecutions_ReportsObservedTraversalWithoutPromisingSnapshot()
        {
            new LocateWaitRoot("locate-traversal").Run(root =>
            {
                string[] names = { "exec-a", "exec-b", "exec-c", "exec-d" };
                BoxRecordSource record = new BoxRecordSource();
                foreach (string name in names)
                {
                    root.Folder(name);
                    record.SetDiscovered(name, new ActivationRead(RecordReadStatus.Read, RecordFault.None,
                        Activation(root.Physical, name, "run-1", "test-1", name), null));
                }
                ReviewReadsOffer offer = ReviewReadsBox.Create(root.Physical, record, Limits(1), TimeProvider.System);
                root.RegisterRetirements(offer.Retirements);
                ExecutionSelector anyAttempt = new ExecutionSelector(null, new ExternalReferences("run-1", "test-1", null));

                System.Collections.Generic.List<string> seen = new System.Collections.Generic.List<string>();
                LocateContinuation after = null;
                for (int page = 0; page < 10; page++)
                {
                    LocateAnswer answer = offer.Locate.LocateExecutions(
                        new LocateRequest(root.Physical, anyAttempt, 1, 65536, after, Cut()), CancellationToken.None);
                    Assert.True(answer.Status == LocateStatus.Page, "locate answered " + answer.Status);
                    foreach (LocatedExecution item in answer.Items) seen.Add(item.Binding.ExecutionId);
                    if (answer.After == null) { Assert.True(answer.TraversalComplete); break; }
                    after = answer.After;
                }
                Assert.Equal<string>(names, seen);
            });
        }

        //◆ Scope:
        //◆   Covers:     Replay a continuation emitted for a real, space-containing, unreadable folder name, then
        //◆               replay a second continuation emitted for the real dotted name it reaches, before a final
        //◆               healthy page completes the composed Box's traversal.
        //◆   Excludes:   The native mechanism's own byte/ordinal resume behavior, proved at its own scope.
        [Fact]
        public void LocateExecutions_ReplaysAnUnreadableSpaceNamedFolderCursorThenTheDottedNameCursorToCompletion()
        {
            new LocateWaitRoot("locate-replay-cursor").Run(root =>
            {
                root.Folder("bad folder");
                root.Folder("exec.v1");
                root.Folder("exec2");
                BoxRecordSource record = new BoxRecordSource();
                record.SetDiscovered("exec.v1", new ActivationRead(RecordReadStatus.Read, RecordFault.None,
                    Activation(root.Physical, "exec.v1", "run-1", "test-1", "attempt-1"), null));
                record.SetDiscovered("exec2", new ActivationRead(RecordReadStatus.Read, RecordFault.None,
                    Activation(root.Physical, "exec2", "run-1", "test-1", "attempt-2"), null));
                //◆ Invariant:    "bad folder" is left unregistered so the Record seam reports it unreadable, exactly
                //◆               the real malformed-for-Record folder this route must still carry as a cursor.

                ReviewReadsOffer offer = ReviewReadsBox.Create(root.Physical, record, Limits(16), TimeProvider.System);
                root.RegisterRetirements(offer.Retirements);
                ExecutionSelector anyAttempt = new ExecutionSelector(null, new ExternalReferences("run-1", "test-1", null));

                LocateAnswer first = offer.Locate.LocateExecutions(
                    new LocateRequest(root.Physical, anyAttempt, 1, 10, null, Cut()), CancellationToken.None);
                Assert.Equal(LocateStatus.Partial, first.Status);
                Assert.Equal(1, first.UnreadableFolders.Length);
                Assert.Equal("bad folder", first.UnreadableFolders[0]);
                Assert.NotNull(first.After);
                Assert.Equal("bad folder", first.After.AfterFolder);
                Assert.False(first.After.CleanSoFar);

                //◆ Invariant:    MaximumItems = 1 stops right after the dotted name matches, so this page's own
                //◆               continuation names the dotted folder itself rather than skipping past it.
                LocateAnswer dottedPage = offer.Locate.LocateExecutions(
                    new LocateRequest(root.Physical, anyAttempt, 1, 65536, first.After, Cut()), CancellationToken.None);
                Assert.Equal(LocateStatus.Partial, dottedPage.Status);
                Assert.Equal(1, dottedPage.Items.Length);
                Assert.Equal("exec.v1", dottedPage.Items[0].Binding.ExecutionId);
                Assert.False(dottedPage.TraversalComplete);
                Assert.NotNull(dottedPage.After);
                Assert.Equal("exec.v1", dottedPage.After.AfterFolder);
                Assert.False(dottedPage.After.CleanSoFar);

                LocateAnswer retried = offer.Locate.LocateExecutions(
                    new LocateRequest(root.Physical, anyAttempt, 10, 65536, dottedPage.After, Cut()), CancellationToken.None);
                Assert.Equal(LocateStatus.Partial, retried.Status);
                Assert.Equal(1, retried.Items.Length);
                Assert.Equal("exec2", retried.Items[0].Binding.ExecutionId);
                Assert.True(retried.TraversalComplete);
                Assert.Null(retried.After);
            });
        }

        //◆ Scope:        Disclose an unreadable activation supplied by the header substitute while keeping the healthy
        //◆               matching occurrence.
        [Fact]
        public void LocateExecutions_ReportsPartialForUnreadableFoldersWithoutInventedAbsence()
        {
            new LocateWaitRoot("locate-unreadable").Run(root =>
            {
                root.Folder("exec-good");
                root.Folder("exec-damaged");
                BoxRecordSource record = new BoxRecordSource();
                record.SetDiscovered("exec-good", new ActivationRead(RecordReadStatus.Read, RecordFault.None,
                    Activation(root.Physical, "exec-good", "run-1", "test-1", "attempt-1"), null));
                record.SetDiscovered("exec-damaged",
                    new ActivationRead(RecordReadStatus.Incomplete, RecordFault.IncompleteTail, null, null));

                ReviewReadsOffer offer = ReviewReadsBox.Create(root.Physical, record, Limits(16), TimeProvider.System);
                root.RegisterRetirements(offer.Retirements);
                ExecutionSelector anyAttempt = new ExecutionSelector(null, new ExternalReferences("run-1", "test-1", null));
                LocateAnswer answer = offer.Locate.LocateExecutions(
                    new LocateRequest(root.Physical, anyAttempt, 10, 65536, null, Cut()), CancellationToken.None);

                Assert.Equal(LocateStatus.Partial, answer.Status);
                Assert.Equal(1, answer.Items.Length);
                Assert.Equal("exec-good", answer.Items[0].Binding.ExecutionId);
                Assert.Equal(1, answer.UnreadableFolders.Length);
                Assert.Equal("exec-damaged", answer.UnreadableFolders[0]);
            });
        }

        //◆ Scope:        Exact execution lookup whose target name exceeds, then exactly fits, the caller's byte
        //◆               allowance.
        [Fact]
        public void LocateExecutions_ReadsAnExactTargetOnlyWhenItsNameFitsTheByteAllowance()
        {
            new LocateWaitRoot("locate-exact-bytes").Run(root =>
            {
                root.Folder("exec-good");
                BoxRecordSource record = new BoxRecordSource();
                record.SetDiscovered("exec-good", new ActivationRead(RecordReadStatus.Read, RecordFault.None,
                    Activation(root.Physical, "exec-good", "run-1", "test-1", "attempt-1"), null));
                ReviewReadsOffer offer = ReviewReadsBox.Create(root.Physical, record, Limits(16), TimeProvider.System);
                root.RegisterRetirements(offer.Retirements);
                ExecutionSelector exact = new ExecutionSelector("exec-good", null);

                LocateAnswer tooSmall = offer.Locate.LocateExecutions(
                    new LocateRequest(root.Physical, exact, 10, 8, null, Cut()), CancellationToken.None);
                Assert.Equal(LocateStatus.Partial, tooSmall.Status);
                Assert.Equal(0, tooSmall.Items.Length);
                Assert.False(tooSmall.TraversalComplete);
                Assert.Null(tooSmall.After);
                Assert.Equal(0, record.DiscoverCalls);

                LocateAnswer fits = offer.Locate.LocateExecutions(
                    new LocateRequest(root.Physical, exact, 10, 9, null, Cut()), CancellationToken.None);
                Assert.Equal(LocateStatus.Page, fits.Status);
                Assert.Equal(1, fits.Items.Length);
                Assert.Equal("exec-good", fits.Items[0].Binding.ExecutionId);
                Assert.True(fits.TraversalComplete);
            });
        }

        //◆ Scope:
        //◆   Covers:     A continuation a real traversal emits for a folder displayed in uppercase, replayed to an
        //◆               exact selector spelled in lowercase.
        //◆   Excludes:   Real Record name folding, owned by Record's own read cases; the seam answers both spellings.
        [Fact]
        public void LocateExecutions_ReturnsNoExactItemAgain_WhenATraversalCursorNamesTheTargetInAnotherCase()
        {
            new LocateWaitRoot("locate-exact-displayed-case").Run(root =>
            {
                root.Folder("EXEC-B");
                root.Folder("exec-c");
                BoxRecordSource record = new BoxRecordSource();
                ActivationSnapshot target = Activation(root.Physical, "exec-b", "run-1", "test-1", "attempt-1");
                ActivationRead targetRead = new ActivationRead(RecordReadStatus.Read, RecordFault.None, target, null);
                record.SetDiscovered("EXEC-B", targetRead);
                record.SetDiscovered("exec-b", targetRead);
                record.SetDiscovered("exec-c", new ActivationRead(RecordReadStatus.Read, RecordFault.None,
                    Activation(root.Physical, "exec-c", "run-1", "test-1", "attempt-2"), null));
                ReviewReadsOffer offer = ReviewReadsBox.Create(root.Physical, record, Limits(16), TimeProvider.System);
                root.RegisterRetirements(offer.Retirements);

                ExecutionSelector byRun = new ExecutionSelector(null, new ExternalReferences("run-1", "test-1", null));
                LocateAnswer traversed = offer.Locate.LocateExecutions(
                    new LocateRequest(root.Physical, byRun, 1, 65536, null, Cut()), CancellationToken.None);
                Assert.Equal(1, traversed.Items.Length);
                Assert.Same(target.Binding, traversed.Items[0].Binding);
                Assert.NotNull(traversed.After);
                Assert.Equal("EXEC-B", traversed.After.AfterFolder);
                Assert.True(traversed.After.CleanSoFar);
                int asked = record.DiscoverCalls;

                LocateAnswer replayed = offer.Locate.LocateExecutions(new LocateRequest(root.Physical,
                    new ExecutionSelector("exec-b", null), 10, 65536, traversed.After, Cut()), CancellationToken.None);
                Assert.True(replayed.Items.Length == 0, "after EXEC-B returned exec-b again");
                Assert.Equal(LocateStatus.Page, replayed.Status);
                Assert.True(replayed.TraversalComplete);
                Assert.Null(replayed.After);
                Assert.Equal(asked, record.DiscoverCalls);
            });
        }

        //◆ Scope:
        //◆   Covers:     The limit's safe side: a lowercase target, as Record creates it, that a whole-root walk has
        //◆               not reached because an uppercase folder sorts before it, replayed to its exact selector.
        //◆   Excludes:   The repeat on the other side, which ExecutionDiscovery documents as its limit; no case pins
        //◆               a limit that can fail only once it is fixed.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Compare the key with the raw cursor, not with the cursor's own key.
        //◇   Because:    The cursor EXEC-C folds to exec-c, past exec-b, so a key-to-key order would skip a target
        //◇               the walk has not yet returned.
        [Fact]
        public void LocateExecutions_NeverSkipsTheExactMatch_WhenItSortsAfterAnUppercaseWalkCursor()
        {
            new LocateWaitRoot("locate-exact-never-skipped").Run(root =>
            {
                root.Folder("EXEC-C");
                root.Folder("exec-b");
                BoxRecordSource record = new BoxRecordSource();
                ActivationSnapshot target = Activation(root.Physical, "exec-b", "run-1", "test-1", "attempt-1");
                ActivationRead targetRead = new ActivationRead(RecordReadStatus.Read, RecordFault.None, target, null);
                record.SetDiscovered("exec-b", targetRead);
                record.SetDiscovered("EXEC-C", new ActivationRead(RecordReadStatus.Read, RecordFault.None,
                    Activation(root.Physical, "exec-c", "run-1", "test-1", "attempt-2"), null));
                ReviewReadsOffer offer = ReviewReadsBox.Create(root.Physical, record, Limits(16), TimeProvider.System);
                root.RegisterRetirements(offer.Retirements);

                ExecutionSelector byRun = new ExecutionSelector(null, new ExternalReferences("run-1", "test-1", null));
                LocateAnswer walked = offer.Locate.LocateExecutions(
                    new LocateRequest(root.Physical, byRun, 1, 65536, null, Cut()), CancellationToken.None);
                Assert.Equal(1, walked.Items.Length);
                Assert.Equal("exec-c", walked.Items[0].Binding.ExecutionId);
                Assert.Equal("EXEC-C", walked.After.AfterFolder);

                LocateAnswer replayed = offer.Locate.LocateExecutions(new LocateRequest(root.Physical,
                    new ExecutionSelector("exec-b", null), 10, 65536, walked.After, Cut()), CancellationToken.None);
                Assert.Equal(LocateStatus.Page, replayed.Status);
                Assert.Equal(1, replayed.Items.Length);
                Assert.Same(target.Binding, replayed.Items[0].Binding);
            });
        }

        //◆ Scope:        Distinguish a valid never-activated execution from an unreadable header and a matching test
        //◆               name.
        [Fact]
        public void LocateExecutions_MatchesValidNoActivationHeaderOnlyByExactExecution()
        {
            new LocateWaitRoot("locate-no-activation").Run(root =>
            {
                root.Folder("exec-never");
                BoxRecordSource record = new BoxRecordSource();
                record.SetDiscovered("exec-never", new ActivationRead(RecordReadStatus.NoActivation, RecordFault.None, null, null));

                ReviewReadsOffer offer = ReviewReadsBox.Create(root.Physical, record, Limits(16), TimeProvider.System);
                root.RegisterRetirements(offer.Retirements);

                ExecutionSelector byName = new ExecutionSelector(null, new ExternalReferences("run-1", "test-1", null));
                LocateAnswer byNameAnswer = offer.Locate.LocateExecutions(
                    new LocateRequest(root.Physical, byName, 10, 65536, null, Cut()), CancellationToken.None);
                Assert.Equal(LocateStatus.Page, byNameAnswer.Status);
                Assert.Equal(0, byNameAnswer.Items.Length);
                Assert.True(byNameAnswer.TraversalComplete);
                Assert.True(byNameAnswer.UnreadableFolders.IsDefaultOrEmpty);

                //◆ Invariant:    A never-activated header can match its exact execution ID.
                ExecutionSelector byId = new ExecutionSelector("exec-never", null);
                LocateAnswer byIdAnswer = offer.Locate.LocateExecutions(
                    new LocateRequest(root.Physical, byId, 10, 65536, null, Cut()), CancellationToken.None);
                Assert.Equal(LocateStatus.Page, byIdAnswer.Status);
                Assert.Equal(1, byIdAnswer.Items.Length);
                Assert.Equal("exec-never", byIdAnswer.Items[0].Binding.ExecutionId);
                Assert.Null(byIdAnswer.Items[0].Activation);
            });
        }
    }
}
