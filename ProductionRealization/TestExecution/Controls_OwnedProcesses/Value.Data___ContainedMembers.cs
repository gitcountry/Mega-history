//◆ Scope: Reports what one OwnedJob membership observation established.
using System.Collections.Immutable;
using Mega.SharedPrimitives.Derives_ObservationTiming;

namespace Mega.TestExecution.Controls_OwnedProcesses
{
    //◆ BoundInference:
    //◆   From:       Observed
    //◆   Warrants:   The round reached its closing reading in time, before lapse or withdrawal. Coverage can remain
    //◆               Unknown if that final accounting was refused or a listed member was unestablished.
    //◆ BoundInference:
    //◆   From:       NoContainment
    //◆   Warrants:   No OwnedJob launch was ever reserved in this scope.
    //◆               A reservation with no established Job cannot justify NoContainment.
    //◆ BoundInference:
    //◆   From:       Failed
    //◆   Warrants:   The Job read could not begin with usable handles, or its first accounting or listing was refused.
    //◆               The answer carries Win32Error.
    //◆   LeavesOpen: Membership of the Job.
    //◆ BoundInference:
    //◆   From:       Refused
    //◆   Warrants:   No native work began. Invalid names a malformed request or scope, RetiredScope names closed scope
    //◆               admission, AcquisitionBusy names a held Job claim or busy acquisition, and AcquisitionClosed names
    //◆               closed root acquisition.
    //◆ BoundInference:
    //◆   From:       Expired or Cancelled
    //◆   Warrants:   The request cut lapsed or the caller withdrew before the answer, elapsed first.
    //◆ BoundInference:
    //◆   From:       Unknown
    //◆   Warrants:   No membership round was established. The Job may be unestablished after a reservation, or
    //◆               an admitted observation of an existing Job may have no delivered result.
    //◆               No empty membership was observed.
    public enum ContainedMembersStatus { Observed, NoContainment, Failed, Refused, Expired, Cancelled, Unknown }

    //◆ BoundInference:
    //◆   From:       Partial coverage
    //◆   Warrants:   The round completed in time and every listed member was established, already held, gone or outside
    //◆               the Job. Lesser coverage is Unknown. There is no Complete.
    //◆   LeavesOpen: Members joining after the listing or ending before it.
    public enum ContainedMembersCoverage { Partial, Unknown }

    //◆ BoundInference:
    //◆   From:       Members
    //◆   Warrants:   All established and in-time admitted exact members still held in this scope, including the root.
    //◆               Each is also an ordinary ReadMembers member. Every status carries Members, empty when none is
    //◆               held. A late pin stays owned and unpublished until observed exit and release through Retire or
    //◆               ReleaseExited.
    //◆   LeavesOpen: Whether other Job members exist.
    //◆ Invariant:    No native count, handle or Job leaves the box. ObservedAt is the round’s UTC answer point or
    //◆               Unavailable when no round ran. Win32Error carries the refused read’s error only with Failed.
    //◆               Otherwise Win32Error is zero. Refusal is present only with Refused.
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
