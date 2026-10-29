// ◆ Unit cases for PollPause on a stepping clock: what it arms, that it never waits past the cut, and its returns.
using System;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Threading.Tasks;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecutionReview.Serves_ReviewReads.Waits_ForFinalReadiness;
using Xunit;

namespace Mega.Tests.TestExecutionReview.Serves_ReviewReads.Waits_ForFinalReadiness
{
    public sealed class PollPauseUnitTest
    {
        private static readonly TimeSpan Watchdog = TimeSpan.FromSeconds(20);
        private readonly SteppingClock _clock = new SteppingClock();

        [Fact]
        public void Pause_WaitsExactlyTheInterval_WhenTheCutHasMoreLeft()
        {
            var cut = new MonotonicCut(_clock.GetTimestamp(), TimeSpan.FromSeconds(30));

            new PollPause(_clock).Pause(cut, TimeSpan.FromSeconds(2), CancellationToken.None);

            Assert.Equal(new[] { TimeSpan.FromSeconds(2) }, _clock.Armed);
            Assert.Equal(TimeSpan.FromSeconds(2), _clock.Elapsed);
        }

        [Fact]
        public void Pause_WaitsOnlyTheCutsRemainder_WhenThatIsShorterThanTheInterval()
        {
            var cut = new MonotonicCut(_clock.GetTimestamp(), TimeSpan.FromSeconds(5));
            _clock.Advance(TimeSpan.FromMilliseconds(4500));

            new PollPause(_clock).Pause(cut, TimeSpan.FromSeconds(2), CancellationToken.None);

            Assert.Equal(new[] { TimeSpan.FromMilliseconds(500) }, _clock.Armed);
            Assert.Equal(TimeSpan.FromSeconds(5), _clock.Elapsed);
        }

        [Fact]
        public void Pause_ReturnsAtOnceArmingNothing_WhenTheCutLapsedOrTheCallerWithdrew()
        {
            var lapsed = new MonotonicCut(_clock.GetTimestamp(), TimeSpan.FromSeconds(1));
            _clock.Advance(TimeSpan.FromSeconds(1));
            new PollPause(_clock).Pause(lapsed, TimeSpan.FromSeconds(2), CancellationToken.None);

            var open = new MonotonicCut(_clock.GetTimestamp(), TimeSpan.FromSeconds(30));
            using (var withdrawn = new CancellationTokenSource())
            {
                withdrawn.Cancel();
                new PollPause(_clock).Pause(open, TimeSpan.FromSeconds(2), withdrawn.Token);
            }

            Assert.Empty(_clock.Armed);
            Assert.Equal(TimeSpan.FromSeconds(1), _clock.Elapsed);
        }

        // [Constraint] the timer is held, so only the withdrawal can end the wait; the real-time watchdog only bounds
        //   the case.
        [Fact]
        public void Pause_Returns_WhenTheCallerWithdrawsDuringTheWait()
        {
            _clock.HoldTimers = true;
            var cut = new MonotonicCut(_clock.GetTimestamp(), TimeSpan.FromSeconds(30));
            using (var withdraw = new CancellationTokenSource())
            {
                Task running = Task.Run(() => new PollPause(_clock).Pause(cut, TimeSpan.FromSeconds(2), withdraw.Token));
                Exception failure = null;
                try
                {
                    Assert.False(running.Wait(200), "the pause returned although its timer never fired");
                    withdraw.Cancel();
                    Assert.True(running.Wait(Watchdog), "the pause ignored the withdrawal");
                }
                catch (Exception primary) { failure = primary; }
                finally
                {
                    try { withdraw.Cancel(); }
                    catch (Exception cleanup) { failure = failure == null ? cleanup : new AggregateException("pause assertion and cancellation failed", failure, cleanup); }
                    try { Assert.True(running.Wait(Watchdog), "the owned pause did not join during cleanup"); }
                    catch (Exception cleanup) { failure = failure == null ? cleanup : new AggregateException("pause assertion and join failed", failure, cleanup); }
                }
                if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
            }
            Assert.Equal(new[] { TimeSpan.FromSeconds(2) }, _clock.Armed);
        }
    }
}
