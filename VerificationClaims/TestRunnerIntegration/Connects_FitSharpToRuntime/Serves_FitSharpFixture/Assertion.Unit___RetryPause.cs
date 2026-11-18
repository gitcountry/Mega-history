//◆ Scope: Checks clock-driven retry waits, cut limits and prompt refusal of lapse/withdrawal.
using System;
using System.Runtime.ExceptionServices;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Serves_FitSharpFixture;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace Mega.Tests.TestRunnerIntegration.Connects_FitSharpToRuntime.Serves_FitSharpFixture
{
    public sealed class RetryPauseUnitTest
    {
        private static readonly TimeSpan Watchdog = TimeSpan.FromSeconds(20);

        private sealed class Clock : FakeTimeProvider
        {
            internal readonly ManualResetEventSlim Armed = new ManualResetEventSlim(false);
            internal TimeSpan Due;

            public override ITimer CreateTimer(TimerCallback callback, object state, TimeSpan dueTime, TimeSpan period)
            {
                ITimer timer = base.CreateTimer(callback, state, dueTime, period);
                Due = dueTime;
                Armed.Set();
                return timer;
            }
        }

        [Fact]
        public void Pause_WaitsOneIntervalOnTheClock_AndNeverPastTheCutsRemainder()
        {
            var clock = new Clock();
            var cut = new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromSeconds(10));
            RunPause(clock, cut, done =>
            {
                Assert.True(clock.Armed.Wait(Watchdog));
                Assert.Equal(TimeSpan.FromMilliseconds(100), clock.Due);
                Assert.False(done.Wait(TimeSpan.FromMilliseconds(200)));
                clock.Advance(TimeSpan.FromMilliseconds(100));
                Assert.True(done.Wait(Watchdog));
            });
            var shortClock = new Clock();
            var shortCut = new MonotonicCut(shortClock.GetTimestamp(), TimeSpan.FromMilliseconds(30));
            RunPause(shortClock, shortCut, done =>
            {
                Assert.True(shortClock.Armed.Wait(Watchdog));
                Assert.Equal(TimeSpan.FromMilliseconds(30), shortClock.Due);
                shortClock.Advance(TimeSpan.FromMilliseconds(30));
                Assert.True(done.Wait(Watchdog));
            });
        }

        [Fact]
        public void Pause_JoinsItsCallerAndPreservesAnAssertionFailure_BeforeTheClockAdvances()
        {
            var clock = new Clock();
            var failure = new InvalidOperationException("assertion before clock advance");
            Exception observed = Assert.Throws<InvalidOperationException>(() =>
                RunPause(clock, new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromSeconds(10)), done =>
                {
                    Assert.True(clock.Armed.Wait(Watchdog));
                    throw failure;
                }));
            Assert.Same(failure, observed);
        }

        private static void RunPause(Clock clock, MonotonicCut cut, Action<ManualResetEventSlim> check)
        {
            var cancellation = new CancellationTokenSource();
            var done = new ManualResetEventSlim(false);
            Exception primary = null, caller = null;
            var waiting = new Thread(() =>
            {
                try { new RetryPause(clock).Pause(cut, cancellation.Token); }
                catch (Exception error) { caller = error; }
                finally { done.Set(); }
            });
            waiting.Start();
            try { check(done); }
            catch (Exception error) { primary = error; }
            cancellation.Cancel();
            if (!waiting.Join(Watchdog))
                caller = new InvalidOperationException("the retry-pause caller did not join after cancellation");
            else
            {
                cancellation.Dispose();
                done.Dispose();
                clock.Armed.Dispose();
            }
            if (primary != null && caller != null) throw new AggregateException(primary, caller);
            if (caller != null) ExceptionDispatchInfo.Capture(caller).Throw();
            if (primary != null) ExceptionDispatchInfo.Capture(primary).Throw();
        }

        [Fact]
        public void Pause_ReturnsAtOnce_ForALapsedCutOrAWithdrawnCaller_ArmingNothing()
        {
            var clock = new Clock();
            var pause = new RetryPause(clock);
            var lapsed = new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromSeconds(1));
            clock.Advance(TimeSpan.FromSeconds(1));
            pause.Pause(lapsed, CancellationToken.None);
            using (var withdrawn = new CancellationTokenSource())
            {
                withdrawn.Cancel();
                pause.Pause(new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromSeconds(10)), withdrawn.Token);
            }
            Assert.False(clock.Armed.IsSet);
            clock.Armed.Dispose();
        }
    }
}
