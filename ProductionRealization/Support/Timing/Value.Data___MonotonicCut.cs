// ◆ Technical root Support (grammar: Support/<Area>/<Role>___<Concept>.cs; pure value types and functions; no product
//   vocabulary; any box may reference it). MonotonicCut: one operation's absolute elapsed-time cut.
using System;

namespace Mega.Support.Timing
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

        public bool Lapsed(TimeSpan elapsed) { throw new NotImplementedException(); }
        public TimeSpan Remaining(TimeSpan elapsed) { throw new NotImplementedException(); }

        // [Constraint] elapsed time is read first: a lapsed cut is Expired even when the caller also cancelled.
        public CutEnd End(TimeSpan elapsed, bool callerCancelled) { throw new NotImplementedException(); }
        // [Constraint] a finite positive wake interval for a timer that serves this cut: want rounded up to the
        //   platform timer resolution and capped at the platform maximum; it never changes the cut, and every decision
        //   after a wake rechecks elapsed time first and rearms after an early wake. It creates no timer and reads no
        //   clock. Resolution and maximum are those of System.Threading.Timer: whole milliseconds, at most 4294967294.
        public static TimeSpan ArmInterval(TimeSpan want) { throw new NotImplementedException(); }
    }
}
