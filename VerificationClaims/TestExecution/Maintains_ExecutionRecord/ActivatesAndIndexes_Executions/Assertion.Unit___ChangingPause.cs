// ◆ Unit cases for ChangingPause on a controlled clock whose timers fire only when the case advances it.
using System;
using System.Threading;
using System.Threading.Tasks;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Maintains_ExecutionRecord.ActivatesAndIndexes_Executions;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace Mega.Tests.TestExecution.Maintains_ExecutionRecord.ActivatesAndIndexes_Executions
{
    // [Constraint] the pause runs on its own task; the case advances the clock in 1 ms steps until it returns, so the
    //   logical time it took is measured by the clock, and a real-time watchdog only bounds the case.
    public sealed class ChangingPauseUnitTest
    {
        private static readonly TimeSpan Watchdog = TimeSpan.FromSeconds(20);
        private readonly FakeTimeProvider _clock = new FakeTimeProvider();

        private TimeSpan AdvanceUntilReturned(Task pause)
        {
            TimeSpan advanced = TimeSpan.Zero;
            DateTime giveUp = DateTime.UtcNow + Watchdog;
            while (!pause.Wait(5))
            {
                if (DateTime.UtcNow > giveUp) throw new TimeoutException("the pause never returned");
                _clock.Advance(TimeSpan.FromMilliseconds(1));
                advanced += TimeSpan.FromMilliseconds(1);
            }
            return advanced;
        }

        [Fact]
        public void Pause_ReturnsOnlyAfterItsIntervalElapsedOnTheClock()
        {
            var pause = new ChangingPause(_clock);
            var cut = new MonotonicCut(_clock.GetTimestamp(), TimeSpan.FromSeconds(30));
            Task running = Task.Run(() => pause.Pause(cut, CancellationToken.None));
            Assert.False(running.Wait(200), "the pause returned without the clock moving");
            TimeSpan advanced = AdvanceUntilReturned(running);
            Assert.InRange(advanced, TimeSpan.FromMilliseconds(20), TimeSpan.FromSeconds(1));
        }

        [Fact]
        public void Pause_NeverWaitsPastTheCut()
        {
            var pause = new ChangingPause(_clock);
            var cut = new MonotonicCut(_clock.GetTimestamp(), TimeSpan.FromMilliseconds(5));
            Task running = Task.Run(() => pause.Pause(cut, CancellationToken.None));
            Assert.False(running.Wait(200), "the pause returned without the clock moving");
            TimeSpan advanced = AdvanceUntilReturned(running);
            Assert.InRange(advanced, TimeSpan.FromMilliseconds(5), TimeSpan.FromMilliseconds(15));
        }

        [Fact]
        public void Pause_ReturnsAtOnce_WhenCutLapsedOrCallerWithdrew()
        {
            var pause = new ChangingPause(_clock);
            var lapsed = new MonotonicCut(_clock.GetTimestamp(), TimeSpan.FromSeconds(1));
            _clock.Advance(TimeSpan.FromSeconds(2));
            Assert.True(Task.Run(() => pause.Pause(lapsed, CancellationToken.None)).Wait(Watchdog));
            var open = new MonotonicCut(_clock.GetTimestamp(), TimeSpan.FromSeconds(30));
            using (var withdrawn = new CancellationTokenSource())
            {
                withdrawn.Cancel();
                Assert.True(Task.Run(() => pause.Pause(open, withdrawn.Token)).Wait(Watchdog));
            }
        }

        [Fact]
        public void Pause_ReturnsWhenCallerWithdrawsDuringTheWait()
        {
            var pause = new ChangingPause(_clock);
            var cut = new MonotonicCut(_clock.GetTimestamp(), TimeSpan.FromSeconds(30));
            using (var withdraw = new CancellationTokenSource())
            {
                Task running = Task.Run(() => pause.Pause(cut, withdraw.Token));
                Assert.False(running.Wait(200));
                withdraw.Cancel();
                Assert.True(running.Wait(Watchdog), "the pause ignored the withdrawal");
            }
        }
    }
}
