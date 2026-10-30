// ◆ Unit cases for the dispatch exclusion over real lock files: each lock held exclusively until its holder closes it
//   or exits, independent locks, and nothing taken once the cut lapsed or the caller withdrew.
using System;
using System.IO;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Settles_ExecutionObligations.Dispatches_OwedWork;
using Xunit;

namespace Mega.Tests.TestExecution.Settles_ExecutionObligations.Dispatches_OwedWork
{
    public sealed class DispatchExclusionUnitTest : IDisposable
    {
        private readonly string _directory = Path.Combine(Path.GetTempPath(), "so-dispatch-" + Guid.NewGuid().ToString("N"));

        public void Dispose()
        {
            try { if (Directory.Exists(_directory)) Directory.Delete(_directory, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }

        private static MonotonicCut Cut() { return new MonotonicCut(TimeProvider.System.GetTimestamp(), TimeSpan.FromSeconds(30)); }

        // [Constraint] one holder at a time per lock across instances: a second instance is Busy until the first
        //   closes, the holder itself is Busy on a second take, and Run and Waiter are independent locks; closing a
        //   hold that is not Held, or closing twice, changes nothing.
        [Fact]
        public void TryTake_HoldsEachLockExclusively_UntilItsHolderCloses()
        {
            var first = new DispatchExclusion(_directory, TimeProvider.System);
            var second = new DispatchExclusion(_directory, TimeProvider.System);
            DispatchHold run = first.TryTake(DispatchLock.Run, Cut(), CancellationToken.None);
            try
            {
                Assert.Equal(DispatchHoldStatus.Held, run.Status);
                Assert.Equal(DispatchHoldStatus.Busy, second.TryTake(DispatchLock.Run, Cut(), CancellationToken.None).Status);
                Assert.Equal(DispatchHoldStatus.Busy, first.TryTake(DispatchLock.Run, Cut(), CancellationToken.None).Status);
                DispatchHold waiter = second.TryTake(DispatchLock.Waiter, Cut(), CancellationToken.None);
                Assert.Equal(DispatchHoldStatus.Held, waiter.Status);
                Assert.Equal(DispatchHoldStatus.Busy, first.TryTake(DispatchLock.Waiter, Cut(), CancellationToken.None).Status);
                second.Close(waiter);

                second.Close(new DispatchHold(DispatchHoldStatus.Busy, DispatchLock.Run));
                Assert.Equal(DispatchHoldStatus.Busy, second.TryTake(DispatchLock.Run, Cut(), CancellationToken.None).Status);
                first.Close(run);
                first.Close(run);
                DispatchHold taken = second.TryTake(DispatchLock.Run, Cut(), CancellationToken.None);
                Assert.Equal(DispatchHoldStatus.Held, taken.Status);
                second.Close(taken);
                Assert.True(File.Exists(Path.Combine(_directory, "run.lock")) && File.Exists(Path.Combine(_directory, "waiter.lock")));
            }
            finally { first.Close(run); }
        }

        // [Constraint] another process's hold makes the lock Busy here, and the hold ends with that process's exit:
        //   the child exits without closing its handle, and once its owned Job confirms the exit the lock is Held.
        [Fact]
        public void TryTake_IsBusyWhileAnotherProcessHolds_AndHeldOnceThatProcessExited()
        {
            Directory.CreateDirectory(_directory);
            var exclusion = new DispatchExclusion(_directory, TimeProvider.System);
            using (var child = new LockHolderChild(Path.Combine(_directory, "run.lock")))
            {
                Assert.Equal(DispatchHoldStatus.Busy, exclusion.TryTake(DispatchLock.Run, Cut(), CancellationToken.None).Status);
                DispatchHold waiter = exclusion.TryTake(DispatchLock.Waiter, Cut(), CancellationToken.None);
                Assert.Equal(DispatchHoldStatus.Held, waiter.Status);
                Assert.True(child.StopAndAwaitExit(), "the lock holder did not exit with confirmed cleanup");
                DispatchHold run = exclusion.TryTake(DispatchLock.Run, Cut(), CancellationToken.None);
                Assert.Equal(DispatchHoldStatus.Held, run.Status);
                exclusion.Close(run);
                exclusion.Close(waiter);
            }
        }

        // [Constraint] nothing is submitted once the cut lapsed (Expired) or the caller withdrew (Unavailable): the
        //   configured directory is not even created; an unusable directory (relative, or beneath a file) is
        //   Unavailable; a healthy take in a missing directory creates it.
        [Fact]
        public void TryTake_SubmitsNothing_OnceTheCutLapsedOrTheCallerWithdrew()
        {
            var exclusion = new DispatchExclusion(_directory, TimeProvider.System);
            Assert.Equal(DispatchHoldStatus.Expired, exclusion.TryTake(DispatchLock.Run, new MonotonicCut(TimeProvider.System.GetTimestamp(), TimeSpan.Zero), CancellationToken.None).Status);
            using (var withdrawn = new CancellationTokenSource())
            {
                withdrawn.Cancel();
                Assert.Equal(DispatchHoldStatus.Unavailable, exclusion.TryTake(DispatchLock.Waiter, Cut(), withdrawn.Token).Status);
            }
            Assert.False(Directory.Exists(_directory), "a refused take created the directory");

            Assert.Equal(DispatchHoldStatus.Unavailable, new DispatchExclusion("relative-dispatch", TimeProvider.System).TryTake(DispatchLock.Run, Cut(), CancellationToken.None).Status);
            Directory.CreateDirectory(_directory);
            string file = Path.Combine(_directory, "a-file");
            File.WriteAllText(file, "x");
            Assert.Equal(DispatchHoldStatus.Unavailable, new DispatchExclusion(Path.Combine(file, "below"), TimeProvider.System).TryTake(DispatchLock.Run, Cut(), CancellationToken.None).Status);

            string fresh = Path.Combine(_directory, "fresh");
            var created = new DispatchExclusion(fresh, TimeProvider.System);
            DispatchHold held = created.TryTake(DispatchLock.Run, Cut(), CancellationToken.None);
            Assert.True(held.Status == DispatchHoldStatus.Held && File.Exists(Path.Combine(fresh, "run.lock")), "healthy take: " + held.Status);
            created.Close(held);
        }

        // [Constraint] Close releases only the exact hold it issued: after take A, close A, take B, a stale close of A
        //   (and a Held hold another instance issued) leaves B held, so a second instance stays Busy until B closes.
        [Fact]
        public void Close_ReleasesOnlyTheExactHoldItIssued()
        {
            var first = new DispatchExclusion(_directory, TimeProvider.System);
            var second = new DispatchExclusion(_directory, TimeProvider.System);
            DispatchHold a = first.TryTake(DispatchLock.Run, Cut(), CancellationToken.None);
            first.Close(a);
            DispatchHold b = first.TryTake(DispatchLock.Run, Cut(), CancellationToken.None);
            DispatchHold foreign = second.TryTake(DispatchLock.Waiter, Cut(), CancellationToken.None);
            try
            {
                Assert.True(a.Status == DispatchHoldStatus.Held && b.Status == DispatchHoldStatus.Held && foreign.Status == DispatchHoldStatus.Held);
                first.Close(a);
                first.Close(new DispatchHold(DispatchHoldStatus.Held, DispatchLock.Run));
                Assert.Equal(DispatchHoldStatus.Busy, second.TryTake(DispatchLock.Run, Cut(), CancellationToken.None).Status);
                first.Close(foreign);
                Assert.Equal(DispatchHoldStatus.Busy, first.TryTake(DispatchLock.Waiter, Cut(), CancellationToken.None).Status);
            }
            finally
            {
                first.Close(b);
                second.Close(foreign);
            }
            DispatchHold after = second.TryTake(DispatchLock.Run, Cut(), CancellationToken.None);
            Assert.Equal(DispatchHoldStatus.Held, after.Status);
            second.Close(after);
        }

        // [Constraint] the Waiter side of exact-hold Close: after take A, close A, take B, a stale close of A leaves B
        //   held, so a second instance stays Busy on Waiter until B closes.
        [Fact]
        public void Close_ReleasesOnlyTheExactWaiterHoldItIssued()
        {
            var first = new DispatchExclusion(_directory, TimeProvider.System);
            var second = new DispatchExclusion(_directory, TimeProvider.System);
            DispatchHold a = first.TryTake(DispatchLock.Waiter, Cut(), CancellationToken.None);
            first.Close(a);
            DispatchHold b = first.TryTake(DispatchLock.Waiter, Cut(), CancellationToken.None);
            try
            {
                Assert.True(a.Status == DispatchHoldStatus.Held && b.Status == DispatchHoldStatus.Held);
                first.Close(a);
                Assert.Equal(DispatchHoldStatus.Busy, second.TryTake(DispatchLock.Waiter, Cut(), CancellationToken.None).Status);
            }
            finally { first.Close(b); }
            DispatchHold after = second.TryTake(DispatchLock.Waiter, Cut(), CancellationToken.None);
            Assert.Equal(DispatchHoldStatus.Held, after.Status);
            second.Close(after);
        }

        // [Constraint] elapsed first: a lapsed cut answers Expired for a lock this instance already holds (not Busy),
        //   and with a withdrawn token too (not Unavailable); the held lock stays held.
        [Fact]
        public void TryTake_AnswersExpiredFirst_ForAnOwnHeldLock_AndForAWithdrawnCaller()
        {
            var exclusion = new DispatchExclusion(_directory, TimeProvider.System);
            var lapsed = new MonotonicCut(TimeProvider.System.GetTimestamp(), TimeSpan.Zero);
            DispatchHold run = exclusion.TryTake(DispatchLock.Run, Cut(), CancellationToken.None);
            try
            {
                Assert.Equal(DispatchHoldStatus.Held, run.Status);
                Assert.Equal(DispatchHoldStatus.Expired, exclusion.TryTake(DispatchLock.Run, lapsed, CancellationToken.None).Status);
                using (var withdrawn = new CancellationTokenSource())
                {
                    withdrawn.Cancel();
                    Assert.Equal(DispatchHoldStatus.Expired, exclusion.TryTake(DispatchLock.Waiter, lapsed, withdrawn.Token).Status);
                }
                Assert.Equal(DispatchHoldStatus.Busy, new DispatchExclusion(_directory, TimeProvider.System).TryTake(DispatchLock.Run, Cut(), CancellationToken.None).Status);
            }
            finally { exclusion.Close(run); }
        }

        // [Constraint] the cut is read again after a sharing violation: when it lapsed during an open that met another
        //   holder, the answer is Expired (the third reading), not Busy; with the cut still running it is Busy.
        [Fact]
        public void TryTake_AnswersExpired_WhenTheCutLapsedDuringAnOpenThatMetAnotherHolder()
        {
            var holder = new DispatchExclusion(_directory, TimeProvider.System);
            DispatchHold held = holder.TryTake(DispatchLock.Run, Cut(), CancellationToken.None);
            try
            {
                Assert.Equal(DispatchHoldStatus.Held, held.Status);
                var duringOpen = new ReadingLapseClock(2);
                DispatchHold lapsed = new DispatchExclusion(_directory, duringOpen).TryTake(DispatchLock.Run, new MonotonicCut(duringOpen.Entry, TimeSpan.FromSeconds(30)), CancellationToken.None);
                Assert.Equal(DispatchHoldStatus.Expired, lapsed.Status);
                Assert.True(duringOpen.Readings == 3, "read the cut " + duringOpen.Readings + " times");
                var running = new ReadingLapseClock(100);
                Assert.Equal(DispatchHoldStatus.Busy, new DispatchExclusion(_directory, running).TryTake(DispatchLock.Run, new MonotonicCut(running.Entry, TimeSpan.FromSeconds(30)), CancellationToken.None).Status);
            }
            finally { holder.Close(held); }
        }

        // [Constraint] the cut is checked between the native steps and after the open: a lapse after the directory step
        //   answers Expired with the directory present and no lock file opened; a lapse during the open answers Expired
        //   and closes the handle again, so another instance takes the lock.
        [Fact]
        public void TryTake_AnswersExpired_WhenTheCutLapsesBetweenOrAfterItsNativeSteps()
        {
            var beforeOpen = new ReadingLapseClock(1);
            DispatchHold lapsed = new DispatchExclusion(_directory, beforeOpen).TryTake(DispatchLock.Run, new MonotonicCut(beforeOpen.Entry, TimeSpan.FromSeconds(30)), CancellationToken.None);
            Assert.Equal(DispatchHoldStatus.Expired, lapsed.Status);
            Assert.True(Directory.Exists(_directory) && !File.Exists(Path.Combine(_directory, "run.lock")), "a lock file was opened after the lapse");

            var afterOpen = new ReadingLapseClock(2);
            DispatchHold late = new DispatchExclusion(_directory, afterOpen).TryTake(DispatchLock.Run, new MonotonicCut(afterOpen.Entry, TimeSpan.FromSeconds(30)), CancellationToken.None);
            Assert.Equal(DispatchHoldStatus.Expired, late.Status);
            Assert.True(afterOpen.Readings == 3, "read the cut " + afterOpen.Readings + " times");
            var other = new DispatchExclusion(_directory, TimeProvider.System);
            DispatchHold taken = other.TryTake(DispatchLock.Run, Cut(), CancellationToken.None);
            Assert.Equal(DispatchHoldStatus.Held, taken.Status);
            other.Close(taken);
        }

        // [Constraint] only another holder's handle is Busy: a directory standing at the lock path fails the open for
        //   another reason and answers Unavailable, while the independent lock still takes.
        [Fact]
        public void TryTake_IsUnavailable_WhenTheOpenFailsForAnotherReason()
        {
            Directory.CreateDirectory(Path.Combine(_directory, "run.lock"));
            var exclusion = new DispatchExclusion(_directory, TimeProvider.System);
            Assert.Equal(DispatchHoldStatus.Unavailable, exclusion.TryTake(DispatchLock.Run, Cut(), CancellationToken.None).Status);
            DispatchHold waiter = exclusion.TryTake(DispatchLock.Waiter, Cut(), CancellationToken.None);
            Assert.Equal(DispatchHoldStatus.Held, waiter.Status);
            exclusion.Close(waiter);
        }
    }
}
