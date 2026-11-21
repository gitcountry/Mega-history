//◆ Scope: Checks the real pause's elapsed-time, cut, withdrawal and retirement duties with delivered test timers.
using System;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Threading.Tasks;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionReview.Serves_ReviewReads.Waits_ForFinalReadiness;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace Mega.Tests.TestExecutionReview.Serves_ReviewReads.Waits_ForFinalReadiness
{
    public sealed class PollPauseTest
    {
        [Fact]
        public void Pause_RearmsAnEarlyWake_AndRetirementStaysOwedUntilThatAdmittedPauseEnds()
        {
            RunPause(TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(5), p =>
            {
                DeliveredTimer first = p.Clock.NextTimer();
                Assert.Equal(TimeSpan.FromSeconds(1), first.Due);
                p.Clock.Advance(TimeSpan.FromMilliseconds(300));
                first.Fire();
                DeliveredTimer remaining = p.Clock.NextTimer();
                Assert.Equal(TimeSpan.FromMilliseconds(700), remaining.Due);
                Assert.False(p.Caller.Join(0));
                Assert.Equal(ReaderCloseStatus.Owed, p.Subject.Retire(p.Cut, CancellationToken.None).Status);
                Assert.False(p.Subject.Pause(TimeSpan.FromSeconds(1), p.Cut, CancellationToken.None));
                Assert.Equal(2, p.Clock.TimerCount);

                p.Clock.Advance(TimeSpan.FromMilliseconds(700));
                remaining.Fire();
                Assert.True(p.Caller.Join(Watchdog));
                Assert.True(p.Answer);
                Assert.Equal(ReaderCloseStatus.Retired, p.Subject.Retire(p.Cut, CancellationToken.None).Status);
            });
        }

        [Fact]
        public void Pause_EndsAtItsOriginalCutOrWithdrawal_WithoutCompletingTheRequestedInterval()
        {
            foreach (bool withdraw in new[] { false, true })
                RunPause(TimeSpan.FromSeconds(2), TimeSpan.FromMilliseconds(500), p =>
                {
                    DeliveredTimer timer = p.Clock.NextTimer();
                    Assert.Equal(TimeSpan.FromMilliseconds(500), timer.Due);
                    if (withdraw) p.Withdrawal.Cancel();
                    else
                    {
                        p.Clock.Advance(TimeSpan.FromMilliseconds(500));
                        timer.Fire();
                    }
                    Assert.True(p.Caller.Join(Watchdog));
                    Assert.False(p.Answer);
                    Assert.Equal(1, p.Clock.TimerCount);
                    Assert.Equal(ReaderCloseStatus.Retired,
                        p.Subject.Retire(p.Cut, CancellationToken.None).Status);
                });
        }

        private static readonly TimeSpan Watchdog = TimeSpan.FromSeconds(5);

        //◇ Scope: Owns the one actual pause caller, its withdrawal and the case's timer-delivery signal.
        private static void RunPause(TimeSpan poll, TimeSpan bound, Action<PauseCase> check)
        {
            var p = new PauseCase(poll, bound);
            Exception primary = null, cleanup = null;
            try { check(p); }
            catch (Exception error) { primary = error; }
            try { p.Withdrawal.Cancel(); }
            catch (Exception error) { cleanup = error; }
            try
            {
                Assert.True(p.Caller.Join(Watchdog), "the paused caller did not join after withdrawal");
                p.Clock.Armed.Dispose();
                p.Withdrawal.Dispose();
                if (p.Failure != null) ExceptionDispatchInfo.Capture(p.Failure).Throw();
            }
            catch (Exception error)
            { cleanup = cleanup == null ? error : new AggregateException(cleanup, error); }
            if (primary != null && cleanup != null) throw new AggregateException(primary, cleanup);
            if (primary != null) ExceptionDispatchInfo.Capture(primary).Throw();
            if (cleanup != null) ExceptionDispatchInfo.Capture(cleanup).Throw();
        }

        private sealed class PauseCase
        {
            internal readonly DeliveredClock Clock = new DeliveredClock();
            internal readonly CancellationTokenSource Withdrawal = new CancellationTokenSource();
            internal readonly PollPause Subject;
            internal readonly MonotonicCut Cut;
            internal readonly Thread Caller;
            internal bool? Answer;
            internal Exception Failure;

            internal PauseCase(TimeSpan poll, TimeSpan bound)
            {
                Subject = new PollPause(Clock);
                Cut = new MonotonicCut(Clock.GetTimestamp(), bound);
                Caller = new Thread(() =>
                {
                    try { Answer = Subject.Pause(poll, Cut, Withdrawal.Token); }
                    catch (Exception error) { Failure = error; }
                }) { IsBackground = true };
                Caller.Start();
            }
        }

        //◇ Scope: Moves logical time separately from explicitly delivering each timer's callback.
        private sealed class DeliveredClock : FakeTimeProvider
        {
            internal readonly AutoResetEvent Armed = new AutoResetEvent(false);
            private DeliveredTimer _latest;
            private int _count;
            internal int TimerCount { get { return Volatile.Read(ref _count); } }

            public override ITimer CreateTimer(TimerCallback callback, object state, TimeSpan due, TimeSpan period)
            {
                var timer = new DeliveredTimer(callback, state, due);
                Volatile.Write(ref _latest, timer);
                Interlocked.Increment(ref _count);
                Armed.Set();
                return timer;
            }

            internal DeliveredTimer NextTimer()
            {
                Assert.True(Armed.WaitOne(Watchdog), "the actual pause did not arm its next timer");
                return Volatile.Read(ref _latest);
            }
        }

        private sealed class DeliveredTimer : ITimer
        {
            private readonly TimerCallback _callback;
            private readonly object _state;
            private int _disposed;
            internal readonly TimeSpan Due;

            internal DeliveredTimer(TimerCallback callback, object state, TimeSpan due)
            { _callback = callback; _state = state; Due = due; }

            internal void Fire() { if (Volatile.Read(ref _disposed) == 0) _callback(_state); }
            public bool Change(TimeSpan due, TimeSpan period) { return Volatile.Read(ref _disposed) == 0; }
            public void Dispose() { Interlocked.Exchange(ref _disposed, 1); }
            public ValueTask DisposeAsync() { Dispose(); return default(ValueTask); }
        }
    }
}
