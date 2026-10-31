//◆ Retires native acquisition and cleanup activities for the composing process root.
//◆ Best-known arts: interface segregation; cooperative shutdown.
//◇ Minimal sufficiency: root-only retirement capability; ordinary callers cannot stop the owner.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecution.Controls_OwnedProcesses
{
    public interface IOwnedProcessesRetirement
    {
        //◆ RetireAcquisitions [REQ-034]: from the first call no new acquisition is admitted (Launch,
        //◆  Register and LaunchIndependent answer Refused with AcquisitionClosed, nothing submitted), and a caller
        //◆  still waiting for an earlier acquisition is answered at once with a bounded snapshot (Unknown, or
        //◆  Unavailable for a registration); its late result is settled by this box, never admitted, and an earlier
        //◆  acquisition not yet submitted when the call closes admission is never submitted. Retired only once
        //◆  no acquisition acts and the box's acquisition activity has ended and been joined, or never started: the
        //◆  physical quiescence of this box's Create and Pin calls and of each late result's settlement (an unpublished
        //◆  cleanup, a never-owned release, an independent creation's temporary pin release). Owed while one still
        //◆  acts when the caller's cut lapses or it withdraws. A result already delivered to its caller is that
        //◆  caller's, covered by the caller's own retirement. An independent launch's temporary pin whose Release
        //◆  threw stays owed by this box, so retirement answers Owed while it is held, even after the join. It also
        //◆  joins every scope cleanup a Retire(scope) requested, and ends each created process the box could not issue
        //◆  from a faulted owned launch (killed, observed exited, then released), answering Owed until each has
        //◆  actually ended; it never kills an independently launched process. It never waits for or ends a launched
        //◆  scope member itself: those stay with Retire(scope). Repeated calls are safe; Owed becomes Retired only
        //◆  after the real joins and exits.
        AcquisitionRetirementStatus Retire(MonotonicCut cut, CancellationToken cancellation);
    }
}
