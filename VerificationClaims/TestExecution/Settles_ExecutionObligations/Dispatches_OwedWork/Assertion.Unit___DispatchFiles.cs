//◆ Checks real Run/Waiter native exclusion and bounded execution-folder observation on actual files.
//◆ Best-known arts: native exclusion integration tests; keyset pagination; controlled admission time.
//◇ Minimal sufficiency: one owned temp root and two real instances; no scripted sharing port or child process.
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
    //◇ Every Busy here is established by a second real DispatchFiles instance on the same exclusion file, or
    //◇  by a real oplock stalling this unit's own native open, never by a scripted port: an instance's own
    //◇  memory alone cannot prove the OS refuses a competing open or holds one in flight.
    public sealed class DispatchFilesUnitTest : IDisposable
    {
        private static readonly TimeSpan Long = TimeSpan.FromHours(1);
        //◆ This case's own bound for observing the held native open arrive. It bounds the observation, never
        //◆  the mechanism's own work, and no case treats its lapse as an acting step.
        private static readonly TimeSpan Watchdog = TimeSpan.FromSeconds(30);
        private readonly DispatchFilesRootSetup _root = new DispatchFilesRootSetup();

        public void Dispose()
        {
            _root.Dispose();
        }

        [Fact]
        public void AcquireRun_HeldThenExactRetryAnswersHeldWithoutClosing()
        {
            var files = new DispatchFiles(_root.Sub("locks-retry"), TimeProvider.System);
            Assert.Equal(WorkerExclusionStanding.Held, files.AcquireRun(Cut(), CancellationToken.None));
            Assert.Equal(WorkerExclusionStanding.Held, files.AcquireRun(Cut(), CancellationToken.None));
            Assert.Equal(ReaderCloseStatus.Retired, files.CloseRun(Cut(), CancellationToken.None).Status);
        }

        [Fact]
        public void AcquireRun_ForeignHolderIsBusy_UntilExactReleaseThenHealthyReacquire()
        {
            string locks = _root.Sub("locks-contend");
            var first = new DispatchFiles(locks, TimeProvider.System);
            var second = new DispatchFiles(locks, TimeProvider.System);
            Assert.Equal(WorkerExclusionStanding.Held, first.AcquireRun(Cut(), CancellationToken.None));
            Assert.Equal(WorkerExclusionStanding.Busy, second.AcquireRun(Cut(), CancellationToken.None));

            Assert.Equal(ReaderCloseStatus.Retired, first.CloseRun(Cut(), CancellationToken.None).Status);
            Assert.Equal(WorkerExclusionStanding.Held, second.AcquireRun(Cut(), CancellationToken.None));
            Assert.Equal(WorkerExclusionStanding.Busy, first.AcquireRun(Cut(), CancellationToken.None));
            Assert.Equal(ReaderCloseStatus.Retired, second.CloseRun(Cut(), CancellationToken.None).Status);
        }

        [Fact]
        public void AcquireRun_AndAcquireWaiter_AreIndependentExclusions()
        {
            string locks = _root.Sub("locks-independent");
            var owner = new DispatchFiles(locks, TimeProvider.System);
            var contender = new DispatchFiles(locks, TimeProvider.System);
            Assert.Equal(WorkerExclusionStanding.Held, owner.AcquireRun(Cut(), CancellationToken.None));
            Assert.Equal(WorkerExclusionStanding.Busy, contender.AcquireRun(Cut(), CancellationToken.None));
            Assert.Equal(WorkerExclusionStanding.Held, contender.AcquireWaiter(Cut(), CancellationToken.None));

            owner.CloseRun(Cut(), CancellationToken.None);
            contender.CloseWaiter(Cut(), CancellationToken.None);
        }

        [Fact]
        public void AcquireRun_MissingDirectoryIsCreatedOnlyOnAcquire_InvalidDirectoryIsUnavailableAndTouchesNothing()
        {
            string missing = _root.Uncreated("locks-created");
            Assert.False(Directory.Exists(missing));
            var creating = new DispatchFiles(missing, TimeProvider.System);
            Assert.False(Directory.Exists(missing));
            Assert.Equal(WorkerExclusionStanding.Held, creating.AcquireRun(Cut(), CancellationToken.None));
            Assert.True(File.Exists(Path.Combine(missing, "run.lock")));
            creating.CloseRun(Cut(), CancellationToken.None);

            var relative = new DispatchFiles("relative-locks", TimeProvider.System);
            Assert.Equal(WorkerExclusionStanding.Unavailable, relative.AcquireRun(Cut(), CancellationToken.None));
            Assert.False(Directory.Exists(Path.Combine(Directory.GetCurrentDirectory(), "relative-locks")));
        }

        [Fact]
        public void CloseRun_AndCloseWaiter_WithNothingAcquiredAreRetiredAtOnce()
        {
            var files = new DispatchFiles(_root.Sub("locks-idle"), TimeProvider.System);
            ReaderCloseAnswer run = files.CloseRun(Cut(), CancellationToken.None);
            ReaderCloseAnswer waiter = files.CloseWaiter(Cut(), CancellationToken.None);
            Assert.Equal(ReaderCloseStatus.Retired, run.Status);
            Assert.Equal(RecordFault.None, run.Fault);
            Assert.Equal(ReaderCloseStatus.Retired, waiter.Status);
            Assert.Equal(RecordFault.None, waiter.Fault);
        }

        [Fact]
        public void Read_ReturnsOrdinalBoundedPagesAndCompletesOnTheLastPage()
        {
            string root = _root.Sub("executions-page");
            foreach (string name in new[] { "b", "a", "d", "c" }) Directory.CreateDirectory(Path.Combine(root, name));
            var files = new DispatchFiles(_root.Sub("locks-page"), TimeProvider.System);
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

        //◆ The reserved private namespace is omitted, and nothing else is: a dot-prefixed name can never be an
        //◆ execution identity, so observing one makes an ordinary root's every pass disclose a refused read
        //◆ instead of a complete healthy listing. This root holds the three real producing namespaces this
        //◆ product actually creates beside its executions, including this unit's own exclusion directory when
        //◆ it is configured under the root, and two real executions. Only the executions come back, the page is
        //◆ positively complete, and the cursor is a real name rather than a private one.
        //◇ A name that is malformed for any other reason is deliberately still enumerated: "has space" is not
        //◇ a lawful execution identity either, but hiding it here would hide a genuinely wrong folder instead
        //◇ of leaving it to be read, refused and disclosed by its own validator.
        [Fact]
        public void Read_OmitsTheReservedPrivateNamespace_AndStillShowsOtherUnlawfulNames()
        {
            string root = _root.Sub("executions-reserved");
            foreach (string name in new[] { ".worker-exclusion", ".frames", ".video-scratch", "has space",
                "mega-a", "mega-b" })
                Directory.CreateDirectory(Path.Combine(root, name));
            var files = new DispatchFiles(Path.Combine(root, ".worker-exclusion"), TimeProvider.System);

            ExecutionFolderPage page = files.Read(new StorageRoot(root), null, 10, Cut(), CancellationToken.None);
            Assert.Equal(new[] { "has space", "mega-a", "mega-b" }, page.Names);
            Assert.Equal("mega-b", page.Next);
            Assert.True(page.Complete);
            Assert.False(page.Partial);
            Assert.Null(page.Reason);

            //◇ The omission is not a page-capacity side effect either: one private folder alone leaves a root
            //◇ that is positively complete and empty, which is the only answer a worker can call idle.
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
            var files = new DispatchFiles(_root.Sub("locks-missing-root"), TimeProvider.System);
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
            var files = new DispatchFiles(_root.Sub("locks-invalid"), TimeProvider.System);
            var storage = new StorageRoot(_root.Sub("executions-invalid"));

            ExecutionFolderPage noRoot = files.Read(null, null, 10, Cut(), CancellationToken.None);
            Assert.True(noRoot.Partial);
            Assert.False(noRoot.Complete);

            ExecutionFolderPage noBudget = files.Read(storage, null, 0, Cut(), CancellationToken.None);
            Assert.True(noBudget.Partial);
            Assert.False(noBudget.Complete);
        }

        //◇ A zero-bound cut is lapsed at its own first reading (MonotonicCut.Lapsed), so this needs no scripted
        //◇  clock to prove the read never claims a healthy Complete once its own cut already ended.
        [Fact]
        public void Read_LapsedCutIsPartialAndNeverEnumerates()
        {
            string root = _root.Sub("executions-lapsed");
            Directory.CreateDirectory(Path.Combine(root, "x"));
            var files = new DispatchFiles(_root.Sub("locks-lapsed"), TimeProvider.System);
            var lapsed = new MonotonicCut(TimeProvider.System.GetTimestamp(), TimeSpan.Zero);

            ExecutionFolderPage page = files.Read(new StorageRoot(root), null, 10, lapsed, CancellationToken.None);
            Assert.Empty(page.Names);
            Assert.False(page.Complete);
            Assert.True(page.Partial);
            Assert.Equal("expired", page.Reason);
        }

        //◇ A zero-bound cut is lapsed at its own first reading (MonotonicCut.Lapsed); a generous cut with an
        //◇  already-cancelled token is withdrawn at that same first reading. Neither needs a scripted clock.
        [Fact]
        public void AcquireRun_PreExpiredCutAnswersExpiredAndCreatesNothing()
        {
            string locks = _root.Uncreated("locks-preexpired");
            var files = new DispatchFiles(locks, TimeProvider.System);
            Assert.Equal(WorkerExclusionStanding.Expired, files.AcquireRun(Lapsed(), CancellationToken.None));
            Assert.False(Directory.Exists(locks));
        }

        [Fact]
        public void AcquireRun_WithdrawnCancellationAnswersCancelled()
        {
            var files = new DispatchFiles(_root.Sub("locks-withdrawn"), TimeProvider.System);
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
            var files = new DispatchFiles(_root.Sub("locks-withdrawn-read"), TimeProvider.System);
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
            var files = new DispatchFiles(locks, TimeProvider.System);
            Assert.Equal(WorkerExclusionStanding.Held, files.AcquireRun(Cut(), CancellationToken.None));
            Assert.Equal(WorkerExclusionStanding.Held, files.AcquireWaiter(Cut(), CancellationToken.None));

            ReaderCloseAnswer retired = files.Retire(Cut(), CancellationToken.None);
            Assert.Equal(ReaderCloseStatus.Retired, retired.Status);
            Assert.Equal(RecordFault.None, retired.Fault);

            //◇ Proof the handles actually left this process rather than only this owner's memory: a second real
            //◇ owner on the same two files takes both.
            var successor = new DispatchFiles(locks, TimeProvider.System);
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
            var files = new DispatchFiles(locks, TimeProvider.System);
            Assert.Equal(ReaderCloseStatus.Retired, files.Retire(Cut(), CancellationToken.None).Status);

            Assert.Equal(WorkerExclusionStanding.Unavailable, files.AcquireRun(Cut(), CancellationToken.None));
            Assert.Equal(WorkerExclusionStanding.Unavailable, files.AcquireWaiter(Cut(), CancellationToken.None));
            ExecutionFolderPage page = files.Read(new StorageRoot(root), null, 10, Cut(), CancellationToken.None);
            Assert.Empty(page.Names);
            Assert.False(page.Complete);
            Assert.True(page.Partial);
            Assert.Equal("retired", page.Reason);
            //◇ A refused acquisition submits nothing, so a retired owner never even creates its directory.
            Assert.False(Directory.Exists(locks));
            //◇ Repeating the retirement of an owner that holds nothing stays Retired, never an invented hold.
            Assert.Equal(ReaderCloseStatus.Retired, files.Retire(Cut(), CancellationToken.None).Status);
        }

        //◆ A retirement may not report a handle retired while this owner's own native open of that exact file
        //◆  is physically acting. The slot still holds no stream at that moment, so only the acting claim
        //◆  distinguishes an empty slot from one an unfinished open can still come to own: custody stays Owed
        //◆  with the fault that establishes it. The acquisition that was already in flight then closes the
        //◆  handle it opened instead of issuing a place, and only after that actual call ended is the
        //◆  retirement physically Retired and the real file free for an independent owner.
        //◆ One slot is representative: AcquireRun/AcquireWaiter and CloseRun/CloseWaiter are the same
        //◆  Acquire/Close bodies over a slot and a file name, so the Run slot establishes this law for both.
        //◇ The hold is a real unacknowledged Windows oplock on the Run file; its break shows some real
        //◇  native open arrived, never which one. This exact acquisition's own completion signal
        //◇  independently confirms it has not returned while this body still holds the oplock, and no
        //◇  collaborator of this unit is reached inside Acquire/Close at all, so what Retire met is this
        //◇  call's own native step. An open that was not actually held would return before the concurrent
        //◇  retirement, which then answers Retired and fails this case loudly rather than passing on an
        //◇  unobserved window.
        [Fact]
        public void Retire_KeepsOwnRunCustodyOwedWhileItsNativeOpenActs_AndIssuesNoPlaceAfterwards()
        {
            string locks = _root.Sub("locks-native-acting");
            var files = new DispatchFiles(locks, TimeProvider.System);
            ReaderCloseAnswer acting = null;
            _root.UnderHeldRunOpen(files, locks, Cut(), delegate ()
            {
                Assert.True(_root.AwaitHeldRunOpen(Watchdog),
                    "no conflicting open reached the held run.lock within the bound");
                acting = files.Retire(Cut(), CancellationToken.None);
                //◇ The second half of the window: a conflicting open arrived at the held file, and this
                //◇  exact acquisition's own completion signal, read independently of that break, shows it
                //◇  had still not come back when the retirement answered.
                Assert.True(_root.HeldRunUnreturned,
                    "the acquisition's completion signal was already set, so this retirement met no "
                        + "outstanding acquisition");
            });

            Assert.True(_root.HeldRunFailure == null,
                "the held acquisition threw instead of answering: " + _root.HeldRunFailure);
            Assert.Equal(ReaderCloseStatus.Owed, acting.Status);
            Assert.Equal(RecordFault.Busy, acting.Fault);

            //◆ No place is issued to an acquisition retirement closed admission under: a handle it opened is
            //◆  closed, and a refusal the released break resolved as a live sharing conflict is equally
            //◆  lawful here. Held is not, and neither is a lapsed cut: this call's own budget was ample.
            Assert.True(_root.HeldRunStanding.HasValue, "the held acquisition answered no standing at all");
            WorkerExclusionStanding resumed = _root.HeldRunStanding.Value;
            Assert.True(resumed == WorkerExclusionStanding.Unavailable || resumed == WorkerExclusionStanding.Busy,
                "the in-flight acquisition answered " + resumed + " after retirement closed admission");

            //◆ Repeating the retirement of the same owner, now that its own call actually ended, settles it
            //◆  physically Retired rather than keeping an answered obligation owed for ever.
            ReaderCloseAnswer settled = files.Retire(Cut(), CancellationToken.None);
            Assert.Equal(ReaderCloseStatus.Retired, settled.Status);
            Assert.Equal(RecordFault.None, settled.Fault);

            //◇ Proof the file left this process rather than only this owner's memory: a second real owner
            //◇  takes the same run.lock, which a retained in-flight handle would refuse at the OS.
            var successor = new DispatchFiles(locks, TimeProvider.System);
            Assert.Equal(WorkerExclusionStanding.Held, successor.AcquireRun(Cut(), CancellationToken.None));
            Assert.Equal(ReaderCloseStatus.Retired, successor.CloseRun(Cut(), CancellationToken.None).Status);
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
