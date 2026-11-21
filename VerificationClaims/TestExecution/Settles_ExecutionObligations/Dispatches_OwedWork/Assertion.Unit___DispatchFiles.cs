//◆ Scope: Checks real Run/Waiter native exclusion and bounded execution-folder observation on actual files.
using System;
using System.IO;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecution.Settles_ExecutionObligations.Dispatches_OwedWork;
using Xunit;

namespace Mega.Tests.TestExecution.Settles_ExecutionObligations.Dispatches_OwedWork
{
    //◇ JustifyNonobviousChoice:
    //◇   Choice:     Use a second real instance or a real oplock for each Busy observation.
    //◇   Because:    This discriminates OS sharing refusal or a stalled native open from a private state flag.
    public sealed class DispatchFilesUnitTest : IDisposable
    {
        private static readonly TimeSpan Long = TimeSpan.FromHours(1);
        private static readonly TimeSpan Watchdog = TimeSpan.FromSeconds(30);
        private readonly DispatchFilesRootSetup _root = new DispatchFilesRootSetup();

        public void Dispose()
        {
            _root.Dispose();
        }

        [Fact]
        public void FailedCase_DisposesBothNativeHolders_AndTheirExactPathsCanBeOpenedAgain()
        {
            var owned = new DispatchFilesRootSetup();
            string locks = owned.Sub("locks-failed-case");
            var first = owned.Own(new DispatchFiles(locks, TimeProvider.System));
            var second = owned.Own(new DispatchFiles(locks, TimeProvider.System));
            var failure = new InvalidOperationException("the induced case assertion failed");
            Exception observed = Assert.Throws<InvalidOperationException>((Action)(() =>
            {
                using (owned)
                {
                    Assert.Equal(WorkerExclusionStanding.Held, first.AcquireRun(Cut(), CancellationToken.None));
                    Assert.Equal(WorkerExclusionStanding.Held, second.AcquireWaiter(Cut(), CancellationToken.None));
                    throw failure;
                }
            }));
            Assert.Same(failure, observed);
            Assert.False(Directory.Exists(owned.Path));
            Directory.CreateDirectory(locks);
            try
            {
                using (File.Open(Path.Combine(locks, "run.lock"), FileMode.OpenOrCreate,
                    FileAccess.ReadWrite, FileShare.None))
                using (File.Open(Path.Combine(locks, "waiter.lock"), FileMode.OpenOrCreate,
                    FileAccess.ReadWrite, FileShare.None)) { }
            }
            finally { Directory.Delete(owned.Path, true); }
        }

        [Fact]
        public void AcquireRun_HeldThenExactRetryAnswersHeldWithoutClosing()
        {
            var files = _root.Own(new DispatchFiles(_root.Sub("locks-retry"), TimeProvider.System));
            Assert.Equal(WorkerExclusionStanding.Held, files.AcquireRun(Cut(), CancellationToken.None));
            Assert.Equal(WorkerExclusionStanding.Held, files.AcquireRun(Cut(), CancellationToken.None));
            Assert.Equal(ReaderCloseStatus.Retired, files.Retire(Cut(), CancellationToken.None).Status);
        }

        [Fact]
        public void AcquireRun_ForeignHolderIsBusy_UntilExactReleaseThenHealthyReacquire()
        {
            string locks = _root.Sub("locks-contend");
            var first = _root.Own(new DispatchFiles(locks, TimeProvider.System));
            var second = _root.Own(new DispatchFiles(locks, TimeProvider.System));
            Assert.Equal(WorkerExclusionStanding.Held, first.AcquireRun(Cut(), CancellationToken.None));
            Assert.Equal(WorkerExclusionStanding.Busy, second.AcquireRun(Cut(), CancellationToken.None));

            Assert.Equal(ReaderCloseStatus.Retired, first.Retire(Cut(), CancellationToken.None).Status);
            Assert.Equal(WorkerExclusionStanding.Held, second.AcquireRun(Cut(), CancellationToken.None));
            Assert.Equal(WorkerExclusionStanding.Unavailable, first.AcquireRun(Cut(), CancellationToken.None));
            var third = _root.Own(new DispatchFiles(locks, TimeProvider.System));
            Assert.Equal(WorkerExclusionStanding.Busy, third.AcquireRun(Cut(), CancellationToken.None));
            Assert.Equal(ReaderCloseStatus.Retired, second.Retire(Cut(), CancellationToken.None).Status);
        }

        [Fact]
        public void AcquireRun_AndAcquireWaiter_AreIndependentExclusions()
        {
            string locks = _root.Sub("locks-independent");
            var owner = _root.Own(new DispatchFiles(locks, TimeProvider.System));
            var contender = _root.Own(new DispatchFiles(locks, TimeProvider.System));
            Assert.Equal(WorkerExclusionStanding.Held, owner.AcquireRun(Cut(), CancellationToken.None));
            Assert.Equal(WorkerExclusionStanding.Busy, contender.AcquireRun(Cut(), CancellationToken.None));
            Assert.Equal(WorkerExclusionStanding.Held, contender.AcquireWaiter(Cut(), CancellationToken.None));

            owner.Retire(Cut(), CancellationToken.None);
            contender.CloseWaiter(Cut(), CancellationToken.None);
        }

        [Fact]
        public void AcquireRun_MissingDirectoryIsCreatedOnlyOnAcquire_InvalidDirectoryIsUnavailableAndTouchesNothing()
        {
            string missing = _root.Uncreated("locks-created");
            Assert.False(Directory.Exists(missing));
            var creating = _root.Own(new DispatchFiles(missing, TimeProvider.System));
            Assert.False(Directory.Exists(missing));
            Assert.Equal(WorkerExclusionStanding.Held, creating.AcquireRun(Cut(), CancellationToken.None));
            Assert.True(File.Exists(Path.Combine(missing, "run.lock")));
            creating.Retire(Cut(), CancellationToken.None);

            string relativeName = _root.UncreatedRelative();
            var relative = _root.Own(new DispatchFiles(relativeName, TimeProvider.System));
            Assert.Equal(WorkerExclusionStanding.Unavailable, relative.AcquireRun(Cut(), CancellationToken.None));
            Assert.False(Directory.Exists(Path.Combine(Directory.GetCurrentDirectory(), relativeName)));
        }

        [Fact]
        public void CloseWaiter_WithNothingAcquiredIsRetiredAtOnce()
        {
            var files = _root.Own(new DispatchFiles(_root.Sub("locks-idle"), TimeProvider.System));
            ReaderCloseAnswer waiter = files.CloseWaiter(Cut(), CancellationToken.None);
            Assert.Equal(ReaderCloseStatus.Retired, waiter.Status);
            Assert.Equal(RecordFault.None, waiter.Fault);
        }

        [Fact]
        public void Read_ReturnsOrdinalBoundedPagesAndCompletesOnTheLastPage()
        {
            string root = _root.Sub("executions-page");
            foreach (string name in new[] { "b", "a", "d", "c" }) Directory.CreateDirectory(Path.Combine(root, name));
            var files = _root.Own(new DispatchFiles(_root.Sub("locks-page"), TimeProvider.System));
            var storage = new StorageRoot(root);

            ExecutionFolderPage first = files.Read(storage, null, 2, Cut(), CancellationToken.None);
            Assert.Equal(new[] { "a", "b" }, first.Names);
            Assert.Equal("b", first.Next);
            Assert.False(first.Complete);
            Assert.False(first.Partial);

            ExecutionFolderPage second = files.Read(storage, first.Next, 2, Cut(), CancellationToken.None);
            Assert.Equal(new[] { "c", "d" }, second.Names);
            Assert.Equal("d", second.Next);
            Assert.True(second.Complete);
            Assert.False(second.Partial);

            ExecutionFolderPage third = files.Read(storage, second.Next, 2, Cut(), CancellationToken.None);
            Assert.Empty(third.Names);
            Assert.Equal("d", third.Next);
            Assert.True(third.Complete);
            Assert.False(third.Partial);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Put the private dot-prefixed folders and two actual executions under the root, and include a
        //◇               separate malformed ordinary name.
        //◇   Because:    The page must omit only the private namespace. A bad ordinary name remains visible for its
        //◇               validator to disclose.
        [Fact]
        public void Read_OmitsTheReservedPrivateNamespace_AndStillShowsOtherUnlawfulNames()
        {
            string root = _root.Sub("executions-reserved");
            foreach (string name in new[] { ".worker-exclusion", ".frames", ".video-scratch", "has space",
                "mega-a", "mega-b" })
                Directory.CreateDirectory(Path.Combine(root, name));
            var files = _root.Own(new DispatchFiles(Path.Combine(root, ".worker-exclusion"), TimeProvider.System));

            ExecutionFolderPage page = files.Read(new StorageRoot(root), null, 10, Cut(), CancellationToken.None);
            Assert.Equal(new[] { "has space", "mega-a", "mega-b" }, page.Names);
            Assert.Equal("mega-b", page.Next);
            Assert.True(page.Complete);
            Assert.False(page.Partial);
            Assert.Null(page.Reason);

            //◇ JustifyNonobviousChoice:
            //◇   Choice:     List a root containing only a private folder.
            //◇   Because:    A positive complete empty page rules out the private omission being a page-capacity
            //◇               effect.
            string onlyPrivate = _root.Sub("executions-only-reserved");
            Directory.CreateDirectory(Path.Combine(onlyPrivate, ".worker-exclusion"));
            ExecutionFolderPage quiet = files.Read(new StorageRoot(onlyPrivate), null, 10, Cut(),
                CancellationToken.None);
            Assert.Empty(quiet.Names);
            Assert.True(quiet.Complete);
            Assert.False(quiet.Partial);
        }

        [Fact]
        public void Read_MissingRootIsCompleteWithNoEntries()
        {
            var files = _root.Own(new DispatchFiles(_root.Sub("locks-missing-root"), TimeProvider.System));
            var storage = new StorageRoot(_root.Uncreated("executions-never-created"));
            ExecutionFolderPage page = files.Read(storage, null, 10, Cut(), CancellationToken.None);
            Assert.Empty(page.Names);
            Assert.True(page.Complete);
            Assert.False(page.Partial);
            Assert.Null(page.Reason);
        }

        [Fact]
        public void Read_InvalidRequestIsPartialAndNeverHealthyComplete()
        {
            var files = _root.Own(new DispatchFiles(_root.Sub("locks-invalid"), TimeProvider.System));
            var storage = new StorageRoot(_root.Sub("executions-invalid"));

            ExecutionFolderPage noRoot = files.Read(null, null, 10, Cut(), CancellationToken.None);
            Assert.True(noRoot.Partial);
            Assert.False(noRoot.Complete);

            ExecutionFolderPage noBudget = files.Read(storage, null, 0, Cut(), CancellationToken.None);
            Assert.True(noBudget.Partial);
            Assert.False(noBudget.Complete);
        }

        [Fact]
        public void Read_LapsedCutIsPartialWithNoNames()
        {
            string root = _root.Sub("executions-lapsed");
            Directory.CreateDirectory(Path.Combine(root, "x"));
            var files = _root.Own(new DispatchFiles(_root.Sub("locks-lapsed"), TimeProvider.System));
            var lapsed = new MonotonicCut(TimeProvider.System.GetTimestamp(), TimeSpan.Zero);

            ExecutionFolderPage page = files.Read(new StorageRoot(root), null, 10, lapsed, CancellationToken.None);
            Assert.Empty(page.Names);
            Assert.False(page.Complete);
            Assert.True(page.Partial);
            Assert.Equal("expired", page.Reason);
        }

        [Fact]
        public void AcquireRun_PreExpiredCutAnswersExpiredAndCreatesNothing()
        {
            string locks = _root.Uncreated("locks-preexpired");
            var files = _root.Own(new DispatchFiles(locks, TimeProvider.System));
            Assert.Equal(WorkerExclusionStanding.Expired, files.AcquireRun(Lapsed(), CancellationToken.None));
            Assert.False(Directory.Exists(locks));
        }

        [Fact]
        public void AcquireRun_WithdrawnCancellationAnswersCancelled()
        {
            var files = _root.Own(new DispatchFiles(_root.Sub("locks-withdrawn"), TimeProvider.System));
            using (var withdrawn = new CancellationTokenSource())
            {
                withdrawn.Cancel();
                Assert.Equal(WorkerExclusionStanding.Cancelled, files.AcquireRun(Cut(), withdrawn.Token));
            }
        }

        [Fact]
        public void Read_WithdrawnCancellationIsPartialWithCancelledReason()
        {
            string root = _root.Sub("executions-withdrawn");
            Directory.CreateDirectory(Path.Combine(root, "x"));
            var files = _root.Own(new DispatchFiles(_root.Sub("locks-withdrawn-read"), TimeProvider.System));
            using (var withdrawn = new CancellationTokenSource())
            {
                withdrawn.Cancel();
                ExecutionFolderPage page = files.Read(new StorageRoot(root), null, 10, Cut(), withdrawn.Token);
                Assert.Empty(page.Names);
                Assert.False(page.Complete);
                Assert.True(page.Partial);
                Assert.Equal("cancelled", page.Reason);
            }
        }

        [Fact]
        public void Retire_ClosesBothHeldExclusionsAndAnswersRetired()
        {
            string locks = _root.Sub("locks-retire");
            var files = _root.Own(new DispatchFiles(locks, TimeProvider.System));
            Assert.Equal(WorkerExclusionStanding.Held, files.AcquireRun(Cut(), CancellationToken.None));
            Assert.Equal(WorkerExclusionStanding.Held, files.AcquireWaiter(Cut(), CancellationToken.None));

            ReaderCloseAnswer retired = files.Retire(Cut(), CancellationToken.None);
            Assert.Equal(ReaderCloseStatus.Retired, retired.Status);
            Assert.Equal(RecordFault.None, retired.Fault);

            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Acquire both files with a second real owner after retirement.
            //◇   Because:    This observes OS release rather than a first owner's internal slot clearing.
            var successor = _root.Own(new DispatchFiles(locks, TimeProvider.System));
            Assert.Equal(WorkerExclusionStanding.Held, successor.AcquireRun(Cut(), CancellationToken.None));
            Assert.Equal(WorkerExclusionStanding.Held, successor.AcquireWaiter(Cut(), CancellationToken.None));
            Assert.Equal(ReaderCloseStatus.Retired, successor.Retire(Cut(), CancellationToken.None).Status);
        }

        [Fact]
        public void Retire_ClosesAdmissionSoLaterAcquireAndReadAreRefused()
        {
            string locks = _root.Uncreated("locks-admission");
            string root = _root.Sub("root-admission");
            Directory.CreateDirectory(Path.Combine(root, "x"));
            var files = _root.Own(new DispatchFiles(locks, TimeProvider.System));
            Assert.Equal(ReaderCloseStatus.Retired, files.Retire(Cut(), CancellationToken.None).Status);

            Assert.Equal(WorkerExclusionStanding.Unavailable, files.AcquireRun(Cut(), CancellationToken.None));
            Assert.Equal(WorkerExclusionStanding.Unavailable, files.AcquireWaiter(Cut(), CancellationToken.None));
            ExecutionFolderPage page = files.Read(new StorageRoot(root), null, 10, Cut(), CancellationToken.None);
            Assert.Empty(page.Names);
            Assert.False(page.Complete);
            Assert.True(page.Partial);
            Assert.Equal("retired", page.Reason);
            Assert.False(Directory.Exists(locks));
            Assert.Equal(ReaderCloseStatus.Retired, files.Retire(Cut(), CancellationToken.None).Status);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Stall a real native Run open under an unacknowledged oplock and check the exact acquisition's
        //◇               own completion signal separately.
        //◇   Because:    The oplock only identifies a conflicting open. The signal positively distinguishes the
        //◇               in-flight acquisition with no stream from an empty slot. A call that was already done would
        //◇               allow Retired and fail the case.
        //◆ Scope:
        //◆   Covers:     Check Owed through the held Run call, then physical retirement after actual release and join.
        //◆   Excludes:   A second separate held Waiter run. Run and Waiter share the Acquire and Close bodies.
        [Fact]
        public void Retire_KeepsOwnRunCustodyOwedWhileItsNativeOpenActs_AndIssuesNoPlaceAfterwards()
        {
            string locks = _root.Sub("locks-native-acting");
            var files = _root.Own(new DispatchFiles(locks, TimeProvider.System));
            ReaderCloseAnswer acting = null;
            _root.UnderHeldRunOpen(files, locks, Cut(), delegate ()
            {
                Assert.True(_root.AwaitHeldRunOpen(Watchdog),
                    "no conflicting open reached the held run.lock within the bound");
                acting = files.Retire(Cut(), CancellationToken.None);
                Assert.True(_root.HeldRunUnreturned,
                    "the acquisition's completion signal was already set, so this retirement met no "
                        + "outstanding acquisition");
            });

            Assert.True(_root.HeldRunFailure == null,
                "the held acquisition threw instead of answering: " + _root.HeldRunFailure);
            Assert.Equal(ReaderCloseStatus.Owed, acting.Status);
            Assert.Equal(RecordFault.Busy, acting.Fault);

            //◆ BoundInference:
            //◆   From:       The acquisition returns after retirement closed admission underneath it.
            //◆   Warrants:   The port issues no Held place. Cleanup or a live sharing refusal is allowed, and this
            //◆               call's ample cut rules out expiry.
            Assert.True(_root.HeldRunStanding.HasValue, "the held acquisition answered no standing at all");
            WorkerExclusionStanding resumed = _root.HeldRunStanding.Value;
            Assert.True(resumed == WorkerExclusionStanding.Unavailable || resumed == WorkerExclusionStanding.Busy,
                "the in-flight acquisition answered " + resumed + " after retirement closed admission");

            ReaderCloseAnswer settled = files.Retire(Cut(), CancellationToken.None);
            Assert.Equal(ReaderCloseStatus.Retired, settled.Status);
            Assert.Equal(RecordFault.None, settled.Fault);

            var successor = _root.Own(new DispatchFiles(locks, TimeProvider.System));
            Assert.Equal(WorkerExclusionStanding.Held, successor.AcquireRun(Cut(), CancellationToken.None));
            Assert.Equal(ReaderCloseStatus.Retired, successor.Retire(Cut(), CancellationToken.None).Status);
        }

        private static MonotonicCut Cut()
        {
            return new MonotonicCut(TimeProvider.System.GetTimestamp(), Long);
        }

        private static MonotonicCut Lapsed()
        {
            return new MonotonicCut(TimeProvider.System.GetTimestamp(), TimeSpan.Zero);
        }
    }
}
