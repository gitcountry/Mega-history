//◆ Own timer callbacks and actual retirement for bounded final polling.
//◆ Best-known arts: structured activity lifetime; supplied time.
//◇ Minimal sufficiency: one pause owner closes and joins without a disposal-retry subsystem.
using System;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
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

        //◆ True only once the requested poll duration has actually elapsed by this owner's own supplied clock,
        //◆ never from trusting one delay's own completion alone: an early wake rearms for the remainder, so a
        //◆ delayed or undelivered callback can neither shorten nor silently extend the paced interval. False
        //◆ means the caller's own cut ended first; the caller alone decides what that means for readiness.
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

        //◆ Retirement closes this owner first, so no further pause starts, then reports whether any pause is
        //◆ still in flight. A real supplied-clock delay always reaches a terminal state before Wait returns, so
        //◆ the acting flag alone is the actual custody: no armed timer or callback ever outlives this call.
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
