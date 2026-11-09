//◆ Scope:        Retires native acquisition and cleanup activities for the composing process root.
//◆ Best-known arts: interface segregation; cooperative shutdown.
//◇ Minimal sufficiency: root-only retirement capability; ordinary callers cannot stop the owner.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecution.Controls_OwnedProcesses
{
    public interface IOwnedProcessesRetirement
    {
        //◆ RetireAcquisitions [REQ-034]
        //◆ Duty:
        //◆   Actor:      The owned-process box
        //◆   Do:         At the first call close acquisition admission, including contained creation and membership
        //◆               rounds that reach the slot. Refuse new slot work with AcquisitionClosed. Do not submit a prior
        //◆               course whose last pre-submission check sees closure. Give a waiting caller a bounded snapshot,
        //◆               Unknown or Unavailable for registration unless lapse or withdrawal already decided. Settle
        //◆               each late result without admitting it. Join every requested scope cleanup. Stop, observe exit
        //◆               and release an unissued owned creation, including its Job where present. Never kill an
        //◆               independent launch or retire an admitted member in place of Retire(scope).
        //◆ Meaning:
        //◆   From:       Retired
        //◆   Warrants:   Acquisition did not start or actually ended and joined, no acquisition or late settlement
        //◆               acts, no unissued owned creation or failed temporary release stays owed, and all requested
        //◆               scope cleanups actually joined. Owed can become Retired on a later call only after these facts
        //◆               are established. A result delivered before closure remains its caller’s responsibility.
        //◆   Excludes:   Caller cut lapse, withdrawal or an earlier stop request does not prove the work ended. A
        //◆               temporary independent pin whose Release threw remains owed even after the join.
        AcquisitionRetirementStatus Retire(MonotonicCut cut, CancellationToken cancellation);
    }
}
