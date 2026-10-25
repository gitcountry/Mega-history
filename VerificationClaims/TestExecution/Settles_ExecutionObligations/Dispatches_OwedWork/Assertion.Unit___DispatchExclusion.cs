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
                Assert.Equal(DispatchHoldStatus.Held, exclusion.TryTake(DispatchLock.Waiter, Cut(), CancellationToken.None).Status);
                Assert.True(child.StopAndAwaitExit(), "the lock holder did not exit with confirmed cleanup");
                DispatchHold run = exclusion.TryTake(DispatchLock.Run, Cut(), CancellationToken.None);
                Assert.Equal(DispatchHoldStatus.Held, run.Status);
                exclusion.Close(run);
                exclusion.Close(new DispatchHold(DispatchHoldStatus.Held, DispatchLock.Waiter));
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
    }
}
