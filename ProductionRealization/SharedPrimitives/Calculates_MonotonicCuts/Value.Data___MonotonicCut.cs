//◆ Scope:        One operation's absolute elapsed-time cut, as a product-neutral value.
using System;

namespace Mega.SharedPrimitives.Calculates_MonotonicCuts
{
    public enum CutEnd { None, Expired, Withdrawn }

    //◆ Duty:
    //◆   Actor:      Operation owner.
    //◆   Do:         Stamp the finite cut at entry. Pass the same cut across all in-process seams.
    //◆ Invariant:    An internal cut never extends or replaces its caller’s cut. Each process stamps its own.
    //◇ Assumption:
    //◇   Source:     A32.
    //◇   Fact:       An uninterruptible storage call may return after the cut. No other native API is exempt.
    public struct MonotonicCut
    {
        public MonotonicCut(long entryTimestamp, TimeSpan bound) { EntryTimestamp = entryTimestamp; Bound = bound; }
        public long EntryTimestamp { get; }
        public TimeSpan Bound { get; }

        //◆ Precondition: Elapsed is read since EntryTimestamp on the cut’s own TimeProvider.
        //◆ Invariant:    Negative elapsed is zero. The cut lapses at Bound, including a nonpositive Bound.
        public bool Lapsed(TimeSpan elapsed)
        {
            TimeSpan counted = elapsed < TimeSpan.Zero ? TimeSpan.Zero : elapsed;
            return counted >= Bound;
        }

        public TimeSpan Remaining(TimeSpan elapsed)
        {
            TimeSpan counted = elapsed < TimeSpan.Zero ? TimeSpan.Zero : elapsed;
            if (counted >= Bound) return TimeSpan.Zero;
            return Bound - counted;
        }

        //◆ Invariant:    A lapsed cut is Expired even when the caller has also cancelled.
        public CutEnd End(TimeSpan elapsed, bool callerCancelled)
        {
            if (Lapsed(elapsed)) return CutEnd.Expired;
            return callerCancelled ? CutEnd.Withdrawn : CutEnd.None;
        }

        //◆ Duty:
        //◆   When:       A timer wakes.
        //◆   Actor:      Operation owner.
        //◆   Do:         Recheck elapsed first against the same cut and rearm after an early wake.
        //◇ Assumption:
        //◇   Source:     System.Threading.Timer.
        //◇   Fact:       Whole milliseconds, at least 1 and at most 4294967294.
        public static TimeSpan ArmInterval(TimeSpan want)
        {
            const long MaximumMilliseconds = 4294967294L;
            long ticks = want.Ticks;
            if (ticks <= 0) return new TimeSpan(TimeSpan.TicksPerMillisecond);
            long milliseconds = ticks / TimeSpan.TicksPerMillisecond;
            if (ticks % TimeSpan.TicksPerMillisecond != 0) milliseconds++;
            if (milliseconds > MaximumMilliseconds) milliseconds = MaximumMilliseconds;
            return new TimeSpan(milliseconds * TimeSpan.TicksPerMillisecond);
        }
    }
}
