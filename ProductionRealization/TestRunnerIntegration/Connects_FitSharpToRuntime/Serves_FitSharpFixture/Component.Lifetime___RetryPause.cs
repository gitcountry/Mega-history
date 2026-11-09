//◆ Scope: Waits one bounded clock interval before a permitted re-ask.
//◆ Best-known arts: cooperative waiting; bounded backoff.
//◇ Minimal sufficiency: owns only the pause; no retry policy or scheduler.
using System;
using System.Threading;
using System.Threading.Tasks;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Serves_FitSharpFixture
{
    //◆ Invariant:    Wait at most the smaller of PauseInterval and remaining cut, using a valid timer interval. Check
    //◆               elapsed before withdrawal. The supplied-clock Delay retains no timer after return.
    internal sealed class RetryPause : IRetryPause
    {
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Pace each permitted re-ask.
        //◇   Because:    An immediate retryable answer costs one exchange per interval and completed release or startup
        //◇               is observed promptly.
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
