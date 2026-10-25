// ◆ Native process mechanics this unit needs; no decisions.
using System;
using System.Threading;
using Microsoft.Win32.SafeHandles;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles
{
    internal interface IProcessHost
    {
        // [Constraint] once this call created a process the answer is Created with its capability (pid and retained
        //   handle), even when the ordinary start-identity read fails: then StartTime is null and no identity is
        //   invented. Its other temporary native resources close on its normal exit course; an identity-read failure
        //   never becomes a post-creation throw or a Failed.
        // [Constraint] Environment: an empty array means the parent's environment unchanged; explicit entries are
        //   applied over the inherited entries, adding or replacing by case-insensitive name, and nothing is ever
        //   deleted. A default (missing) array, a missing or malformed entry (an empty or '='-bearing name, a null
        //   value) or two entries whose names differ only by case are Failed with ERROR_INVALID_PARAMETER before any
        //   submission.
        NativeLaunchOutcome Create(NativeLaunchSpec spec, MonotonicCut cut, CancellationToken cancellation);
        // [Constraint] A capability for control: one handle with SYNCHRONIZE, PROCESS_QUERY_LIMITED_INFORMATION and
        //   PROCESS_TERMINATE on the exact process, bound to the start time read through that same handle; never
        //   ALL_ACCESS and never a later reopen by pid. Null, with nothing left open, when those rights cannot be
        //   acquired or the start time cannot be established, so a process that cannot be controlled is never adopted
        //   and its target is never terminated.
        PinnedProcess Pin(int pid, MonotonicCut cut, CancellationToken cancellation);
        // [Constraint] acts through the capability's retained handle only, with or without an established start
        //   identity; never by pid.
        NativeExitOutcome Terminate(PinnedProcess process, InterventionKind kind, MonotonicCut cut, CancellationToken cancellation);
        // [Constraint] one nonblocking observation of whether the pinned process has exited, under the caller's own
        //   original cut and token (never a fresh or recomputed cut). Expired when that cut has already lapsed, else
        //   Cancelled when the caller has withdrawn, both decided before any native observation (elapsed first).
        //   Otherwise Exited with the process's exit code, or StillRunning, as observed at that one instant, or Failed
        //   with the Win32 error when the handle cannot be observed (a released handle included). It never waits for
        //   the process to exit: the native poll has no timeout of its own and is not an operation bound. StillRunning
        //   says nothing about the next instant. It never closes, replaces or reopens the handle.
        NativeExitOutcome ObserveExit(PinnedProcess process, MonotonicCut cut, CancellationToken cancellation);

        // [Constraint] the exit of the capability this port issued. Closes the pinned handle only, at once and without
        //   waiting; it is never evidence that the process exited, and once released the pid may be reused, so that
        //   PinnedProcess is never used again. Called exactly once per PinnedProcess, by its current owner (see
        //   PinnedProcess).
        void Release(PinnedProcess process);

        // [Constraint] this host process's own pid and start time, read from the same start-time source and rounding
        //   Pin uses, so a pin of this process compares equal. Non-blocking; issues no handle (a process reading itself
        //   needs no pin), so nothing is owed to Release. Unavailable, with the error, when the start time cannot be
        //   read; never a sentinel pid.
        NativeSelf ObserveSelf();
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

    // [Constraint] the live capability this Port issues for one exact process: its pid and open wait handle, and its
    //   start time when established. StartTime is null only for a process Create made whose start identity could not be
    //   read: the handle is still that exact resource and owed like any other, but no ProcessRef is formed from it. Pin
    //   never issues an unidentified capability. Not a Value, and only this port touches the handle. Exactly one owner
    //   at a time, and every exit goes through Release: operation reserves its acquisition before Create or Pin and
    //   owns the returned pin until TryAdmit or Retain. Retirement grants one exclusive native-use claim per entry and
    //   keeps it owed until Release has returned. A pending acquisition remains owed even before its ProcessRef is
    //   known. An owned process is released only after its exit was observed; a pinned process that was never owned (a
    //   refused registration) is released at once. Never reopened by pid.
    internal sealed class PinnedProcess
    {
        internal PinnedProcess(int pid, DateTimeOffset? startTime, SafeWaitHandle handle) { Pid = pid; StartTime = startTime; Handle = handle; }
        internal int Pid { get; }
        internal DateTimeOffset? StartTime { get; }
        internal SafeWaitHandle Handle { get; }
    }

    // [Constraint] Created always carries the process capability, identified or not, and once this call created a
    //   process the answer is Created (a lapsed cut or a withdrawal after creation does not hide it). Failed, Expired
    //   and Cancelled carry none: this call created no process. Expired: the cut had lapsed before submission;
    //   Cancelled: the caller had withdrawn before submission (elapsed first). Failed carries the observed Win32 error,
    //   or 0 when a native call failed with no established error code (a failure of unknown cause, never a success).
    internal enum NativeLaunchStatus { Created, Failed, Expired, Cancelled }

    internal sealed class NativeLaunchOutcome
    {
        internal NativeLaunchOutcome(NativeLaunchStatus status, PinnedProcess process, int win32Error) { Status = status; Process = process; Win32Error = win32Error; }
        internal NativeLaunchStatus Status { get; }
        internal PinnedProcess Process { get; }
        internal int Win32Error { get; }
    }
}
