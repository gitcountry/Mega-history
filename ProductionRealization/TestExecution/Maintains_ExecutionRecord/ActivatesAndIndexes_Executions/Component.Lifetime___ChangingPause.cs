// ◆ Waits one bounded interval on the supplied clock between Changing re-reads; owns only that wait.
using System;
using System.Threading;
using System.Threading.Tasks;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecution.Maintains_ExecutionRecord.ActivatesAndIndexes_Executions
{
    // [Constraint] the interval is the smaller of PauseInterval and the cut's remainder, made a valid timer interval
    //   by MonotonicCut.ArmInterval; elapsed time is read first, so a lapsed cut or a withdrawn caller returns at once.
    //   The wait is the clock's own Delay, cancelled with the caller's token; it holds no timer after it returns.
    internal sealed class ChangingPause : IChangingPause
    {
        // [Constraint] short enough that a reader sees a finished write promptly, long enough that a stalled native
        //   write (A32) costs at most one wake per interval instead of a spinning core.
        private static readonly TimeSpan PauseInterval = TimeSpan.FromMilliseconds(20);
        private readonly TimeProvider _time;

        internal ChangingPause(TimeProvider time) { _time = time; }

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
