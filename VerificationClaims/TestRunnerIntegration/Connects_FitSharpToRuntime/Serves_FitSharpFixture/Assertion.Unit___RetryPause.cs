//◆ Scope: Checks clock-driven retry waits, cut limits and prompt refusal of lapse/withdrawal.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Serves_FitSharpFixture;
using Xunit;

namespace Mega.Tests.TestRunnerIntegration.Connects_FitSharpToRuntime.Serves_FitSharpFixture
{
    public sealed class RetryPauseUnitTest
    {
        private static readonly TimeSpan Watchdog = TimeSpan.FromSeconds(20);

        [Fact]
        public void Pause_WaitsOneIntervalOnTheClock_AndNeverPastTheCutsRemainder()
        {
            var clock = new PacedCallerSetup.Clock();
            var cut = new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromSeconds(10));
            PacedCallerSetup.Run(clock, token => new RetryPause(clock).Pause(cut, token), waiting =>
            {
                Assert.True(clock.TimerCreated.Wait(Watchdog));
                Assert.Equal(TimeSpan.FromMilliseconds(100), clock.Due);
                Assert.False(waiting.Join(TimeSpan.FromMilliseconds(200)));
                clock.Advance(TimeSpan.FromMilliseconds(100));
                Assert.True(waiting.Join(Watchdog));
            });
            var shortClock = new PacedCallerSetup.Clock();
            var shortCut = new MonotonicCut(shortClock.GetTimestamp(), TimeSpan.FromMilliseconds(30));
            PacedCallerSetup.Run(shortClock, token => new RetryPause(shortClock).Pause(shortCut, token), waiting =>
            {
                Assert.True(shortClock.TimerCreated.Wait(Watchdog));
                Assert.Equal(TimeSpan.FromMilliseconds(30), shortClock.Due);
                shortClock.Advance(TimeSpan.FromMilliseconds(30));
                Assert.True(waiting.Join(Watchdog));
            });
        }

        [Fact]
        public void Pause_ReturnsAtOnce_ForALapsedCutOrAWithdrawnCaller_ArmingNothing()
        {
            var clock = new PacedCallerSetup.Clock();
            var pause = new RetryPause(clock);
            var lapsed = new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromSeconds(1));
            clock.Advance(TimeSpan.FromSeconds(1));
            pause.Pause(lapsed, CancellationToken.None);
            using (var withdrawn = new CancellationTokenSource())
            {
                withdrawn.Cancel();
                pause.Pause(new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromSeconds(10)), withdrawn.Token);
            }
            Assert.False(clock.TimerCreated.IsSet);
            clock.TimerCreated.Dispose();
        }
    }
}
