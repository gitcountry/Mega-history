//◆ Waits one bounded clock interval before a permitted re-ask.
//◆ Best-known arts: cooperative waiting; bounded backoff.
//◇ Minimal sufficiency: owns only the pause; no retry policy or scheduler.
using System;
using System.Threading;
using System.Threading.Tasks;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Serves_FitSharpFixture
{
    //◆ the interval is the smaller of PauseInterval and the cut's remainder, made a valid timer interval
    //◆  by MonotonicCut.ArmInterval; elapsed time is read first, so a lapsed cut or a withdrawn caller returns at once.
    //◆  The wait is the clock's own Delay, cancelled with the caller's token; it holds no timer after it returns.
    internal sealed class RetryPause : IRetryPause
    {
        //◇ long enough that a runtime answering Busy or Owed at once costs one exchange per interval
        //◇ instead of a spinning pipe, short enough that a release or startup that completes is seen promptly.
        private static readonly TimeSpan PauseInterval = TimeSpan.FromMilliseconds(100);
        private readonly TimeProvider _time;

        internal RetryPause(TimeProvider time) { _time = time; }

        public void Pause(MonotonicCut cut, CancellationToken cancellation)
        {
            TimeSpan elapsed = _time.GetElapsedTime(cut.EntryTimestamp);
            if (cut.End(elapsed, cancellation.IsCancellationRequested) != CutEnd.None) return;
            TimeSpan remaining = cut.Remaining(elapsed);
            TimeSpan interval = MonotonicCut.ArmInterval(remaining < PauseInterval ? remaining : PauseInterval);
            Task delay = _time.Delay(interval, cancellation);
            try { delay.Wait(); }
            catch (AggregateException) { }
        }
    }
}
