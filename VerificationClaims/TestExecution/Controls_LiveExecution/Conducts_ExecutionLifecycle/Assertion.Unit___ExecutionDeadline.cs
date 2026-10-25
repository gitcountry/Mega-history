// ◆ Cases for ExecutionDeadline over the WakeClock: one terminal timer slot, elapsed-first expiry, exact disposal and
//   bounded joins. Logical timing only; no real timer runs.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_LiveExecution.Conducts_ExecutionLifecycle;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Xunit;

namespace Mega.Tests.TestExecution.Controls_LiveExecution.Conducts_ExecutionLifecycle
{
    // [Constraint] Every wait a case makes on another thread is joined under this test's independent real-time
    //   watchdog (Watched), so a Lifetime that parks fails its case by name.
    public sealed class ExecutionDeadlineUnitTest
    {
        private static readonly TimeSpan Bound = TimeSpan.FromSeconds(10);
        private static readonly TimeSpan Watchdog = TimeSpan.FromSeconds(10);

        [Fact]
        public void Construction_CreatesNoTimer_AndHoldsNoCut()
        {
            var clock = new WakeClock();

            var deadline = new ExecutionDeadline(clock);

            Assert.Equal(0, clock.Created);
            Assert.False(deadline.Lapsed(Binding()));
        }

        // [Constraint] The one timer is armed for the cut's remainder; only a delivery after the lapse expires the run,
        //   once, and a repeated Arm with the same cut adds nothing while another cut is refused.
        [Fact]
        public void Arm_ArmsOneTimerForTheRemainder_AndExpiresOnceAfterTheLapse()
        {
            var clock = new WakeClock();
            var deadline = new ExecutionDeadline(clock);
            ExecutionBinding binding = Binding();
            MonotonicCut cut = Cut(clock);
            int expiries = 0;

            Assert.True(deadline.Arm(binding, cut, () => expiries++));
            Assert.True(deadline.Arm(binding, cut, () => expiries++));
            Assert.False(deadline.Arm(binding, new MonotonicCut(cut.EntryTimestamp, Bound + Bound), () => expiries++));
            clock.Advance(Bound);
            int delivered = clock.Deliver();
            clock.DeliverEarly();
            clock.Timer(0).Fire();

            Assert.Equal(1, clock.Created);
            Assert.Equal(Bound, clock.Timer(0).Dues[0]);
            Assert.Equal(1, delivered);
            Assert.Equal(1, expiries);
        }

        [Fact]
        public void Arm_WithAnAlreadyLapsedCut_WakesAtOnce()
        {
            var clock = new WakeClock();
            var deadline = new ExecutionDeadline(clock);
            MonotonicCut cut = Cut(clock);
            clock.Advance(Bound + Bound);
            int expiries = 0;

            Assert.True(deadline.Arm(Binding(), cut, () => expiries++));
            clock.Advance(TimeSpan.FromMilliseconds(1));
            clock.Deliver();

            Assert.Equal(TimeSpan.FromMilliseconds(1), clock.Timer(0).Dues[0]);
            Assert.Equal(1, expiries);
        }

        // [Constraint] A timer is not the clock: an early wake reads the elapsed time, does not expire the run and
        //   re-arms for exactly the remainder.
        [Fact]
        public void EarlyWake_ReArmsForTheRemainder_WithoutExpiring()
        {
            var clock = new WakeClock();
            var deadline = new ExecutionDeadline(clock);
            int expiries = 0;
            deadline.Arm(Binding(), Cut(clock), () => expiries++);
            clock.Advance(TimeSpan.FromSeconds(4));

            Assert.Equal(1, clock.DeliverEarly());

            Assert.Equal(0, expiries);
            Assert.Equal(TimeSpan.FromSeconds(6), clock.Timer(0).Dues[1]);
            clock.Advance(TimeSpan.FromSeconds(6));
            clock.Deliver();
            Assert.Equal(1, expiries);
        }

        // [Constraint] Lapsed reads the elapsed time first: with the timer's delivery held the lapse is still known,
        //   and nothing expires; another binding holds no cut here. The twin is the same reading before the lapse.
        [Fact]
        public void Lapsed_ReadsElapsedFirst_WhileTheTimerIsHeld()
        {
            var clock = new WakeClock();
            var deadline = new ExecutionDeadline(clock);
            ExecutionBinding binding = Binding();
            int expiries = 0;
            deadline.Arm(binding, Cut(clock), () => expiries++);
            clock.Advance(Bound - TimeSpan.FromTicks(1));
            bool before = deadline.Lapsed(binding);

            clock.Advance(TimeSpan.FromTicks(1));

            Assert.False(before);
            Assert.True(deadline.Lapsed(binding));
            Assert.True(deadline.Lapsed(new ExecutionBinding(new StorageRoot("root"), "EXEC-1", "activation-1")));
            Assert.False(deadline.Lapsed(new ExecutionBinding(new StorageRoot("root"), "exec-2", "activation-1")));
            Assert.Equal(0, expiries);
        }

        // [Constraint] Retired is terminal: the timer is disposed exactly once, a later Arm creates nothing, a callback
        //   already queued that begins after retirement does nothing, and a repeated Retire changes nothing.
        [Fact]
        public void Retire_DisposesTheTimerOnce_AndNothingRevivesIt()
        {
            var clock = new WakeClock();
            var deadline = new ExecutionDeadline(clock);
            ExecutionBinding binding = Binding();
            int expiries = 0;
            deadline.Arm(binding, Cut(clock), () => expiries++);
            clock.Advance(Bound);

            WorkerRetireAnswer retired = deadline.Retire(binding, Cut(clock), CancellationToken.None);
            clock.Timer(0).Fire();
            bool rearmed = deadline.Arm(binding, Cut(clock), () => expiries++);
            WorkerRetireAnswer again = deadline.Retire(binding, Cut(clock), CancellationToken.None);

            Assert.Equal(WorkerRetireAnswer.Retired, retired);
            Assert.Equal(WorkerRetireAnswer.Retired, again);
            Assert.False(rearmed);
            Assert.Equal(1, clock.Created);
            Assert.Equal(1, clock.Timer(0).Disposals);
            Assert.False(clock.Timer(0).ChangedAfterDisposal);
            Assert.Equal(0, expiries);
        }

        [Fact]
        public void Arm_LosingItsPublicationToRetire_DisposesItsTimer_AndArmsNothing()
        {
            var clock = new WakeClock();
            var deadline = new ExecutionDeadline(clock);
            ExecutionBinding binding = Binding();
            clock.BeforeCreate = () =>
            {
                clock.BeforeCreate = null;
                deadline.Retire(binding, Cut(clock), CancellationToken.None);
            };

            bool armed = deadline.Arm(binding, Cut(clock), () => { });

            Assert.False(armed);
            Assert.Equal(1, clock.Created);
            Assert.Equal(1, clock.Timer(0).Disposals);
            Assert.Equal(0, clock.Timer(0).Changes);
            Assert.False(deadline.Lapsed(binding));
        }

        // [Constraint] A Retire that arrives while an early wake's re-arming Change is in flight takes the timer from
        //   the slot but leaves its disposal to that Change, which disposes it once after applying; no Change follows
        //   a disposal. Retire answers Owed while that callback runs and Retired once it left.
        [Fact]
        public void Retire_DuringAReArm_DisposesTheTimerOnlyAfterThatChange()
        {
            var clock = new WakeClock();
            var deadline = new ExecutionDeadline(clock);
            ExecutionBinding binding = Binding();
            deadline.Arm(binding, Cut(clock), () => { });
            var entered = new ManualResetEventSlim(false);
            var release = new ManualResetEventSlim(false);
            clock.BeforeChange = timer =>
            {
                clock.BeforeChange = null;
                entered.Set();
                release.Wait(Watchdog);
            };
            Thread wake = Start(() => clock.DeliverEarly());
            Assert.True(entered.Wait(Watchdog));

            WorkerRetireAnswer whileChanging = deadline.Retire(binding, Cut(clock), Withdrawn());
            int disposedWhileChanging = clock.Timer(0).Disposals;
            release.Set();
            Assert.True(wake.Join(Watchdog));
            WorkerRetireAnswer after = Watched(() => deadline.Retire(binding, Cut(clock), CancellationToken.None));

            Assert.Equal(WorkerRetireAnswer.Owed, whileChanging);
            Assert.Equal(0, disposedWhileChanging);
            Assert.Equal(WorkerRetireAnswer.Retired, after);
            Assert.Equal(new[] { "Change", "Change", "Dispose" }, clock.Timer(0).Events);
            Assert.False(clock.Timer(0).ChangedAfterDisposal);
        }

        // [Constraint] The join waits for a running expiry only within the caller's own cut and token: a withdrawn
        //   caller is answered Owed at once, a caller whose cut lapses is answered Owed at its delivered wait timer,
        //   and once the expiry returns the join answers Retired.
        [Fact]
        public void Retire_JoinsARunningExpiry_OnlyWithinTheCallersCutAndToken()
        {
            var clock = new WakeClock();
            var deadline = new ExecutionDeadline(clock);
            ExecutionBinding binding = Binding();
            var entered = new ManualResetEventSlim(false);
            var release = new ManualResetEventSlim(false);
            deadline.Arm(binding, Cut(clock), () =>
            {
                entered.Set();
                release.Wait(Watchdog);
            });
            clock.Advance(Bound);
            Thread wake = Start(() => clock.Deliver());
            Assert.True(entered.Wait(Watchdog));

            WorkerRetireAnswer withdrawn = deadline.Retire(binding, Cut(clock), Withdrawn());
            MonotonicCut joinCut = Cut(clock);
            WorkerRetireAnswer lapsed = WorkerRetireAnswer.Retired;
            int timers = clock.Created;
            Thread join = Start(() => lapsed = deadline.Retire(binding, joinCut, CancellationToken.None));
            Assert.True(Eventually(() => clock.Created == timers + 1 && clock.Timer(timers).Armed));
            clock.Advance(Bound);
            clock.Deliver();
            Assert.True(join.Join(Watchdog));
            release.Set();
            Assert.True(wake.Join(Watchdog));
            WorkerRetireAnswer joined = Watched(() => deadline.Retire(binding, Cut(clock), CancellationToken.None));

            Assert.Equal(WorkerRetireAnswer.Owed, withdrawn);
            Assert.Equal(WorkerRetireAnswer.Owed, lapsed);
            Assert.Equal(WorkerRetireAnswer.Retired, joined);
            Assert.Equal(1, clock.Timer(0).Disposals);
        }

        // [Constraint] The expiry itself may retire the deadline (the run entered Ending): it is answered Retired at
        //   once, never waiting for itself, and the timer is disposed.
        [Fact]
        public void Retire_FromInsideTheExpiry_AnswersRetiredWithoutWaitingForItself()
        {
            var clock = new WakeClock();
            var deadline = new ExecutionDeadline(clock);
            ExecutionBinding binding = Binding();
            WorkerRetireAnswer inside = WorkerRetireAnswer.Owed;
            deadline.Arm(binding, Cut(clock), () => inside = deadline.Retire(binding, Cut(clock), CancellationToken.None));
            clock.Advance(Bound);

            Thread wake = Start(() => clock.Deliver());

            Assert.True(wake.Join(Watchdog));
            Assert.Equal(WorkerRetireAnswer.Retired, inside);
            Assert.Equal(1, clock.Timer(0).Disposals);
            Assert.Equal(WorkerRetireAnswer.Retired, Watched(() => deadline.Retire(binding, Cut(clock), CancellationToken.None)));
        }

        private static ExecutionBinding Binding()
        {
            return new ExecutionBinding(new StorageRoot("root"), "exec-1", "activation-1");
        }

        private static MonotonicCut Cut(WakeClock clock)
        {
            return new MonotonicCut(clock.GetTimestamp(), Bound);
        }

        private static CancellationToken Withdrawn()
        {
            var source = new CancellationTokenSource();
            source.Cancel();
            return source.Token;
        }

        private static Thread Start(Action action)
        {
            var thread = new Thread(() => action()) { IsBackground = true };
            thread.Start();
            return thread;
        }

        private static T Watched<T>(Func<T> call)
        {
            T answer = default(T);
            Thread thread = Start(() => answer = call());
            Assert.True(thread.Join(Watchdog), "the call did not answer within the test's watchdog");
            return answer;
        }

        private static bool Eventually(Func<bool> condition)
        {
            DateTime deadline = DateTime.UtcNow + Watchdog;
            while (!condition())
            {
                if (DateTime.UtcNow >= deadline) return false;
                Thread.Sleep(1);
            }
            return true;
        }
    }
}
