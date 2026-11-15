//◆ Scope: Provides native process effects and observations without execution policy.
using System;
using System.Collections.Immutable;
using System.Threading;
using Microsoft.Win32.SafeHandles;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles
{
    internal interface IProcessHost
    {
        //◆ Invariant:    Create uses the parent environment for an empty overlay. Apply explicit entries by ordinal
        //◆               case-insensitive name without deleting inherited entries. A default overlay, null entry, empty
        //◆               or equals-bearing name, NUL in name or value, null value, or duplicate name fails
        //◆               ERROR_INVALID_PARAMETER before submission.
        //◆ Invariant:    Create and CreateContained add DETACHED_PROCESS for a Detached console and no console flag
        //◆               for Ordinary; any other console value fails ERROR_INVALID_PARAMETER before submission.
        //◆ Invariant:    Normal return closes temporary resources. After creation, an unreadable start time still
        //◆               yields Created with its exact retained handle. A fault before issuance is rethrown with the
        //◆               handle kept unclaimed for SettleUnissued. It does not kill or close that process.
        NativeLaunchOutcome Create(NativeLaunchSpec spec, MonotonicCut cut, CancellationToken cancellation);
        //◆ Invariant:    Pin opens one non-inheritable handle with SYNCHRONIZE, PROCESS_QUERY_LIMITED_INFORMATION and
        //◆               PROCESS_TERMINATE. Read the start time through that handle. If opening or identifying fails,
        //◆               leave nothing open and never terminate the target.
        NativePin Pin(int pid, MonotonicCut cut, CancellationToken cancellation);
        //◆ Precondition: Use the capability’s retained handle even when start identity is unavailable. Never reopen by
        //◆               PID.
        NativeExitOutcome Terminate(PinnedProcess process, InterventionKind kind, MonotonicCut cut, CancellationToken cancellation);
        //◆ Invariant:    Check the original cut, elapsed first, and poll the retained handle once without waiting.
        //◆               Report Exited with code, StillRunning for that instant, or Failed with the error, including a
        //◆               released handle. Do not close or replace it.
        NativeExitOutcome ObserveExit(PinnedProcess process, MonotonicCut cut, CancellationToken cancellation);

        //◆ Duty:
        //◆   Actor:      The native process host
        //◆   Do:         Under the original elapsed-first cut, request one TerminateProcess with exit code 137 through
        //◆               the retained handle. Do not wait or close. A submitted request answers StillRunning without
        //◆               proving exit. After a refusal, poll once. Preserve the poll’s exit, stop or error, using the
        //◆               termination error only if the poll observes StillRunning.
        NativeExitOutcome RequestKill(PinnedProcess process, MonotonicCut cut, CancellationToken cancellation);

        //◆ Duty:
        //◆   Actor:      The native process host
        //◆   Do:         Wait no longer than the original remaining cut, with early withdrawal. Exited needs a
        //◆               signalled handle and an admitted exit-code read. Otherwise report the cut stop, StillRunning
        //◆               or Failed with the error. Never kill or close here.
        NativeExitOutcome AwaitExit(PinnedProcess process, MonotonicCut cut, CancellationToken cancellation);

        //◆ Duty:
        //◆   Actor:      The pin’s current owner
        //◆   Do:         Use Release exactly once to close the issued handle, and never use it again. A release does
        //◆               not establish exit and the PID may now be reused.
        void Release(PinnedProcess process);

        //◆ Invariant:    Read this host’s exact PID and start time as Pin does, without issuing a handle. If identity
        //◆               is unreadable, report Unavailable with the error rather than a sentinel PID.
        NativeSelf ObserveSelf();

        //◆ Precondition: Serialize SettleUnissued on the acquisition activity, then its joined root retirement.
        //◆ Invariant:    Release closes only unclaimed independent pins without a kill. Stop claims unclaimed processes
        //◆               for stopping. Continue retries claimed stops and waits under the original elapsed-first cut.
        //◆               Release a stopped root only after observed exit, and its Job only after observed emptiness. A
        //◆               creation still filling its keeper cannot be claimed and counts as owed. With no kept work,
        //◆               Settled performs no native call.
        UnissuedSettlement SettleUnissued(UnissuedCourse course, MonotonicCut cut, CancellationToken cancellation);

        //◆ Duty:
        //◆   Actor:      The native process host
        //◆   Do:         CreateContained submits a fresh unnamed, non-inheritable, kill-on-close Job with no breakaway
        //◆               in the creation request. The root is in it before its first instruction. Use Create’s
        //◆               validation. Created issues the root pin and Job, even without start identity. Failed, Expired
        //◆               and Cancelled issue neither and close the temporary Job. Never fall back to uncontained
        //◆               creation. A fault after creation keeps both resources for SettleUnissued.
        NativeContainedLaunch CreateContained(NativeLaunchSpec spec, MonotonicCut cut, CancellationToken cancellation);

        //◆ Invariant:    Read accounting, one listing, each listed member and then accounting again under the original
        //◆               cut. An already-held PID is not reopened. Any other pin needs control rights, confirmed
        //◆               membership and start time through one handle. Gone means PID absent, Outside means not a
        //◆               member, and Unestablished means refused, unreadable or unreached. A nonissued handle closes
        //◆               here. Every issued pin is returned even when the round stops. Invalid handles or failed first
        //◆               accounting or listing produce no pins.
        NativeMembership ObserveMembers(ContainmentJob containment, ImmutableArray<PinnedProcess> held, MonotonicCut cut, CancellationToken cancellation);

        //◆ Duty:
        //◆   Actor:      The native process host
        //◆   Do:         Terminate the Job with exit code 137 and await post-termination accounting under the caller’s
        //◆               cut, waking on withdrawal. A timely zero-active reading establishes Empty. Keep a late reading
        //◆               as Last. No Job or pin is released here.
        NativeContainmentEnd TerminateContainment(ContainmentJob containment, MonotonicCut cut, CancellationToken cancellation);

        //◆ Invariant:    Request one TerminateJobObject with exit code 137 under the original cut, with no accounting
        //◆               or wait. True means submission accepted. False covers a cut stop, closed Job or refused
        //◆               submission. No answer establishes an empty Job.
        bool RequestContainmentStop(ContainmentJob containment, MonotonicCut cut, CancellationToken cancellation);

        //◆ Duty:
        //◆   Actor:      The Job’s current owner
        //◆   Do:         Use ReleaseContainment exactly once. Establish Empty first whenever clean exit matters,
        //◆               because kill-on-close can end remaining members without a wait. Later pin observations cannot
        //◆               establish that the Job ended cleanly.
        //◇ CiteReliedOnFact:
        //◇   Source:     The tested Windows host
        //◇   Fact:       A Job close that ended a member gave it exit code 0, which can look like a clean exit.
        void ReleaseContainment(ContainmentJob containment);
    }

    internal enum NativeSelfStatus { Observed, Unavailable }

    internal sealed class NativeSelf
    {
        internal NativeSelf(NativeSelfStatus status, int pid, DateTimeOffset startTime, int win32Error) { Status = status; Pid = pid; StartTime = startTime; Win32Error = win32Error; }
        internal NativeSelfStatus Status { get; }
        internal int Pid { get; }
        internal DateTimeOffset StartTime { get; }
        internal int Win32Error { get; }
    }

    //◆ Invariant:    A pin is an exact PID and open handle, with a start time when established. Only Create and
    //◆               CreateContained can issue an unidentified pin. Only the port uses the handle. Reserve custody
    //◆               before submission. The recipient holds the pin until admission or retention. An exclusive native
    //◆               claim stays owed until Release returns. Release an owned pin after observed exit and a
    //◆               never-adopted pin without terminating it.
    internal sealed class PinnedProcess
    {
        internal PinnedProcess(int pid, DateTimeOffset? startTime, SafeWaitHandle handle) { Pid = pid; StartTime = startTime; Handle = handle; }
        internal int Pid { get; }
        internal DateTimeOffset? StartTime { get; }
        internal SafeWaitHandle Handle { get; }
    }

    //◆ BoundInference:
    //◆   From:       Created
    //◆   Warrants:   Creation happened and carries its pin, even without a start time or after lapse or withdrawal.
    //◆ BoundInference:
    //◆   From:       Failed, Expired or Cancelled
    //◆   Warrants:   No creation. Failed carries Win32Error or zero for an unestablished cause. A cut stop is decided
    //◆               before submission, elapsed first.
    internal enum NativeLaunchStatus { Created, Failed, Expired, Cancelled }

    //◆ BoundInference:
    //◆   From:       Pinned
    //◆   Warrants:   The exact identity and retained handle were established.
    //◆ BoundInference:
    //◆   From:       Absent
    //◆   Warrants:   The open answered ERROR_INVALID_PARAMETER: no process currently has that PID.
    //◆   LeavesOpen: Any earlier process’s exit time or cause.
    //◆ BoundInference:
    //◆   From:       Unavailable
    //◆   Warrants:   Open failed otherwise, including denied access, or start time could not be read. Win32Error is
    //◆               zero if no error was read.
    //◆   LeavesOpen: Any fact about that PID.
    //◆ Invariant:    Only Pinned carries a handle. A stop before open or identity read returns Expired or Cancelled,
    //◆               elapsed first.
    internal enum NativePinStatus { Pinned, Absent, Unavailable, Expired, Cancelled }

    internal sealed class NativePin
    {
        internal NativePin(NativePinStatus status, PinnedProcess process, int win32Error) { Status = status; Process = process; Win32Error = win32Error; }
        internal NativePinStatus Status { get; }
        internal PinnedProcess Process { get; }
        internal int Win32Error { get; }
    }

    internal sealed class NativeLaunchOutcome
    {
        internal NativeLaunchOutcome(NativeLaunchStatus status, PinnedProcess process, int win32Error) { Status = status; Process = process; Win32Error = win32Error; }
        internal NativeLaunchStatus Status { get; }
        internal PinnedProcess Process { get; }
        internal int Win32Error { get; }
    }

    //◆ Invariant:    One owner holds the exact Job handle. ReleaseContainment is its only exit and can kill members.
    internal sealed class ContainmentJob
    {
        internal ContainmentJob(SafeWaitHandle handle) { Handle = handle; }
        internal SafeWaitHandle Handle { get; }
    }

    internal sealed class NativeContainedLaunch
    {
        internal NativeContainedLaunch(NativeLaunchStatus status, ContainmentJob containment, PinnedProcess process, int win32Error)
        { Status = status; Containment = containment; Process = process; Win32Error = win32Error; }
        internal NativeLaunchStatus Status { get; }
        internal ContainmentJob Containment { get; }
        internal PinnedProcess Process { get; }
        internal int Win32Error { get; }
    }

    //◆ Invariant:    Classify the round after its last native return, elapsed first. Observed may carry a failed
    //◆               closing reading and Win32Error. Expired and Cancelled still carry real readings and issued pins.
    //◆               Failed issues none.
    internal enum NativeMembershipStatus { Observed, Failed, Expired, Cancelled }

    //◆ Invariant:    Listed equals Held plus Pinned.Length, Gone, Outside and Unestablished. No completed listing means
    //◆               zero counts and Unknown coverage. Null Before or After means no corresponding reading. A changed
    //◆               TotalProcesses establishes only an association during the round, never a count of unpinned
    //◆               members.
    internal sealed class NativeMembership
    {
        internal NativeMembership(NativeMembershipStatus status, ImmutableArray<PinnedProcess> pinned, int listed, int held, int gone, int outside, int unestablished, JobAccounting before, JobAccounting after, MembershipCoverage coverage, int win32Error, DateTimeOffset observedUtc)
        {
            Status = status; Pinned = pinned; Listed = listed; Held = held; Gone = gone; Outside = outside; Unestablished = unestablished;
            Before = before; After = after; Coverage = coverage; Win32Error = win32Error; ObservedUtc = observedUtc;
        }
        internal NativeMembershipStatus Status { get; }
        internal ImmutableArray<PinnedProcess> Pinned { get; }
        internal int Listed { get; }
        internal int Held { get; }
        internal int Gone { get; }
        internal int Outside { get; }
        internal int Unestablished { get; }
        internal JobAccounting Before { get; }
        internal JobAccounting After { get; }
        internal MembershipCoverage Coverage { get; }
        internal int Win32Error { get; }
        internal DateTimeOffset ObservedUtc { get; }
    }

    //◆ Invariant:    An Empty answer needs timely zero-active accounting after termination. Failed carries the
    //◆               termination or accounting error. A cut stop wins over late emptiness, elapsed first. Last keeps
    //◆               the last reading, or null if none.
    internal enum ContainmentEndStatus { Empty, Failed, Expired, Cancelled }

    internal sealed class NativeContainmentEnd
    {
        internal NativeContainmentEnd(ContainmentEndStatus status, JobAccounting last, int win32Error, DateTimeOffset observedUtc) { Status = status; Last = last; Win32Error = win32Error; ObservedUtc = observedUtc; }
        internal ContainmentEndStatus Status { get; }
        internal JobAccounting Last { get; }
        internal int Win32Error { get; }
        internal DateTimeOffset ObservedUtc { get; }
    }
}
