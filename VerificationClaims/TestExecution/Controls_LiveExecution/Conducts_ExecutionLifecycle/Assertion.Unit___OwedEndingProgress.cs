//◆ Cases for OwedEndingProgress over the WakeClock: the bounded backoff, one pending wake-up, one attempt at a time
//◆  with no lost coalesced wake-up, and a terminal retirement with bounded joins.
using System;
using System.Collections.Generic;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_LiveExecution.Conducts_ExecutionLifecycle;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Xunit;

namespace Mega.Tests.TestExecution.Controls_LiveExecution.Conducts_ExecutionLifecycle
{
    //◇ Every wait a case makes on another thread is joined under this test's independent real-time watchdog, so a
    //◇  Lifetime that parks fails its case by name.
    public sealed class OwedEndingProgressUnitTest
    {
        private static readonly TimeSpan Bound = TimeSpan.FromSeconds(10);
        private static readonly TimeSpan Watchdog = TimeSpan.FromSeconds(10);
        private static readonly TimeSpan Second = TimeSpan.FromSeconds(1);

        [Fact]
        public void Construction_CreatesNoTimer()
        {
            var clock = new WakeClock();

            new OwedEndingProgress(clock);

            Assert.Equal(0, clock.Created);
        }

        [Fact]
        public void Schedule_FollowsTheBoundedBackoff_WithOneTimerAndOnePendingWakeUp()
        {
            var clock = new WakeClock();
            var progress = new OwedEndingProgress(clock);
            ExecutionBinding binding = Binding();

            Assert.True(progress.Schedule(binding, false, () => { }));
            for (int i = 0; i < 7; i++) Assert.True(progress.Schedule(binding, false, () => { }));
            Assert.True(progress.Schedule(binding, true, () => { }));
            Assert.True(progress.Schedule(binding, false, () => { }));

            Assert.Equal(1, clock.Created);
            Assert.Equal(new[] { 1, 2, 4, 8, 16, 32, 60, 60, 1, 2 }, Seconds(clock.Timer(0)));
            Assert.Equal(1, clock.DeliverEarly());
            Assert.Equal(0, clock.DeliverEarly());
        }

        [Fact]
        public void Wake_RunsTheLatestAttemptOnce_PerDue()
        {
            var clock = new WakeClock();
            var progress = new OwedEndingProgress(clock);
            int first = 0, latest = 0;
            progress.Schedule(Binding(), true, () => first++);
            progress.Schedule(Binding(), true, () => latest++);
            clock.Advance(Second);

            int delivered = clock.Deliver();
            clock.Timer(0).Fire();

            Assert.Equal(1, delivered);
            Assert.Equal(0, first);
            Assert.Equal(2, latest);
        }

        [Fact]
        public void Wake_WhileAnAttemptRuns_IsCoalesced_NeverConcurrent_AndNotLost()
        {
            var clock = new WakeClock();
            var progress = new OwedEndingProgress(clock);
            ExecutionBinding binding = Binding();
            var entered = new ManualResetEventSlim(false);
            var release = new ManualResetEventSlim(false);
            int attempts = 0, concurrent = 0, widest = 0;
            Action attempt = () =>
            {
                int now = Interlocked.Increment(ref concurrent);
                widest = Math.Max(widest, now);
                Interlocked.Increment(ref attempts);
                if (attempts == 1)
                {
                    entered.Set();
                    release.Wait(Watchdog);
                }
                Interlocked.Decrement(ref concurrent);
            };
            progress.Schedule(binding, true, attempt);
            clock.Advance(Second);
            Running first = Start(() => clock.Deliver());
            Assert.True(entered.Wait(Watchdog));
            progress.Schedule(binding, false, attempt);

            int coalesced = clock.DeliverEarly();
            release.Set();
            Assert.True(first.Join(Watchdog));
            TimeSpan rearmed = Last(clock.Timer(0));
            clock.Advance(TimeSpan.FromMilliseconds(1));
            clock.Deliver();

            Assert.Equal(1, coalesced);
            Assert.Equal(TimeSpan.FromMilliseconds(1), rearmed);
            Assert.Equal(2, attempts);
            Assert.Equal(1, widest);
            ScheduledAfterTheCoalescedDue_KeepsItsOwnDelay();
        }

        [Fact]
        public void Retire_DisposesTheTimerOnce_AndNoAttemptRunsAfterIt()
        {
            var clock = new WakeClock();
            var progress = new OwedEndingProgress(clock);
            ExecutionBinding binding = Binding();
            int attempts = 0;
            progress.Schedule(binding, true, () => attempts++);

            WorkerRetireAnswer retired = progress.Retire(binding, Cut(clock), CancellationToken.None);
            clock.Timer(0).Fire();
            bool scheduled = progress.Schedule(binding, true, () => attempts++);

            Assert.Equal(WorkerRetireAnswer.Retired, retired);
            Assert.False(scheduled);
            Assert.Equal(1, clock.Created);
            Assert.Equal(1, clock.Timer(0).Disposals);
            Assert.False(clock.Timer(0).ChangedAfterDisposal);
            Assert.Equal(0, attempts);
        }

        [Fact]
        public void Retire_JoinsARunningAttemptWithinTheCallersToken_AndNeverWaitsForItself()
        {
            var clock = new WakeClock();
            var progress = new OwedEndingProgress(clock);
            ExecutionBinding binding = Binding();
            var entered = new ManualResetEventSlim(false);
            var release = new ManualResetEventSlim(false);
            progress.Schedule(binding, true, () =>
            {
                entered.Set();
                release.Wait(Watchdog);
            });
            clock.Advance(Second);
            Running wake = Start(() => clock.Deliver());
            Assert.True(entered.Wait(Watchdog));

            WorkerRetireAnswer withdrawn = progress.Retire(binding, Cut(clock), Withdrawn());
            release.Set();
            Assert.True(wake.Join(Watchdog));
            WorkerRetireAnswer joined = Watched(() => progress.Retire(binding, Cut(clock), CancellationToken.None));
            var selfClock = new WakeClock();
            var self = new OwedEndingProgress(selfClock);
            WorkerRetireAnswer inside = WorkerRetireAnswer.Owed;
            self.Schedule(binding, true, () => inside = self.Retire(binding, Cut(selfClock), CancellationToken.None));
            selfClock.Advance(Second);
            Running selfWake = Start(() => selfClock.Deliver());

            Assert.True(selfWake.Join(Watchdog));
            Assert.Equal(WorkerRetireAnswer.Owed, withdrawn);
            Assert.Equal(WorkerRetireAnswer.Retired, joined);
            Assert.Equal(WorkerRetireAnswer.Retired, inside);
            Assert.Equal(1, selfClock.Timer(0).Disposals);
        }

        [Fact]
        public void Retire_FromInsideTheAttempt_AfterACoalescedDue_AnswersRetired()
        {
            var clock = new WakeClock();
            var progress = new OwedEndingProgress(clock);
            ExecutionBinding binding = Binding();
            var entered = new ManualResetEventSlim(false);
            var release = new ManualResetEventSlim(false);
            WorkerRetireAnswer inside = WorkerRetireAnswer.Owed;
            progress.Schedule(binding, true, () =>
            {
                entered.Set();
                release.Wait(Watchdog);
                inside = progress.Retire(binding, Cut(clock), CancellationToken.None);
            });
            clock.Advance(Second);
            Running wake = Start(() => clock.Deliver());
            Assert.True(entered.Wait(Watchdog));

            clock.Timer(0).Fire();
            release.Set();
            Assert.True(wake.Join(Watchdog));

            Assert.Equal(WorkerRetireAnswer.Retired, inside);
            Assert.Equal(new[] { "Change", "Dispose" }, clock.Timer(0).Events);
        }

        [Fact]
        public void Schedule_LosingItsPublicationToRetire_DisposesItsTimer_AndSchedulesNothing()
        {
            var clock = new WakeClock();
            var progress = new OwedEndingProgress(clock);
            ExecutionBinding binding = Binding();
            clock.BeforeCreate = () =>
            {
                clock.BeforeCreate = null;
                progress.Retire(binding, Cut(clock), CancellationToken.None);
            };

            bool scheduled = progress.Schedule(binding, true, () => { });

            Assert.False(scheduled);
            Assert.Equal(1, clock.Created);
            Assert.Equal(1, clock.Timer(0).Disposals);
            Assert.Equal(0, clock.Timer(0).Changes);
        }

        [Fact]
        public void Retire_DuringASchedulesChange_DisposesTheTimerOnlyAfterThatChange()
        {
            Assert.Equal(new[] { "Change", "Dispose" }, RetiredDuringTheChangeOfSchedule(1));
            Assert.Equal(new[] { "Change", "Change", "Dispose" }, RetiredDuringTheChangeOfSchedule(2));
        }

        [Fact]
        public void Retire_DuringTheCoalescedReArm_DisposesTheTimerOnlyAfterThatChange()
        {
            var clock = new WakeClock();
            var progress = new OwedEndingProgress(clock);
            ExecutionBinding binding = Binding();
            var entered = new ManualResetEventSlim(false);
            var release = new ManualResetEventSlim(false);
            var changing = new ManualResetEventSlim(false);
            var proceed = new ManualResetEventSlim(false);
            progress.Schedule(binding, true, () =>
            {
                entered.Set();
                release.Wait(Watchdog);
            });
            clock.Advance(Second);
            Running wake = Start(() => clock.Deliver());
            Assert.True(entered.Wait(Watchdog));
            clock.Timer(0).Fire();
            clock.BeforeChange = timer =>
            {
                clock.BeforeChange = null;
                changing.Set();
                proceed.Wait(Watchdog);
            };
            release.Set();
            Assert.True(changing.Wait(Watchdog));

            WorkerRetireAnswer whileChanging = Watched(() => progress.Retire(binding, Cut(clock), CancellationToken.None));
            int disposedWhileChanging = clock.Timer(0).Disposals;
            proceed.Set();
            Assert.True(wake.Join(Watchdog));

            Assert.Equal(WorkerRetireAnswer.Retired, whileChanging);
            Assert.Equal(0, disposedWhileChanging);
            Assert.Equal(new[] { "Change", "Change", "Dispose" }, clock.Timer(0).Events);
            Assert.Equal(TimeSpan.FromMilliseconds(1), clock.Timer(0).Dues[1]);
            Assert.False(clock.Timer(0).ChangedAfterDisposal);
        }

        [Fact]
        public void Retire_JoinsARunningAttempt_OnlyWithinTheCallersCut()
        {
            var clock = new WakeClock();
            var progress = new OwedEndingProgress(clock);
            ExecutionBinding binding = Binding();
            var entered = new ManualResetEventSlim(false);
            var release = new ManualResetEventSlim(false);
            progress.Schedule(binding, true, () =>
            {
                entered.Set();
                release.Wait(Watchdog);
            });
            clock.Advance(Second);
            Running wake = Start(() => clock.Deliver());
            Assert.True(entered.Wait(Watchdog));

            MonotonicCut joinCut = Cut(clock);
            WorkerRetireAnswer lapsed = WorkerRetireAnswer.Retired;
            int timers = clock.Created;
            Running join = Start(() => lapsed = progress.Retire(binding, joinCut, CancellationToken.None));
            Assert.True(Eventually(() => clock.Created == timers + 1 && clock.Timer(timers).Armed));
            clock.Advance(Bound);
            clock.Deliver();
            Assert.True(join.Join(Watchdog));
            release.Set();
            Assert.True(wake.Join(Watchdog));
            WorkerRetireAnswer joined = Watched(() => progress.Retire(binding, Cut(clock), CancellationToken.None));

            Assert.Equal(WorkerRetireAnswer.Owed, lapsed);
            Assert.Equal(WorkerRetireAnswer.Retired, joined);
            Assert.Equal(1, clock.Timer(0).Disposals);
        }

        private static IReadOnlyList<string> RetiredDuringTheChangeOfSchedule(int nth)
        {
            var clock = new WakeClock();
            var progress = new OwedEndingProgress(clock);
            ExecutionBinding binding = Binding();
            for (int i = 1; i < nth; i++) progress.Schedule(binding, true, () => { });
            var entered = new ManualResetEventSlim(false);
            var release = new ManualResetEventSlim(false);
            clock.BeforeChange = timer =>
            {
                clock.BeforeChange = null;
                entered.Set();
                release.Wait(Watchdog);
            };
            bool scheduled = false;
            Running schedule = Start(() => scheduled = progress.Schedule(binding, true, () => { }));
            Assert.True(entered.Wait(Watchdog));

            WorkerRetireAnswer whileChanging = Watched(() => progress.Retire(binding, Cut(clock), CancellationToken.None));
            int disposedWhileChanging = clock.Timer(0).Disposals;
            release.Set();
            Assert.True(schedule.Join(Watchdog));

            Assert.True(scheduled);
            Assert.Equal(WorkerRetireAnswer.Retired, whileChanging);
            Assert.Equal(0, disposedWhileChanging);
            Assert.False(clock.Timer(0).ChangedAfterDisposal);
            return clock.Timer(0).Events;
        }

        private static void ScheduledAfterTheCoalescedDue_KeepsItsOwnDelay()
        {
            var clock = new WakeClock();
            var progress = new OwedEndingProgress(clock);
            ExecutionBinding binding = Binding();
            var entered = new ManualResetEventSlim(false);
            var release = new ManualResetEventSlim(false);
            int attempts = 0;
            Action attempt = null;
            attempt = () =>
            {
                attempts++;
                if (attempts > 1) return;
                entered.Set();
                release.Wait(Watchdog);
                progress.Schedule(binding, false, attempt);
            };
            progress.Schedule(binding, true, attempt);
            clock.Advance(Second);
            Running first = Start(() => clock.Deliver());
            Assert.True(entered.Wait(Watchdog));
            progress.Schedule(binding, true, attempt);

            Assert.Equal(1, clock.DeliverEarly());
            release.Set();
            Assert.True(first.Join(Watchdog));

            Assert.Equal(TimeSpan.FromSeconds(2), Last(clock.Timer(0)));
            Assert.Equal(1, attempts);
        }

        private static int[] Seconds(WakeClock.WakeTimer timer)
        {
            var dues = timer.Dues;
            var seconds = new int[dues.Count];
            for (int i = 0; i < dues.Count; i++) seconds[i] = (int)dues[i].TotalSeconds;
            return seconds;
        }

        private static TimeSpan Last(WakeClock.WakeTimer timer)
        {
            var dues = timer.Dues;
            return dues[dues.Count - 1];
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

        private static Running Start(Action action)
        {
            return new Running(action);
        }

        //◆ A case thread whose exception is kept and rethrown on its join, so a failure inside it fails
        //◆  the calling Fact by name instead of the test host.
        private sealed class Running
        {
            private readonly Thread _thread;
            private Exception _failure;

            internal Running(Action action)
            {
                _thread = new Thread(() =>
                {
                    try { action(); }
                    catch (Exception failure) { _failure = failure; }
                }) { IsBackground = true };
                _thread.Start();
            }

            internal bool Join(TimeSpan within)
            {
                bool joined = _thread.Join(within);
                if (joined && _failure != null) throw new InvalidOperationException("a case thread failed", _failure);
                return joined;
            }
        }

        private static T Watched<T>(Func<T> call)
        {
            T answer = default(T);
            Running thread = Start(() => answer = call());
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
