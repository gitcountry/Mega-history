//◆ Scope: Own timer callbacks and actual retirement for bounded final polling.
//◆ Best-known arts: structured activity lifetime; supplied time.
//◇ Minimal sufficiency: one pause owner closes and joins without a disposal-retry subsystem.
using System;
using System.Threading;
using System.Threading.Tasks;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Keeps_ExecutionFacts;
namespace Mega.TestExecutionReview.Serves_ReviewReads.Waits_ForFinalReadiness
{
    internal sealed class PollPause : IPollPause
    {
        private readonly TimeProvider time;
        private readonly object gate = new object();
        private int acting;
        private bool closed;

        public PollPause(TimeProvider time)
        {
            this.time = time;
            if (this.time == null) throw new ArgumentNullException("time");
        }

        //◆ BoundInference:
        //◆   From:       Pause returns true.
        //◆   Warrants:   The supplied clock shows the requested poll interval elapsed.
        //◆ Duty:
        //◆   When:       A delay returns before the requested interval.
        //◆   Actor:      PollPause.
        //◆   Do:         Recheck the original cut and rearm for the remaining interval after an early wake.
        public bool Pause(TimeSpan poll, MonotonicCut cut, CancellationToken cancellation)
        {
            lock (this.gate)
            {
                if (this.closed) return false;
                this.acting = this.acting + 1;
            }
            try
            {
                long started = this.time.GetTimestamp();
                while (true)
                {
                    TimeSpan cutElapsed = this.time.GetElapsedTime(cut.EntryTimestamp);
                    if (cut.End(cutElapsed, cancellation.IsCancellationRequested) != CutEnd.None) return false;
                    TimeSpan pollElapsed = this.time.GetElapsedTime(started);
                    if (pollElapsed >= poll) return true;
                    TimeSpan remainingPoll = poll - pollElapsed;
                    TimeSpan remainingCut = cut.Remaining(cutElapsed);
                    TimeSpan interval = MonotonicCut.ArmInterval(remainingPoll < remainingCut ? remainingPoll : remainingCut);
                    Task delay = this.time.Delay(interval, cancellation);
                    try { delay.Wait(); }
                    catch (AggregateException) { }
                }
            }
            finally
            {
                lock (this.gate) { if (this.acting > 0) this.acting = this.acting - 1; }
            }
        }

        //◆ Duty:
        //◆   Actor:      PollPause.
        //◆   Do:         Close admission before reporting whether an admitted pause remains active.
        //◆ BoundInference:
        //◆   From:       Owed.
        //◆   Warrants:   A pause is still in flight and its custody remains with this owner.
        public ReaderCloseAnswer Retire(MonotonicCut cut, CancellationToken cancellation)
        {
            lock (this.gate)
            {
                this.closed = true;
                if (this.acting == 0) return new ReaderCloseAnswer(ReaderCloseStatus.Retired, RecordFault.None);
            }
            return new ReaderCloseAnswer(ReaderCloseStatus.Owed, RecordFault.Busy);
        }
    }
}
