// ◆ Waits one poll interval on the supplied clock between final-wait rounds; owns only that wait (the ChangingPause
//   pattern of ActivatesAndIndexes_Executions).
using System;
using System.Threading;
using System.Threading.Tasks;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecutionReview.Serves_ReviewReads.Waits_ForFinalReadiness
{
    // [Constraint] the wait is the smaller of the interval and the cut's remainder, made a valid timer interval by
    //   MonotonicCut.ArmInterval; elapsed time is read first, so a lapsed cut or a withdrawn caller returns at once.
    //   The wait is the clock's own Delay, cancelled with the caller's token; it holds no timer after it returns.
    internal sealed class PollPause : IPollPause
    {
        private readonly TimeProvider _time;

        internal PollPause(TimeProvider time) { _time = time; }

        public void Pause(MonotonicCut cut, TimeSpan interval, CancellationToken cancellation)
        {
            TimeSpan elapsed = _time.GetElapsedTime(cut.EntryTimestamp);
            if (cut.End(elapsed, cancellation.IsCancellationRequested) != CutEnd.None) return;
            TimeSpan remaining = cut.Remaining(elapsed);
            Task delay = _time.Delay(MonotonicCut.ArmInterval(remaining < interval ? remaining : interval), cancellation);
            try { delay.Wait(); }
            catch (AggregateException) { }
        }
    }
}
