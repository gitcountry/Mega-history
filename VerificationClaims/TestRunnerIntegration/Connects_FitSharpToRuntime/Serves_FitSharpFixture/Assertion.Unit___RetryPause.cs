//◆ Scope:        Checks clock-driven retry waits, cut limits and prompt refusal of lapse/withdrawal.
//◆ Best-known arts: deterministic FakeTimeProvider tests.
//◇ Minimal sufficiency: one bounded wait mechanism; no real sleep-based oracle.
using System;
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
            var pause = new RetryPause(clock);
            var cut = new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromSeconds(10));
            var done = new ManualResetEventSlim(false);
            var waiting = new Thread(() => { pause.Pause(cut, CancellationToken.None); done.Set(); });
            waiting.Start();
            Assert.True(clock.Armed.Wait(Watchdog));
            Assert.Equal(TimeSpan.FromMilliseconds(100), clock.Due);
            Assert.False(done.Wait(TimeSpan.FromMilliseconds(200)));
            clock.Advance(TimeSpan.FromMilliseconds(100));
            Assert.True(done.Wait(Watchdog));
            Assert.True(waiting.Join(Watchdog));
            var shortClock = new Clock();
            var shortCut = new MonotonicCut(shortClock.GetTimestamp(), TimeSpan.FromMilliseconds(30));
            var shortWaiting = new Thread(() => new RetryPause(shortClock).Pause(shortCut, CancellationToken.None));
            shortWaiting.Start();
            Assert.True(shortClock.Armed.Wait(Watchdog));
            Assert.Equal(TimeSpan.FromMilliseconds(30), shortClock.Due);
            shortClock.Advance(TimeSpan.FromMilliseconds(30));
            Assert.True(shortWaiting.Join(Watchdog));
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
        }
    }
}
