//◆ Unit cases for the dispatch exclusion over real lock files: each lock held exclusively until its holder closes it
//◆  or exits, independent locks, and nothing taken once the cut lapsed or the caller withdrew.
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

        //◇ The child exits without closing its handle, and its owned Job confirms the exit before the lock is taken
        //◇  here.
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

        //◇ The cut lapses during an open that met another holder (the third reading); with the cut still running it is
        //◇  Busy.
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

        //◇ A directory standing at the lock path fails the open for a reason other than another holder's handle.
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
