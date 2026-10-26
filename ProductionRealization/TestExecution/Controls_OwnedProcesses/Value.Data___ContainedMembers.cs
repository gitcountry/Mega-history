// ◆ What one observation of a scope's own OwnedJob established: exact members, an honest disposition and coverage.
using System.Collections.Immutable;
using Mega.SharedPrimitives.Derives_ObservationTiming;

namespace Mega.TestExecution.Controls_OwnedProcesses
{
    // [Constraint] Observed: one round over the scope's own Job ran to its end and its closing reading returned
    //   before the cut ended and before the caller withdrew. NoContainment: positively no OwnedJob launch ever
    //   reserved containment in the scope, so it has no Job; never for a pending, failed or unknown contained
    //   acquisition. Failed: a native read of the scope's Job was refused (Win32Error); nothing about membership
    //   follows. Refused: refused before any native work (Refusal Invalid for a malformed request or scope,
    //   RetiredScope once the scope's retirement closed it, AcquisitionBusy while another round holds the scope's Job
    //   or the box's one acquisition acts, AcquisitionClosed once the box's acquisitions are closed). Expired /
    //   Cancelled: the cut lapsed or the caller withdrew before the answer, elapsed first. Unknown: an OwnedJob launch
    //   reserved containment in the scope but no Job is established for it now (pending, failed, refused after its
    //   reservation, or of unknown outcome); never an empty observation.
    public enum ContainedMembersStatus { Observed, NoContainment, Failed, Refused, Expired, Cancelled, Unknown }

    // [Constraint] Partial: the round finished in time and every member it listed was established, already held, or
    //   found gone or outside the Job; members that joined after the listing, or ended before it, are still not
    //   covered. Unknown: anything less. There is no Complete.
    public enum ContainedMembersCoverage { Partial, Unknown }

    // [Constraint] Members: the established exact members of the scope's Job that this box holds and admitted in time
    //   (the root and every member pinned so far), each with the scope; also ordinary ReadMembers members. Present with
    //   every status, Empty when none is held; never a claim that no other process is in the Job. A member pinned
    //   after the cut ended or the caller withdrew is never in Members, but stays owned by this box until its exit
    //   is observed and its pin released (by the scope's Retire, or ReleaseExited for its exact identity).
    //   ObservedAt: the round's answer time as a UTC point, Unavailable when no round ran. Win32Error: with Failed,
    //   the refused read's error, else 0. Refusal: with Refused only, else None. No raw count, handle or Job leaves
    //   this box.
    public sealed class ContainedMembersResult
    {
        public ContainedMembersResult(ContainedMembersStatus status, ImmutableArray<ProcessRef> members, ContainedMembersCoverage coverage, int win32Error, OwnedRefusal refusal, ObservationTime observedAt)
        { Status = status; Members = members; Coverage = coverage; Win32Error = win32Error; Refusal = refusal; ObservedAt = observedAt; }
        public ContainedMembersStatus Status { get; }
        public ImmutableArray<ProcessRef> Members { get; }
        public ContainedMembersCoverage Coverage { get; }
        public int Win32Error { get; }
        public OwnedRefusal Refusal { get; }
        public ObservationTime ObservedAt { get; }
    }
}
