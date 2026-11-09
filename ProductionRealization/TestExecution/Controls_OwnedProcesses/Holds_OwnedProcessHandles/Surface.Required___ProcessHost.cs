//◆ Scope:        Provides native process effects and observations without execution policy.
//◆ Best-known arts: ports and adapters; exact handle ownership.
//◇ Minimal sufficiency: one Windows boundary; no process-selection policy.
using System;
using System.Collections.Immutable;
using System.Threading;
using Microsoft.Win32.SafeHandles;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles
{
    internal interface IProcessHost
    {
        //◆ Duty:
        //◆   Actor:      The native process host
        //◆   Do:         once this call created a process the answer is Created with its capability (pid and retained
        //◆               handle), even when the ordinary start-identity read fails: then StartTime is null and no
        //◆               identity is invented. Its other temporary native resources close on its normal exit course; an
        //◆               identity-read failure never becomes a post-creation throw or a Failed. Environment: an empty
        //◆               array means the parent's environment unchanged; explicit entries are applied over the
        //◆               inherited entries, adding or replacing by case-insensitive name, and nothing is ever deleted.
        //◆               A default (missing) array, a missing or malformed entry (an empty or '='-bearing name, a null
        //◆               value) or two entries whose names differ only by case are Failed with ERROR_INVALID_PARAMETER
        //◆               before any submission. A fault after creation and before the answer exists (an allocation
        //◆               failure) is thrown unchanged with no capability issued. Create then neither kills nor closes
        //◆               the created process: this host keeps its exact handle, unclaimed, and SettleUnissued, under
        //◆               the caller's course, is its only exit.
        NativeLaunchOutcome Create(NativeLaunchSpec spec, MonotonicCut cut, CancellationToken cancellation);
        //◆ Duty:
        //◆   Actor:      The native process host
        //◆   Do:         A capability for control: one handle with SYNCHRONIZE, PROCESS_QUERY_LIMITED_INFORMATION and
        //◆               PROCESS_TERMINATE on the exact process, bound to the start time read through that same handle;
        //◆               never ALL_ACCESS and never a later reopen by pid. Without a capability (NativePin), with
        //◆               nothing left open, when those rights cannot be acquired or the start time cannot be
        //◆               established, so a process that cannot be controlled is never adopted and its target is never
        //◆               terminated; Absent only when the system answered that no process has that pid.
        NativePin Pin(int pid, MonotonicCut cut, CancellationToken cancellation);
        //◆ Duty:
        //◆   Actor:      The native process host
        //◆   Do:         acts through the capability's retained handle only, with or without an established start
        //◆               identity; never by pid.
        NativeExitOutcome Terminate(PinnedProcess process, InterventionKind kind, MonotonicCut cut, CancellationToken cancellation);
        //◆ Duty:
        //◆   Actor:      The native process host
        //◆   Do:         one nonblocking observation of whether the pinned process has exited, under the caller's own
        //◆               original cut and token (never a fresh or recomputed cut). Expired when that cut has already
        //◆               lapsed, else Cancelled when the caller has withdrawn, both decided before any native
        //◆               observation (elapsed first). Otherwise Exited with the process's exit code, or StillRunning,
        //◆               as observed at that one instant, or Failed with the Win32 error when the handle cannot be
        //◆               observed (a released handle included). It never waits for the process to exit: the native poll
        //◆               has no timeout of its own and is not an operation bound. StillRunning says nothing about the
        //◆               next instant. It never closes, replaces or reopens the handle.
        NativeExitOutcome ObserveExit(PinnedProcess process, MonotonicCut cut, CancellationToken cancellation);

        //◆ Duty:
        //◆   Actor:      The native process host
        //◆   Do:         Check the cut before submission, elapsed before cancellation. Submit one TerminateProcess with
        //◆               exit code 137 through the retained handle. Do not wait or close the handle. If submission is
        //◆               refused, poll once under the same cut.
        //◆ Meaning:
        //◆   From:       StillRunning after submission
        //◆   Warrants:   The stop request returned, without establishing exit.
        //◆ Meaning:
        //◆   From:       The fallback poll after a refused stop
        //◆   Warrants:   Carry observed Exited and its code, elapsed or withdrawal, or the poll’s own failure. Use the
        //◆               original stop refusal error only if the poll observes StillRunning.
        NativeExitOutcome RequestKill(PinnedProcess process, MonotonicCut cut, CancellationToken cancellation);

        //◆ Duty:
        //◆   Actor:      The native process host
        //◆   Do:         Awaits the pinned process's exit for at most the cut's remaining time, waking early on the
        //◆               caller's withdrawal, and kills nothing. Exited (with the exit code read under a passing check)
        //◆               only after the handle was observed signalled; otherwise the stop (Expired, Cancelled, elapsed
        //◆               first), StillRunning, or Failed with the Win32 error when the handle cannot be waited on.
        //◆               Never closes the handle.
        NativeExitOutcome AwaitExit(PinnedProcess process, MonotonicCut cut, CancellationToken cancellation);

        //◆ Duty:
        //◆   Actor:      The native process host
        //◆   Do:         the exit of the capability this port issued. Closes the pinned handle only, at once and
        //◆               without waiting; it is never evidence that the process exited, and once released the pid may
        //◆               be reused, so that PinnedProcess is never used again. Called exactly once per PinnedProcess,
        //◆               by its current owner (see PinnedProcess).
        void Release(PinnedProcess process);

        //◆ Duty:
        //◆   Actor:      The native process host
        //◆   Do:         this host process's own pid and start time, read from the same start-time source and rounding
        //◆               Pin uses, so a pin of this process compares equal. Non-blocking; issues no handle (a process
        //◆               reading itself needs no pin), so nothing is owed to Release. Unavailable, with the error, when
        //◆               the start time cannot be read; never a sentinel pid.
        NativeSelf ObserveSelf();

        //◆ Duty:
        //◆   Actor:      The native process host
        //◆   Do:         the exit of every created process this host kept from Create's or CreateContained's fault
        //◆               course, by UnissuedCourse: Release closes each unclaimed uncontained one's handle without any
        //◆               kill (a contained root is never released, its Job close being a kill); Stop claims each
        //◆               unclaimed one for stopping and continues; Continue kills each claimed one again through its
        //◆               kept handle and awaits its exit within the caller's original cut (elapsed first; nothing
        //◆               submitted once the cut or the token ended), closing a kept handle only after its process was
        //◆               observed exited; a contained root's Job is first terminated and read empty
        //◆               (TerminateContainment), and the Job is closed with the root's handle. Never by pid; never a
        //◆               close of a stopping process not observed exited. Settled when nothing stays kept (with nothing
        //◆               kept, Settled and no native call); otherwise Owed with the count still kept. A creation in
        //◆               flight (its keeper registered, not yet filled or vacated) is never claimed and counts kept.
        //◆               Callers are serialized (the acquisition slot's activity, then its root retirement after the
        //◆               join); concurrent calls are not supported.
        UnissuedSettlement SettleUnissued(UnissuedCourse course, MonotonicCut cut, CancellationToken cancellation);

        //◆ Duty:
        //◆   Actor:      The native process host
        //◆   Do:         Opt-in containment; Create stays uncontained, and nothing contained ever stands in for it. The
        //◆               root is created inside a fresh unnamed, non-inheritable Job that this call creates, with
        //◆               kill-on-close and no breakaway, given to the creation itself, so the root is a member before
        //◆               its first instruction runs. Spec, environment and validation answers are Create's. Created
        //◆               carries two capabilities, the Containment and the root's Process, each owed to its own exit on
        //◆               this port (ReleaseContainment, Release), also when the start-identity read is refused (Created
        //◆               with a null StartTime, as for Create). Failed (the Win32 error of the refused Job setup, Job
        //◆               assignment or creation, including an unsupported host below the Job-list floor), Expired and
        //◆               Cancelled carry neither: no process was created, the Job this call made is already closed, and
        //◆               no uncontained creation is ever attempted instead. A fault thrown after the root was created
        //◆               keeps the root and its Job in this host (SettleUnissued), never closing the Job unobserved.
        NativeContainedLaunch CreateContained(NativeLaunchSpec spec, MonotonicCut cut, CancellationToken cancellation);

        //◆ Duty:
        //◆   Actor:      The native process host
        //◆   Do:         One round over the containment's own members under the caller's cut: an accounting reading,
        //◆               one listing, each listed member examined in turn, then a second accounting reading. A listed
        //◆               pid of a held pin counts as Held and is not opened again (the held handle keeps that pid from
        //◆               reuse). Any other listed member is pinned only through one handle that is opened with Pin's
        //◆               control rights, confirmed a member of this Job through that handle, and then gives its start
        //◆               time through that same handle; otherwise it counts as Gone (no process has that pid any more),
        //◆               Outside (the pid now names a process outside this Job) or Unestablished (refused, unreadable,
        //◆               or not reached because the cut ended), and nothing stays open for it. Each new pin is a
        //◆               capability owed to Release, returned with every status, also when the round stopped early.
        //◆               Failed (default or closed held pins, a closed containment, or a refused first reading or
        //◆               listing) carries no pin. See MembershipCoverage for what the round establishes.
        NativeMembership ObserveMembers(ContainmentJob containment, ImmutableArray<PinnedProcess> held, MonotonicCut cut, CancellationToken cancellation);

        //◆ Duty:
        //◆   Actor:      The native process host
        //◆   Do:         Terminates every member of the containment (exit code 137) and then waits, bounded by the
        //◆               caller's cut and waking early on its withdrawal, until an accounting reading taken after the
        //◆               termination shows no active process. Empty only from such a reading that returned before the
        //◆               cut ended or the caller withdrew (a later one answers the stop and is kept as Last); otherwise
        //◆               the stop (Expired, Cancelled) or Failed with the Win32 error, with the last reading taken, if
        //◆               any. It never closes or releases the Job and never releases a pin: a pinned member still needs
        //◆               its own observed exit and Release.
        NativeContainmentEnd TerminateContainment(ContainmentJob containment, MonotonicCut cut, CancellationToken cancellation);

        //◆ Duty:
        //◆   Actor:      The native process host
        //◆   Do:         A stop request only: one TerminateJobObject (exit code 137) for every member of the
        //◆               containment, never a reading or a wait, so a caller can request every stop before any wait.
        //◆               True only when submitted and accepted; false when the cut lapsed or the caller withdrew first
        //◆               (elapsed first), when the containment is closed, or when refused. A returned request is never
        //◆               an observed empty Job.
        bool RequestContainmentStop(ContainmentJob containment, MonotonicCut cut, CancellationToken cancellation);

        //◆ Duty:
        //◆   Actor:      The native process host
        //◆   Do:         the exit of the containment capability this port issued: closes the Job handle at once and
        //◆               without waiting. Kill-on-close makes the close itself end every remaining member, so it is a
        //◆               kill, never evidence that the Job was empty; the owner observes Empty first when it must
        //◆               establish that. An exit a pin observes after ReleaseContainment is never evidence of a clean
        //◆               end. Called exactly once per ContainmentJob, by its current owner; never used again
        //◆               afterwards.
        //◇ Assumption:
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

    //◆ Invariant:    the live capability this Port issues for one exact process: its pid and open wait handle, and its
    //◆               start time when established. StartTime is null only for a process Create made whose start identity
    //◆               could not be read: the handle is still that exact resource and owed like any other, but no
    //◆               ProcessRef is formed from it. Pin never issues an unidentified capability. Not a Value, and only
    //◆               this port touches the handle. Exactly one owner at a time, and every exit goes through Release:
    //◆               operation reserves its acquisition before Create or Pin and owns the returned pin until TryAdmit
    //◆               or Retain. Retirement grants one exclusive native-use claim per entry and keeps it owed until
    //◆               Release has returned. A pending acquisition remains owed even before its ProcessRef is known. An
    //◆               owned process is released only after its exit was observed; a pinned process that was never owned
    //◆               (a refused registration) is released at once. Never reopened by pid.
    internal sealed class PinnedProcess
    {
        internal PinnedProcess(int pid, DateTimeOffset? startTime, SafeWaitHandle handle) { Pid = pid; StartTime = startTime; Handle = handle; }
        internal int Pid { get; }
        internal DateTimeOffset? StartTime { get; }
        internal SafeWaitHandle Handle { get; }
    }

    //◆ Invariant:    Created always carries the process capability, identified or not, and once this call created a
    //◆               process the answer is Created (a lapsed cut or a withdrawal after creation does not hide it).
    //◆               Failed, Expired and Cancelled carry none: this call created no process. Expired: the cut had
    //◆               lapsed before submission; Cancelled: the caller had withdrawn before submission (elapsed first).
    //◆               Failed carries the observed Win32 error, or 0 when a native call failed with no established error
    //◆               code (a failure of unknown cause, never a success).
    internal enum NativeLaunchStatus { Created, Failed, Expired, Cancelled }

    //◆ Invariant:    Pin's answer. Pinned alone carries the capability; every other status carries none and leaves
    //◆               nothing open. Absent: the open was refused with ERROR_INVALID_PARAMETER, the system's answer that
    //◆               no process has that pid now; it says nothing about when or how any earlier process with that pid
    //◆               ended. Unavailable: the open was refused for any other reason (access denied included), or the
    //◆               start time could not be read through the opened handle; Win32Error is the refusal's error (0 when
    //◆               none was read), and nothing about the pid is established. Expired / Cancelled: the check before
    //◆               the open or before the start-time read found the cut lapsed or the caller withdrawn (elapsed
    //◆               first).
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

    //◆ Invariant:    the live capability this Port issues for one B1-owned Job: its only handle, which keeps every
    //◆               member killable and whose close kills them. One owner at a time; its only exit is
    //◆               ReleaseContainment.
    internal sealed class ContainmentJob
    {
        internal ContainmentJob(SafeWaitHandle handle) { Handle = handle; }
        internal SafeWaitHandle Handle { get; }
    }

    //◆ Invariant:    Status as for NativeLaunchOutcome; Containment and Process are both present only with Created.
    internal sealed class NativeContainedLaunch
    {
        internal NativeContainedLaunch(NativeLaunchStatus status, ContainmentJob containment, PinnedProcess process, int win32Error)
        { Status = status; Containment = containment; Process = process; Win32Error = win32Error; }
        internal NativeLaunchStatus Status { get; }
        internal ContainmentJob Containment { get; }
        internal PinnedProcess Process { get; }
        internal int Win32Error { get; }
    }

    //◆ Invariant:    Each status is decided after the round's last native call returned, elapsed first. Observed: the
    //◆               round ran to its end and its closing reading returned before the cut ended (that reading may still
    //◆               have failed, then Win32Error says why). Expired or Cancelled: the cut lapsed or the caller
    //◆               withdrew during the round or before its closing reading returned; the pins issued and the real
    //◆               readings taken are still returned. Failed: nothing was pinned, Win32Error says why.
    internal enum NativeMembershipStatus { Observed, Failed, Expired, Cancelled }

    //◆ Invariant:    Counts of the round's one listing: Listed = Held + Pinned.Length + Gone + Outside + Unestablished.
    //◆               Only a completed listing is counted: a stopped or failed listing leaves every count 0 with
    //◆               Coverage Unknown, which is not an empty Job. Before and After are the round's opening and closing
    //◆               readings, null when not taken; a TotalProcesses that differs between them says only that some
    //◆               process was associated during the round. No field is a count of members never pinned.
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

    //◆ Invariant:    Empty: an accounting reading after this call's termination, returned before the cut ended, showed
    //◆               no active process. Failed: the termination or a reading was refused (Win32Error). Expired or
    //◆               Cancelled: emptiness was not observed before the cut lapsed or the caller withdrew, elapsed first,
    //◆               even when a reading that returned later shows none. Last is the last reading taken, null when none
    //◆               was.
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
