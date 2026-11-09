//◆ Scope:        Reports what one OwnedJob membership observation established.
using System.Collections.Immutable;
using Mega.SharedPrimitives.Derives_ObservationTiming;

namespace Mega.TestExecution.Controls_OwnedProcesses
{
    //◆ Meaning:
    //◆   From:       Observed
    //◆   Warrants:   The round reached its closing reading in time, before lapse or withdrawal. Coverage can remain
    //◆               Unknown if that final accounting was refused or a listed member was unestablished.
    //◆ Meaning:
    //◆   From:       NoContainment
    //◆   Warrants:   No OwnedJob launch was ever reserved in this scope.
    //◆   Excludes:   A pending, failed, refused-after-reservation or otherwise unestablished contained acquisition.
    //◆ Meaning:
    //◆   From:       Failed
    //◆   Warrants:   The Job read could not begin with usable handles, or its first accounting or listing was refused.
    //◆               The answer carries Win32Error.
    //◆   Excludes:   Membership of the Job.
    //◆ Meaning:
    //◆   From:       Refused
    //◆   Warrants:   No native work began. Invalid names a malformed request or scope, RetiredScope names closed scope
    //◆               admission, AcquisitionBusy names a held Job claim or busy acquisition, and AcquisitionClosed names
    //◆               closed root acquisition.
    //◆ Meaning:
    //◆   From:       Expired or Cancelled
    //◆   Warrants:   The request cut lapsed or the caller withdrew before the answer, elapsed first.
    //◆ Meaning:
    //◆   From:       Unknown
    //◆   Warrants:   A contained launch was reserved, but no Job is established now, including pending, failed, refused
    //◆               after reservation, or an unknown launch result.
    //◆   Excludes:   An empty membership observation.
    public enum ContainedMembersStatus { Observed, NoContainment, Failed, Refused, Expired, Cancelled, Unknown }

    //◆ Meaning:
    //◆   From:       Partial coverage
    //◆   Warrants:   The round completed in time and every listed member was established, already held, gone or outside
    //◆               the Job. Lesser coverage is Unknown. There is no Complete.
    //◆   Excludes:   Members joining after the listing or ending before it.
    public enum ContainedMembersCoverage { Partial, Unknown }

    //◆ Meaning:
    //◆   From:       Members
    //◆   Warrants:   All established and in-time admitted exact members still held in this scope, including the root.
    //◆               Each is also an ordinary ReadMembers member. Every status carries Members, empty when none is
    //◆               held. A late pin stays owned and unpublished until observed exit and release through Retire or
    //◆               ReleaseExited.
    //◆   Excludes:   Any claim that the Job has no other member. No raw count, handle or Job leaves the box.
    //◆ Invariant:    ObservedAt is the round’s UTC answer point or Unavailable when no round ran. Win32Error is the
    //◆               refused read’s error with Failed only, else zero. Refusal is present with Refused only, else None.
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
