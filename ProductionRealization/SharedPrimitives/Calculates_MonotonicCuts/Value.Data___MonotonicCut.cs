// ◆ One operation's absolute elapsed-time cut, as a product-neutral value.
using System;

namespace Mega.SharedPrimitives.Calculates_MonotonicCuts
{
    public enum CutEnd { None, Expired, Withdrawn }

    // [Constraint] One operation's absolute cut: stamped once where the operation truly begins, with the process's one
    //   TimeProvider, from that operation's finite budget: a caller operation's configured budget, or, for a separately
    //   named internal operation its owner starts on its own, that owner's named finite budget, declared beside the
    //   operation. Such an internal cut never extends, restarts or replaces the caller's cut, and grants no native
    //   exception. Every box and seam the operation reaches in that process receives this same value, never a
    //   recomputed remainder, so preemption between boxes cannot move the cut. The entry timestamp is meaningful only
    //   to that TimeProvider (precondition: composition gives one instance to every box; not mechanically enforced). No
    //   cut crosses a process: each side of the channel is its own operation with its own configured budget. A storage
    //   call that cannot be cancelled (A32, owner-accepted for storage only) still overruns it; the bound limits waits,
    //   it does not abort Windows. No other native API is exempt.
    public struct MonotonicCut
    {
        public MonotonicCut(long entryTimestamp, TimeSpan bound) { EntryTimestamp = entryTimestamp; Bound = bound; }
        public long EntryTimestamp { get; }
        public TimeSpan Bound { get; }

        // [Constraint] Precondition: for Lapsed, Remaining and End, elapsed is the time since EntryTimestamp read from
        //   the cut's own TimeProvider; this is not checkable here.
        // [Constraint] a negative reading counts as zero. Lapsed from exactly Bound onward, so a non-positive Bound is
        //   lapsed at once.
        public bool Lapsed(TimeSpan elapsed)
        {
            TimeSpan counted = elapsed < TimeSpan.Zero ? TimeSpan.Zero : elapsed;
            return counted >= Bound;
        }

        // [Constraint] Bound minus elapsed: for a positive Bound from zero up to Bound, zero exactly when Lapsed; zero
        //   for a non-positive Bound.
        public TimeSpan Remaining(TimeSpan elapsed)
        {
            TimeSpan counted = elapsed < TimeSpan.Zero ? TimeSpan.Zero : elapsed;
            if (counted >= Bound) return TimeSpan.Zero;
            return Bound - counted;
        }

        // [Constraint] elapsed time is read first: a lapsed cut is Expired even when the caller also cancelled.
        public CutEnd End(TimeSpan elapsed, bool callerCancelled)
        {
            if (Lapsed(elapsed)) return CutEnd.Expired;
            return callerCancelled ? CutEnd.Withdrawn : CutEnd.None;
        }

        // [Constraint] a finite positive wake interval for a timer that serves this cut: want rounded up to the
        //   platform timer resolution and capped at the platform maximum; it never changes the cut, and every decision
        //   after a wake rechecks elapsed time first and rearms after an early wake. It creates no timer and reads no
        //   clock. Resolution and maximum are those of System.Threading.Timer: whole milliseconds, at most 4294967294.
        //   A zero or negative want arms the smallest interval, one millisecond.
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
