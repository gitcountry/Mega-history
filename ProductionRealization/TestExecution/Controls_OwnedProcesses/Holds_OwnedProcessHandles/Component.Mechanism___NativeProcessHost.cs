// ◆ CreateProcess with inheritance disabled and no standard handle given (an explicit list of newly created stdio
//   pipes is owed), on request inside a fresh owned Job; pins handles and closes each only at its port exit; decides
//   nothing. No Process.Start shortcut stands in for Create.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Microsoft.Win32.SafeHandles;

namespace Mega.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles
{
    // [Constraint] Create and Terminate cover a created process whose start identity cannot be read: Create answers
    //   Created with a null StartTime and the retained handle; Terminate uses that handle.
    // [Constraint] One source and one rounding for Pin and ObserveSelf: the process creation FILETIME, exact to its
    //   100 ns ticks, in UTC.
    // [Constraint] Native admission (CONVENTIONS): each native submission starts only after the caller's original cut
    //   and token pass a check, elapsed first; once either has ended nothing further is submitted. Closing a handle
    //   this host acquired is owned cleanup and runs whatever the cut. The checks, in order:
    //   - Create: on entry, before the read of this process's environment block (only with an overlay, after its pure
    //     validation), before CreateProcess, then before the start-time read of the created process (the thread handle
    //     closes regardless);
    //   - Pin: the open, then the start-time read through that handle;
    //   - Terminate: TerminateProcess, then the bounded wait for the exit, then each read of an observation;
    //   - RequestKill: TerminateProcess, then (only when refused) the poll's reads;
    //   - AwaitExit: the bounded wait, then the exit-code read;
    //   - ObserveExit: the zero-timeout poll, then the exit-code read;
    //   - CreateContained: on entry, before the environment read (only with an overlay), before the Job is created,
    //     before its limits are set, then after the Job-list setup and immediately before CreateProcess, then before
    //     the start-time read of the created root;
    //   - ObserveMembers: on entry (admitting the opening reading), after it (admitting the listing's first query),
    //     before each later listing query, each member's open, its membership read and its start-time read, then the
    //     closing reading;
    //   - TerminateContainment: TerminateJobObject, then each accounting reading and each pause between readings.
    //   - RequestContainmentStop: TerminateJobObject.
    // [Constraint] A query's answer is classified after that query returned, elapsed first: ObserveMembers is
    //   Observed (and may be Partial) only when its closing reading returned before the cut ended, and
    //   TerminateContainment is Empty only from a reading that returned before it ended. A later return answers the
    //   stop but keeps its real readings and every pin it acquired.
    // [Constraint] When the check before Create's start-time read fails, the process is Created with a null StartTime
    //   and its handle stays retained, so it remains owned, governed and killable (no identity-read exception).
    // [Constraint] Stop and OwnedPipes stay owed. OwnedProcesses.Launch and Intervene refuse them Unsupported before
    //   any native call; should one reach this host, Terminate(Stop) and Create(OwnedPipes) answer Failed with
    //   ERROR_NOT_SUPPORTED and submit nothing.
    // [Constraint] Bounded return is owed: CreateProcess, OpenProcess, GetProcessTimes, TerminateProcess and the Job
    //   calls are synchronous and cannot be cancelled, so a stalled one delays its caller past the cut; only the waits
    //   here are bounded by it.
    // [Constraint] A contained course never throws past a resource it acquired: each raw handle and each new member
    //   pin has one temporary owner in this call until its transfer (its wrapper, the round's pin list, the answer)
    //   succeeded, so a fault in between (an allocation failure) closes exactly what was acquired before it is
    //   thrown; the one exception is a contained root already created: then the root's exact handle and its Job
    //   are kept together, neither killed nor closed there (SettleUnissued is their only exit). No finalizer is
    //   relied on. Pin keeps the same single temporary owner until it answers and only closes its unissued handle,
    //   owning no process.
    // [Constraint] Create and CreateContained register their keeper before the creation effect: one KeptProcess
    //   record is allocated and added to the kept list (Reserve) before CreateProcess or CreateProcessInJob, so a
    //   fault after the effect only fills that record (field stores and one Volatile.Write, no allocation, no list
    //   growth, no lock), keeping the exact handle (and the Job), neither killed nor closed. A record is vacated
    //   (one Volatile.Write) when nothing was created or the answer was issued, and purged later under the list's
    //   lock. A reserved record not yet filled or vacated is in flight: it is never claimed and SettleUnissued
    //   counts it kept (Owed), so no settlement reads an in-flight creation as settled.
    // [Constraint] Kill submits TerminateProcess through the retained handle (exit code 137), whose success alone does
    //   not establish exit: the exit is then awaited on that handle for at most the cut's remaining time, waking early
    //   on the caller's withdrawal, and Exited is answered only after the handle is observed signalled and its exit
    //   code read under a passing check. Otherwise the stop is answered (or StillRunning) and the handle stays owned,
    //   so a later observation under a fresh cut establishes the exit.
    internal sealed class NativeProcessHost : IProcessHost
    {
        private const uint KillExitCode = 137;
        private const uint Synchronize = 0x00100000;
        private const uint ProcessQueryLimitedInformation = 0x1000;
        private const uint ProcessTerminate = 0x0001;
        private const uint CreateUnicodeEnvironment = 0x00000400;
        private const uint WaitObject0 = 0;
        private const uint WaitTimeout = 0x102;
        private const uint WaitFailed = 0xFFFFFFFF;
        private const uint LongestWait = 0xFFFFFFFE;
        private const int ErrorInvalidHandle = 6;
        private const int ErrorNotSupported = 50;
        // [Constraint] Failed with this Win32Error is this host's own failure: a native call failed and no error code
        //   is established for it, so no OS cause is claimed. Zero is never an observed Win32 failure code.
        private const int NoEstablishedCode = 0;
        private const int ErrorInvalidParameter = 87;
        private const int ErrorMoreData = 234;
        // [Constraint] StdioInheritance.Disabled, for Create and CreateContained alike: bInheritHandles is false and
        //   STARTF_USESTDHANDLES is set with all three standard handles null, so the created process receives no
        //   standard handle of this process. Without the flag Windows hands a console child this process's standard
        //   handles whatever bInheritHandles says. The creation flags, and so the child's console attachment and its
        //   containment, are unchanged by it.
        private const int UseStdHandles = 0x00000100;
        private const uint ExtendedStartupInfoPresent = 0x00080000;
        private const uint KillOnJobClose = 0x00002000;
        private const int JobBasicAccounting = 1;
        private const int JobBasicProcessIdList = 3;
        private const int JobExtendedLimits = 9;
        private const int ProcThreadAttributeJobList = 0x0002000D;
        // [Constraint] The pause between two accounting readings while TerminateContainment awaits emptiness.
        private static readonly TimeSpan EmptinessPoll = TimeSpan.FromMilliseconds(10);
        private const int KeptReserved = 0;
        private const int KeptFilled = 1;
        private const int KeptVacant = 2;
        private readonly object _keptGate = new object();
        private readonly List<KeptProcess> _kept = new List<KeptProcess>(8);

        private readonly TimeProvider _time;

        internal NativeProcessHost(TimeProvider time)
        {
            _time = time;
        }

        public NativeLaunchOutcome Create(NativeLaunchSpec spec, MonotonicCut cut, CancellationToken cancellation)
        {
            NativeLaunchOutcome stopped = NotSubmitted(Ended(cut, cancellation));
            if (stopped != null) return stopped;
            if (spec.Stdio != StdioInheritance.Disabled) return new NativeLaunchOutcome(NativeLaunchStatus.Failed, null, ErrorNotSupported);
            if (string.IsNullOrEmpty(spec.Image) || spec.Arguments.IsDefault || !ValidEnvironment(spec.Environment)) return new NativeLaunchOutcome(NativeLaunchStatus.Failed, null, ErrorInvalidParameter);
            string environment = null;
            if (!spec.Environment.IsEmpty)
            {
                stopped = NotSubmitted(Ended(cut, cancellation));
                if (stopped != null) return stopped;
                List<KeyValuePair<string, string>> inherited = ReadEnvironment();
                if (inherited == null) return new NativeLaunchOutcome(NativeLaunchStatus.Failed, null, NoEstablishedCode);
                environment = Overlaid(inherited, spec.Environment);
            }
            StringBuilder commandLine = CommandLine(spec.Image, spec.Arguments);
            if (commandLine == null) return new NativeLaunchOutcome(NativeLaunchStatus.Failed, null, ErrorInvalidParameter);
            var startup = new StartupInfo { cb = Marshal.SizeOf(typeof(StartupInfo)), dwFlags = UseStdHandles };
            ProcessInformation created = default(ProcessInformation);
            SafeWaitHandle handle = null;
            NativeLaunchOutcome issued = null;
            KeptProcess keeper = Reserve();
            try
            {
                bool started;
                int error;
                IntPtr block = environment == null ? IntPtr.Zero : Marshal.StringToHGlobalUni(environment);
                try
                {
                    stopped = NotSubmitted(Ended(cut, cancellation));
                    if (stopped != null) return stopped;
                    started = CreateProcess(spec.Image, commandLine, IntPtr.Zero, IntPtr.Zero, false, environment == null ? 0 : CreateUnicodeEnvironment, block, null, ref startup, out created);
                    error = Marshal.GetLastWin32Error();
                }
                finally
                {
                    if (block != IntPtr.Zero) Marshal.FreeHGlobal(block);
                }
                if (!started) return new NativeLaunchOutcome(NativeLaunchStatus.Failed, null, error);
                CloseHandle(created.hThread);
                handle = new SafeWaitHandle(created.hProcess, true);
                DateTimeOffset? startTime = Ended(cut, cancellation) == CutEnd.None ? StartTimeOf(handle) : null;
                issued = new NativeLaunchOutcome(NativeLaunchStatus.Created, new PinnedProcess(created.dwProcessId, startTime, handle), 0);
                return issued;
            }
            finally
            {
                // [Constraint] The transfer: no allocation, no call but IntPtr's inequality and Volatile.Write.
                if (issued == null && (handle != null || created.hProcess != IntPtr.Zero))
                {
                    keeper.Handle = handle;
                    keeper.Raw = handle == null ? created.hProcess : IntPtr.Zero;
                    Volatile.Write(ref keeper.State, KeptFilled);
                }
                else Volatile.Write(ref keeper.State, KeptVacant);
            }
        }

        // [Constraint] The fault course of a created process that was never issued (an allocation failure between its
        //   creation and its answer) leaves its exact handle (the wrapper, else the raw handle) in this host's kept
        //   list, unclaimed, neither killed nor closed, since only the caller's course knows whether it was an owned or
        //   an independent creation; SettleUnissued is its only exit. KeepUnissued places a process exactly there,
        //   through the same Reserve and fill as that fault course; internal rather than private only so the unit's
        //   own test can place a real process on this course (the allocation fault itself is not forced).
        internal void KeepUnissued(SafeWaitHandle handle, IntPtr rawProcess)
        {
            KeepUnissued(handle, rawProcess, null);
        }

        // [Constraint] The same for a contained root: job is the root's Job, kept with it and closed only by the
        //   settlement that read it empty after the root's observed exit, never by Release.
        internal void KeepUnissued(SafeWaitHandle handle, IntPtr rawProcess, SafeWaitHandle job)
        {
            KeptProcess keeper = Reserve();
            if (handle == null && rawProcess == IntPtr.Zero)
            {
                Volatile.Write(ref keeper.State, KeptVacant);
                return;
            }
            keeper.Handle = handle;
            keeper.Raw = rawProcess;
            keeper.Job = job;
            Volatile.Write(ref keeper.State, KeptFilled);
        }

        // [Constraint] The keeper registered before a creation effect: allocated and added to the kept list under its
        //   lock (vacated records purged first), so the fault course needs neither. A failure here is thrown before
        //   any effect.
        private KeptProcess Reserve()
        {
            var keeper = new KeptProcess();
            lock (_keptGate)
            {
                Purge();
                _kept.Add(keeper);
            }
            return keeper;
        }

        // [Constraint] Under the list's lock: removes every vacated record, allocating nothing.
        private void Purge()
        {
            for (int at = _kept.Count - 1; at >= 0; at--)
            {
                if (Volatile.Read(ref _kept[at].State) == KeptVacant) _kept.RemoveAt(at);
            }
        }

        public UnissuedSettlement SettleUnissued(UnissuedCourse course, MonotonicCut cut, CancellationToken cancellation)
        {
            KeptProcess[] kept;
            lock (_keptGate)
            {
                Purge();
                if (course == UnissuedCourse.Release || course == UnissuedCourse.Stop)
                {
                    foreach (KeptProcess process in _kept)
                    {
                        if (process.Claim != KeptClaim.Unclaimed || Volatile.Read(ref process.State) != KeptFilled) continue;
                        if (course == UnissuedCourse.Stop) process.Claim = KeptClaim.Stopping;
                        else if (process.Job == null) process.Claim = KeptClaim.Released;
                    }
                }
                kept = _kept.ToArray();
            }
            foreach (KeptProcess process in kept)
            {
                if (process.Claim == KeptClaim.Released) Drop(process);
                else if (process.Claim == KeptClaim.Stopping && course != UnissuedCourse.Release && KeptEnded(process, cut, cancellation)) Drop(process);
            }
            int still;
            lock (_keptGate)
            {
                Purge();
                still = _kept.Count;
            }
            return new UnissuedSettlement(still == 0 ? UnissuedStatus.Settled : UnissuedStatus.Owed, still);
        }

        // [Constraint] A kept uncontained process ends as KilledAndExited. A kept contained root ends only when its
        //   Job, terminated, was read empty within the cut (TerminateContainment) and then, behind its own check, a
        //   wait on the root's kept handle for the cut's remaining time observed it signalled (a Job read empty can
        //   precede its root's signal, and a kill of a dying root is refused, so no instant poll decides it); anything
        //   less keeps both.
        private bool KeptEnded(KeptProcess process, MonotonicCut cut, CancellationToken cancellation)
        {
            if (process.Job == null) return KilledAndExited(process.Handle, process.Raw, cut, cancellation);
            if (TerminateContainment(new ContainmentJob(process.Job), cut, cancellation).Status != ContainmentEndStatus.Empty) return false;
            if (Ended(cut, cancellation) != CutEnd.None) return false;
            return Signalled(process.Handle, process.Raw, cut.Remaining(_time.GetElapsedTime(cut.EntryTimestamp)), cancellation);
        }

        // [Constraint] One kill through the kept handle, then (behind its own check) one wait for the exit: for the
        //   cut's remaining time when the kill was accepted, an instant poll when it was refused (the process may have
        //   ended by itself). True only when the process object was observed signalled; nothing is submitted once the
        //   cut or the token ended.
        private bool KilledAndExited(SafeWaitHandle handle, IntPtr rawProcess, MonotonicCut cut, CancellationToken cancellation)
        {
            if (Ended(cut, cancellation) != CutEnd.None) return false;
            bool killed = handle != null ? TerminateProcess(handle, KillExitCode) : TerminateRawProcess(rawProcess, KillExitCode);
            if (Ended(cut, cancellation) != CutEnd.None) return false;
            TimeSpan remaining = killed ? cut.Remaining(_time.GetElapsedTime(cut.EntryTimestamp)) : TimeSpan.Zero;
            return Signalled(handle, rawProcess, remaining, cancellation);
        }

        // [Constraint] One wait on the kept handle (the wrapper, else the raw handle) for at most remaining; true only
        //   when the process object was observed signalled.
        private static bool Signalled(SafeWaitHandle handle, IntPtr rawProcess, TimeSpan remaining, CancellationToken cancellation)
        {
            if (handle != null) return WaitForExit(handle, remaining, cancellation) == WaitObject0;
            double milliseconds = Math.Ceiling(remaining.TotalMilliseconds);
            return WaitForRawObject(rawProcess, milliseconds >= LongestWait ? LongestWait : (uint)milliseconds) == WaitObject0;
        }

        // [Constraint] Removes a kept process from the list, then closes its one handle and, for a contained root, its
        //   Job (closes that cannot throw).
        private void Drop(KeptProcess process)
        {
            lock (_keptGate)
            {
                for (int at = 0; at < _kept.Count; at++)
                {
                    if (_kept[at] != process) continue;
                    _kept.RemoveAt(at);
                    break;
                }
            }
            if (process.Handle != null) process.Handle.Dispose();
            else CloseHandle(process.Raw);
            if (process.Job != null) process.Job.Dispose();
        }

        private enum KeptClaim { Unclaimed, Released, Stopping }

        // [Constraint] A keeper record: registered empty (KeptReserved) before a creation effect, then either filled
        //   (KeptFilled) with the created process this host could not issue (its only handle, the wrapper or, when none
        //   could be made, the raw handle; its Job when it is a contained root, else null) or vacated (KeptVacant).
        //   Fields, not properties, so the fault course fills it with plain stores; State is written last with
        //   Volatile.Write and read with Volatile.Read. Claim is the course that claimed a filled record, if any.
        private sealed class KeptProcess
        {
            internal SafeWaitHandle Handle;
            internal IntPtr Raw;
            internal SafeWaitHandle Job;
            internal int State;
            internal KeptClaim Claim;
        }

        // [Constraint] A handle opened for this exact pid, bound to the start time read through that same handle
        //   (Pinned); otherwise no capability and nothing open: Expired or Cancelled when the cut lapsed or the caller
        //   withdrew before the open, Absent when the open was refused with ERROR_INVALID_PARAMETER (no process has
        //   that pid), Unavailable with the error when it was refused for any other reason or the start time could not
        //   be read.
        // [Constraint] SYNCHRONIZE for the exit poll and wait, PROCESS_QUERY_LIMITED_INFORMATION for the start time and
        //   exit code, PROCESS_TERMINATE for Kill through the retained handle (IProcessHost.Pin's control rights);
        //   nothing else, never inheritable.
        // [Constraint] A lapse or withdrawal found by the check before the start-time read also answers Expired or
        //   Cancelled, after the opened handle is closed: Pin never issues an unidentified capability. The opened
        //   handle has one temporary owner here until the answer carrying it is issued: a fault before that (an
        //   allocation failure) closes it, the raw handle itself when no wrapper exists, and never terminates the
        //   target.
        public NativePin Pin(int pid, MonotonicCut cut, CancellationToken cancellation)
        {
            CutEnd end = Ended(cut, cancellation);
            if (end != CutEnd.None) return PinStopped(end);
            IntPtr opened = OpenProcess(Synchronize | ProcessQueryLimitedInformation | ProcessTerminate, false, pid);
            if (opened == IntPtr.Zero)
            {
                int refused = Marshal.GetLastWin32Error();
                return new NativePin(refused == ErrorInvalidParameter ? NativePinStatus.Absent : NativePinStatus.Unavailable, null, refused);
            }
            SafeWaitHandle handle = null;
            NativePin issued = null;
            try
            {
                handle = new SafeWaitHandle(opened, true);
                opened = IntPtr.Zero;
                end = Ended(cut, cancellation);
                if (end != CutEnd.None) return PinStopped(end);
                long creation, exit, kernel, user;
                if (!GetProcessTimes(handle, out creation, out exit, out kernel, out user)) return new NativePin(NativePinStatus.Unavailable, null, Marshal.GetLastWin32Error());
                issued = new NativePin(NativePinStatus.Pinned, new PinnedProcess(pid, StartTimeFrom(creation), handle), 0);
                return issued;
            }
            finally
            {
                if (issued == null)
                {
                    if (handle != null) handle.Dispose();
                    else if (opened != IntPtr.Zero) CloseHandle(opened);
                }
            }
        }

        public NativeExitOutcome Terminate(PinnedProcess process, InterventionKind kind, MonotonicCut cut, CancellationToken cancellation)
        {
            CutEnd end = Ended(cut, cancellation);
            if (end != CutEnd.None) return Stopped(end);
            if (kind != InterventionKind.Kill) return Outcome(NativeExitStatus.Failed, ErrorNotSupported);
            if (process.Handle.IsClosed || process.Handle.IsInvalid) return Outcome(NativeExitStatus.Failed, ErrorInvalidHandle);
            if (!TerminateProcess(process.Handle, KillExitCode))
            {
                int refused = Marshal.GetLastWin32Error();
                NativeExitOutcome already = Observe(process, cut, cancellation);
                return already.Status == NativeExitStatus.StillRunning ? Outcome(NativeExitStatus.Failed, refused) : already;
            }
            end = Ended(cut, cancellation);
            if (end != CutEnd.None) return Stopped(end);
            uint waited = WaitForExit(process.Handle, cut.Remaining(_time.GetElapsedTime(cut.EntryTimestamp)), cancellation);
            if (waited == WaitFailed) return Outcome(NativeExitStatus.Failed, Marshal.GetLastWin32Error());
            if (waited == WaitObject0) return Observe(process, cut, cancellation);
            end = Ended(cut, cancellation);
            return end != CutEnd.None ? Stopped(end) : Outcome(NativeExitStatus.StillRunning, 0);
        }

        // [Constraint] Zero timeout: an instant poll of the process object's signalled state, never a wait.
        public NativeExitOutcome ObserveExit(PinnedProcess process, MonotonicCut cut, CancellationToken cancellation)
        {
            return Observe(process, cut, cancellation);
        }

        public NativeExitOutcome RequestKill(PinnedProcess process, MonotonicCut cut, CancellationToken cancellation)
        {
            CutEnd end = Ended(cut, cancellation);
            if (end != CutEnd.None) return Stopped(end);
            if (process.Handle.IsClosed || process.Handle.IsInvalid) return Outcome(NativeExitStatus.Failed, ErrorInvalidHandle);
            if (TerminateProcess(process.Handle, KillExitCode)) return Outcome(NativeExitStatus.StillRunning, 0);
            int refused = Marshal.GetLastWin32Error();
            NativeExitOutcome already = Observe(process, cut, cancellation);
            return already.Status == NativeExitStatus.StillRunning ? Outcome(NativeExitStatus.Failed, refused) : already;
        }

        // [Constraint] Checks: the wait, then the exit-code read after an observed signal.
        public NativeExitOutcome AwaitExit(PinnedProcess process, MonotonicCut cut, CancellationToken cancellation)
        {
            CutEnd end = Ended(cut, cancellation);
            if (end != CutEnd.None) return Stopped(end);
            if (process.Handle.IsClosed || process.Handle.IsInvalid) return Outcome(NativeExitStatus.Failed, ErrorInvalidHandle);
            uint waited = WaitForExit(process.Handle, cut.Remaining(_time.GetElapsedTime(cut.EntryTimestamp)), cancellation);
            if (waited == WaitFailed) return Outcome(NativeExitStatus.Failed, Marshal.GetLastWin32Error());
            if (waited == WaitObject0) return Observe(process, cut, cancellation);
            end = Ended(cut, cancellation);
            return end != CutEnd.None ? Stopped(end) : Outcome(NativeExitStatus.StillRunning, 0);
        }

        public void Release(PinnedProcess process)
        {
            process.Handle.Dispose();
        }

        // [Constraint] The current-process pseudo handle needs no close and issues nothing owed to Release.
        public NativeSelf ObserveSelf()
        {
            int pid = GetCurrentProcessId();
            long creation, exit, kernel, user;
            if (!GetProcessTimes(GetCurrentProcess(), out creation, out exit, out kernel, out user)) return new NativeSelf(NativeSelfStatus.Unavailable, pid, default(DateTimeOffset), Marshal.GetLastWin32Error());
            return new NativeSelf(NativeSelfStatus.Observed, pid, StartTimeFrom(creation), 0);
        }

        // [Constraint] The Job is created unnamed with default security (a non-inheritable handle), gets kill-on-close
        //   and no breakaway limit before any process exists, and reaches CreateProcess only as its Job-list attribute
        //   (PROC_THREAD_ATTRIBUTE_JOB_LIST, Windows 10 / Server 2016 or later). Until both capabilities are issued
        //   the Job is this call's own temporary: every course that created no root closes it.
        // [Constraint] A fault after the root was created (an allocation failure before both capabilities were issued)
        //   fills the keeper registered before the effect with the root's exact handle (the wrapper, else the raw
        //   handle) and its Job, unclaimed, neither killed nor closed here, so no handle is left to a finalizer and no
        //   root's end goes unobserved; the fault is then thrown. created is written by CreateProcessInJob itself (a
        //   blittable out struct, pinned, not copied back), so the root's raw handle is in this frame even when
        //   StartInJob's later frees fail.
        public NativeContainedLaunch CreateContained(NativeLaunchSpec spec, MonotonicCut cut, CancellationToken cancellation)
        {
            NativeContainedLaunch stopped = ContainedNotSubmitted(Ended(cut, cancellation));
            if (stopped != null) return stopped;
            if (spec.Stdio != StdioInheritance.Disabled) return ContainedFailed(ErrorNotSupported);
            if (string.IsNullOrEmpty(spec.Image) || spec.Arguments.IsDefault || !ValidEnvironment(spec.Environment)) return ContainedFailed(ErrorInvalidParameter);
            string environment = null;
            if (!spec.Environment.IsEmpty)
            {
                stopped = ContainedNotSubmitted(Ended(cut, cancellation));
                if (stopped != null) return stopped;
                List<KeyValuePair<string, string>> inherited = ReadEnvironment();
                if (inherited == null) return ContainedFailed(NoEstablishedCode);
                environment = Overlaid(inherited, spec.Environment);
            }
            StringBuilder commandLine = CommandLine(spec.Image, spec.Arguments);
            if (commandLine == null) return ContainedFailed(ErrorInvalidParameter);
            stopped = ContainedNotSubmitted(Ended(cut, cancellation));
            if (stopped != null) return stopped;
            SafeWaitHandle job = null;
            ProcessInformation created = default(ProcessInformation);
            SafeWaitHandle process = null;
            NativeContainedLaunch issued = null;
            KeptProcess keeper = Reserve();
            try
            {
                job = CreateJobObject(IntPtr.Zero, IntPtr.Zero);
                int error = Marshal.GetLastWin32Error();
                if (job.IsInvalid) return ContainedFailed(error);
                stopped = ContainedNotSubmitted(Ended(cut, cancellation));
                if (stopped != null) return stopped;
                var limits = new ExtendedLimitInformation();
                limits.BasicLimitInformation.LimitFlags = KillOnJobClose;
                if (!SetInformationJobObject(job, JobExtendedLimits, ref limits, (uint)Marshal.SizeOf(typeof(ExtendedLimitInformation)))) return ContainedFailed(Marshal.GetLastWin32Error());
                CutEnd beforeCreation;
                bool started = StartInJob(job, spec.Image, commandLine, environment, cut, cancellation, out created, out error, out beforeCreation);
                if (beforeCreation != CutEnd.None) return ContainedNotSubmitted(beforeCreation);
                if (!started) return ContainedFailed(error);
                CloseHandle(created.hThread);
                process = new SafeWaitHandle(created.hProcess, true);
                DateTimeOffset? startTime = Ended(cut, cancellation) == CutEnd.None ? StartTimeOf(process) : null;
                issued = new NativeContainedLaunch(NativeLaunchStatus.Created, new ContainmentJob(job), new PinnedProcess(created.dwProcessId, startTime, process), 0);
                return issued;
            }
            finally
            {
                // [Constraint] The transfer: no allocation, no call but IntPtr's inequality and Volatile.Write.
                if (issued == null && (process != null || created.hProcess != IntPtr.Zero))
                {
                    keeper.Handle = process;
                    keeper.Raw = process == null ? created.hProcess : IntPtr.Zero;
                    keeper.Job = job;
                    Volatile.Write(ref keeper.State, KeptFilled);
                }
                else
                {
                    Volatile.Write(ref keeper.State, KeptVacant);
                    if (issued == null && job != null) job.Dispose();
                }
            }
        }

        // [Constraint] A listed pid equal to an open held pin's pid is that same process, since the held handle keeps
        //   its pid from reuse; a held pin is never opened again, re-pinned or released here.
        public NativeMembership ObserveMembers(ContainmentJob containment, ImmutableArray<PinnedProcess> held, MonotonicCut cut, CancellationToken cancellation)
        {
            CutEnd end = Ended(cut, cancellation);
            if (end != CutEnd.None) return Membership(MembershipStopped(end), ImmutableArray<PinnedProcess>.Empty, 0, 0, 0, 0, 0, null, null, 0);
            if (held.IsDefault || !Open(held)) return Membership(NativeMembershipStatus.Failed, ImmutableArray<PinnedProcess>.Empty, 0, 0, 0, 0, 0, null, null, ErrorInvalidParameter);
            if (containment.Handle.IsClosed || containment.Handle.IsInvalid) return Membership(NativeMembershipStatus.Failed, ImmutableArray<PinnedProcess>.Empty, 0, 0, 0, 0, 0, null, null, ErrorInvalidHandle);
            var pins = new List<PinnedProcess>();
            PinnedProcess pending = null;
            NativeMembership answer = null;
            try
            {
                int error;
                JobAccounting before = Accounting(containment.Handle, out error);
                end = Ended(cut, cancellation);
                if (end != CutEnd.None) return Membership(MembershipStopped(end), ImmutableArray<PinnedProcess>.Empty, 0, 0, 0, 0, 0, before, null, 0);
                if (before == null) return Membership(NativeMembershipStatus.Failed, ImmutableArray<PinnedProcess>.Empty, 0, 0, 0, 0, 0, null, null, error);
                int[] listed = ProcessIds(containment.Handle, cut, cancellation, out error, out end);
                if (listed == null && end == CutEnd.None) end = Ended(cut, cancellation);
                if (end != CutEnd.None) return Membership(MembershipStopped(end), ImmutableArray<PinnedProcess>.Empty, 0, 0, 0, 0, 0, before, null, 0);
                if (listed == null) return Membership(NativeMembershipStatus.Failed, ImmutableArray<PinnedProcess>.Empty, 0, 0, 0, 0, 0, before, null, error);
                pins.Capacity = listed.Length;
                int holding = 0, gone = 0, outside = 0, unestablished = 0;
                foreach (int pid in listed)
                {
                    if (Holds(held, pid))
                    {
                        holding++;
                        continue;
                    }
                    if (end == CutEnd.None) end = Ended(cut, cancellation);
                    if (end != CutEnd.None)
                    {
                        unestablished++;
                        continue;
                    }
                    MemberRead read = PinMember(containment.Handle, pid, cut, cancellation, out pending);
                    if (read == MemberRead.Pinned)
                    {
                        pins.Add(pending);
                        pending = null;
                    }
                    else if (read == MemberRead.Gone) gone++;
                    else if (read == MemberRead.Outside) outside++;
                    else unestablished++;
                    if (read == MemberRead.Stopped) end = Ended(cut, cancellation);
                }
                JobAccounting after = null;
                error = 0;
                if (end == CutEnd.None) end = Ended(cut, cancellation);
                if (end == CutEnd.None)
                {
                    after = Accounting(containment.Handle, out error);
                    end = Ended(cut, cancellation);
                }
                MembershipCoverage coverage = end == CutEnd.None && after != null && unestablished == 0 ? MembershipCoverage.Partial : MembershipCoverage.Unknown;
                NativeMembershipStatus status = end == CutEnd.None ? NativeMembershipStatus.Observed : MembershipStopped(end);
                answer = new NativeMembership(status, pins.ToImmutableArray(), listed.Length, holding, gone, outside, unestablished, before, after, coverage, end == CutEnd.None ? error : 0, _time.GetUtcNow());
                return answer;
            }
            finally
            {
                if (answer == null)
                {
                    if (pending != null) pending.Handle.Dispose();
                    foreach (PinnedProcess pin in pins) pin.Handle.Dispose();
                }
            }
        }

        // [Constraint] Readings are taken only after TerminateJobObject succeeded; a refused termination answers
        //   Failed with its error and takes no reading. Every answer after a native call is classified after that call
        //   returned, elapsed first: a reading of no active process that returned after the cut lapsed or the caller
        //   withdrew answers the stop, keeping that real reading as Last, never Empty.
        public NativeContainmentEnd TerminateContainment(ContainmentJob containment, MonotonicCut cut, CancellationToken cancellation)
        {
            CutEnd end = Ended(cut, cancellation);
            if (end != CutEnd.None) return Ending(EndStopped(end), null, 0);
            if (containment.Handle.IsClosed || containment.Handle.IsInvalid) return Ending(ContainmentEndStatus.Failed, null, ErrorInvalidHandle);
            bool terminated = TerminateJobObject(containment.Handle, KillExitCode);
            int refused = terminated ? 0 : Marshal.GetLastWin32Error();
            JobAccounting last = null;
            while (true)
            {
                end = Ended(cut, cancellation);
                if (end != CutEnd.None) return Ending(EndStopped(end), last, 0);
                if (!terminated) return Ending(ContainmentEndStatus.Failed, null, refused);
                int error;
                JobAccounting reading = Accounting(containment.Handle, out error);
                if (reading != null) last = reading;
                end = Ended(cut, cancellation);
                if (end != CutEnd.None) return Ending(EndStopped(end), last, 0);
                if (reading == null) return Ending(ContainmentEndStatus.Failed, last, error);
                if (reading.ActiveProcesses == 0) return Ending(ContainmentEndStatus.Empty, last, 0);
                Pause(cut.Remaining(_time.GetElapsedTime(cut.EntryTimestamp)), cancellation);
            }
        }

        public bool RequestContainmentStop(ContainmentJob containment, MonotonicCut cut, CancellationToken cancellation)
        {
            if (Ended(cut, cancellation) != CutEnd.None) return false;
            if (containment.Handle.IsClosed || containment.Handle.IsInvalid) return false;
            return TerminateJobObject(containment.Handle, KillExitCode);
        }

        public void ReleaseContainment(ContainmentJob containment)
        {
            containment.Handle.Dispose();
        }

        // [Constraint] The Job-list attribute is formatted in this process's memory, holding the Job handle referenced
        //   until CreateProcess returned. After that setup, and immediately before CreateProcess, the caller's original
        //   cut and token are checked again (elapsed first); when either has ended, nothing is created, the stop is
        //   returned in beforeCreation and the setup is freed. No standard handle is given, as for Create
        //   (UseStdHandles).
        private bool StartInJob(SafeWaitHandle job, string image, StringBuilder commandLine, string environment, MonotonicCut cut, CancellationToken cancellation, out ProcessInformation created, out int error, out CutEnd beforeCreation)
        {
            created = default(ProcessInformation);
            error = 0;
            beforeCreation = CutEnd.None;
            IntPtr size = IntPtr.Zero;
            InitializeProcThreadAttributeList(IntPtr.Zero, 1, 0, ref size);
            if (size == IntPtr.Zero)
            {
                error = Marshal.GetLastWin32Error();
                return false;
            }
            IntPtr attributes = IntPtr.Zero, jobList = IntPtr.Zero, block = IntPtr.Zero;
            bool initialized = false, jobHeld = false;
            try
            {
                attributes = Marshal.AllocHGlobal(size);
                if (!InitializeProcThreadAttributeList(attributes, 1, 0, ref size))
                {
                    error = Marshal.GetLastWin32Error();
                    return false;
                }
                initialized = true;
                jobList = Marshal.AllocHGlobal(IntPtr.Size);
                job.DangerousAddRef(ref jobHeld);
                Marshal.WriteIntPtr(jobList, job.DangerousGetHandle());
                if (!UpdateProcThreadAttribute(attributes, 0, (IntPtr)ProcThreadAttributeJobList, jobList, (IntPtr)IntPtr.Size, IntPtr.Zero, IntPtr.Zero))
                {
                    error = Marshal.GetLastWin32Error();
                    return false;
                }
                var startup = new StartupInfoEx();
                startup.StartupInfo.cb = Marshal.SizeOf(typeof(StartupInfoEx));
                startup.StartupInfo.dwFlags = UseStdHandles;
                startup.AttributeList = attributes;
                if (environment != null) block = Marshal.StringToHGlobalUni(environment);
                beforeCreation = Ended(cut, cancellation);
                if (beforeCreation != CutEnd.None) return false;
                bool started = CreateProcessInJob(image, commandLine, IntPtr.Zero, IntPtr.Zero, false, ExtendedStartupInfoPresent | (environment == null ? 0 : CreateUnicodeEnvironment), block, null, ref startup, out created);
                error = started ? 0 : Marshal.GetLastWin32Error();
                return started;
            }
            finally
            {
                if (block != IntPtr.Zero) Marshal.FreeHGlobal(block);
                if (initialized) DeleteProcThreadAttributeList(attributes);
                if (attributes != IntPtr.Zero) Marshal.FreeHGlobal(attributes);
                if (jobList != IntPtr.Zero) Marshal.FreeHGlobal(jobList);
                if (jobHeld) job.DangerousRelease();
            }
        }

        private enum MemberRead { Pinned, Gone, Outside, Unestablished, Stopped }

        // [Constraint] One listed pid: open with Pin's control rights, confirm membership of this Job through that
        //   handle, then read the start time through it; each step behind its own check. ERROR_INVALID_PARAMETER from
        //   the open means no process has that pid now (Gone). Anything not pinned is closed here, the raw handle too
        //   when its wrapper cannot be made; a pin returned is owed by the caller from that return.
        private MemberRead PinMember(SafeWaitHandle job, int pid, MonotonicCut cut, CancellationToken cancellation, out PinnedProcess pin)
        {
            pin = null;
            IntPtr opened = OpenProcess(Synchronize | ProcessQueryLimitedInformation | ProcessTerminate, false, pid);
            if (opened == IntPtr.Zero) return Marshal.GetLastWin32Error() == ErrorInvalidParameter ? MemberRead.Gone : MemberRead.Unestablished;
            SafeWaitHandle handle = null;
            bool kept = false;
            try
            {
                handle = new SafeWaitHandle(opened, true);
                opened = IntPtr.Zero;
                if (Ended(cut, cancellation) != CutEnd.None) return MemberRead.Stopped;
                bool member;
                if (!IsProcessInJob(handle, job, out member)) return MemberRead.Unestablished;
                if (!member) return MemberRead.Outside;
                if (Ended(cut, cancellation) != CutEnd.None) return MemberRead.Stopped;
                DateTimeOffset? startTime = StartTimeOf(handle);
                if (startTime == null) return MemberRead.Unestablished;
                pin = new PinnedProcess(pid, startTime, handle);
                kept = true;
                return MemberRead.Pinned;
            }
            finally
            {
                if (!kept)
                {
                    if (handle != null) handle.Dispose();
                    else if (opened != IntPtr.Zero) CloseHandle(opened);
                }
            }
        }

        private static bool Open(ImmutableArray<PinnedProcess> held)
        {
            foreach (PinnedProcess pin in held)
            {
                if (pin == null || pin.Handle == null || pin.Handle.IsClosed || pin.Handle.IsInvalid) return false;
            }
            return true;
        }

        private static bool Holds(ImmutableArray<PinnedProcess> held, int pid)
        {
            foreach (PinnedProcess pin in held)
            {
                if (pin.Pid == pid) return true;
            }
            return false;
        }

        // [Constraint] Null with the Win32 error when the reading is refused.
        private static JobAccounting Accounting(SafeWaitHandle job, out int error)
        {
            var accounting = new BasicAccountingInformation();
            if (!QueryInformationJobObject(job, JobBasicAccounting, ref accounting, (uint)Marshal.SizeOf(typeof(BasicAccountingInformation)), IntPtr.Zero))
            {
                error = Marshal.GetLastWin32Error();
                return null;
            }
            error = 0;
            return new JobAccounting(unchecked((int)accounting.TotalProcesses), unchecked((int)accounting.ActiveProcesses));
        }

        // [Constraint] One complete listing of the Job's own pids: two counts, then the identifiers. The first query
        //   has room for one identifier (a Job holding only its root); each later one is sized from the assigned count
        //   the previous query reported, at most eight queries. The caller's check admits the first query; each later
        //   query is admitted by its own check of the original cut and token, elapsed first, and a stop there answers
        //   null with the stop in stopped (no partial listing is returned). Null with the Win32 error otherwise
        //   (ERROR_MORE_DATA when the listing never fitted).
        private int[] ProcessIds(SafeWaitHandle job, MonotonicCut cut, CancellationToken cancellation, out int error, out CutEnd stopped)
        {
            int capacity = 1;
            stopped = CutEnd.None;
            for (int attempt = 0; attempt < 8; attempt++)
            {
                if (attempt > 0)
                {
                    stopped = Ended(cut, cancellation);
                    if (stopped != CutEnd.None)
                    {
                        error = 0;
                        return null;
                    }
                }
                int size = 8 + IntPtr.Size * capacity;
                IntPtr buffer = Marshal.AllocHGlobal(size);
                try
                {
                    if (!QueryInformationJobObject(job, JobBasicProcessIdList, buffer, (uint)size, IntPtr.Zero))
                    {
                        error = Marshal.GetLastWin32Error();
                        if (error != ErrorMoreData) return null;
                    }
                    int assigned = Marshal.ReadInt32(buffer, 0), listed = Marshal.ReadInt32(buffer, 4);
                    if (listed < assigned)
                    {
                        capacity = assigned + 32;
                        continue;
                    }
                    var ids = new int[listed];
                    for (int at = 0; at < listed; at++) ids[at] = unchecked((int)Marshal.ReadIntPtr(buffer, 8 + at * IntPtr.Size).ToInt64());
                    error = 0;
                    return ids;
                }
                finally
                {
                    Marshal.FreeHGlobal(buffer);
                }
            }
            error = ErrorMoreData;
            return null;
        }

        // [Constraint] At most the poll interval and never past the cut's remaining time, waking early on the caller's
        //   withdrawal: one wait on a fresh unnamed event nothing signals, never on the Job, whose signalled state
        //   belongs to its end-of-job time limit and, once set, would turn the pause into a busy loop. The interval is
        //   only a native polling cadence; every decision still reads the cut's own clock. The next reading decides.
        private static void Pause(TimeSpan remaining, CancellationToken cancellation)
        {
            using (var idle = new ManualResetEvent(false)) WaitForExit(idle.SafeWaitHandle, remaining < EmptinessPoll ? remaining : EmptinessPoll, cancellation);
        }

        private static NativePin PinStopped(CutEnd end)
        {
            return new NativePin(end == CutEnd.Expired ? NativePinStatus.Expired : NativePinStatus.Cancelled, null, 0);
        }

        private static NativeContainedLaunch ContainedNotSubmitted(CutEnd end)
        {
            if (end == CutEnd.None) return null;
            return new NativeContainedLaunch(end == CutEnd.Expired ? NativeLaunchStatus.Expired : NativeLaunchStatus.Cancelled, null, null, 0);
        }

        private static NativeContainedLaunch ContainedFailed(int error)
        {
            return new NativeContainedLaunch(NativeLaunchStatus.Failed, null, null, error);
        }

        private static NativeMembershipStatus MembershipStopped(CutEnd end)
        {
            return end == CutEnd.Expired ? NativeMembershipStatus.Expired : NativeMembershipStatus.Cancelled;
        }

        private static ContainmentEndStatus EndStopped(CutEnd end)
        {
            return end == CutEnd.Expired ? ContainmentEndStatus.Expired : ContainmentEndStatus.Cancelled;
        }

        // [Constraint] An answer of a round that did not run to its end: coverage Unknown.
        private NativeMembership Membership(NativeMembershipStatus status, ImmutableArray<PinnedProcess> pinned, int listed, int held, int gone, int outside, int unestablished, JobAccounting before, JobAccounting after, int error)
        {
            return new NativeMembership(status, pinned, listed, held, gone, outside, unestablished, before, after, MembershipCoverage.Unknown, error, _time.GetUtcNow());
        }

        private NativeContainmentEnd Ending(ContainmentEndStatus status, JobAccounting last, int error)
        {
            return new NativeContainmentEnd(status, last, error, _time.GetUtcNow());
        }

        private NativeExitOutcome Observe(PinnedProcess process, MonotonicCut cut, CancellationToken cancellation)
        {
            CutEnd end = Ended(cut, cancellation);
            if (end != CutEnd.None) return Stopped(end);
            if (process.Handle.IsClosed || process.Handle.IsInvalid) return Outcome(NativeExitStatus.Failed, ErrorInvalidHandle);
            uint polled = WaitForSingleObject(process.Handle, 0);
            if (polled == WaitTimeout) return Outcome(NativeExitStatus.StillRunning, 0);
            if (polled != WaitObject0) return Outcome(NativeExitStatus.Failed, Marshal.GetLastWin32Error());
            end = Ended(cut, cancellation);
            if (end != CutEnd.None) return Stopped(end);
            uint code;
            if (!GetExitCodeProcess(process.Handle, out code)) return Outcome(NativeExitStatus.Failed, Marshal.GetLastWin32Error());
            return Outcome(NativeExitStatus.Exited, unchecked((int)code));
        }

        // [Constraint] One wait on the process object (or, for Pause, its idle event) and, when the token can be
        //   cancelled, its wait handle; both are referenced for the wait's duration so neither closes under it.
        private static uint WaitForExit(SafeWaitHandle process, TimeSpan remaining, CancellationToken cancellation)
        {
            double milliseconds = Math.Ceiling(remaining.TotalMilliseconds);
            uint timeout = milliseconds >= LongestWait ? LongestWait : (uint)milliseconds;
            SafeWaitHandle withdrawal = null;
            if (cancellation.CanBeCanceled)
            {
                try { withdrawal = cancellation.WaitHandle.SafeWaitHandle; }
                catch (ObjectDisposedException) { withdrawal = null; }
            }
            bool processHeld = false, withdrawalHeld = false;
            try
            {
                process.DangerousAddRef(ref processHeld);
                if (withdrawal != null) withdrawal.DangerousAddRef(ref withdrawalHeld);
                IntPtr[] handles = withdrawalHeld ? new[] { process.DangerousGetHandle(), withdrawal.DangerousGetHandle() } : new[] { process.DangerousGetHandle() };
                return WaitForMultipleObjects((uint)handles.Length, handles, false, timeout);
            }
            finally
            {
                if (withdrawalHeld) withdrawal.DangerousRelease();
                if (processHeld) process.DangerousRelease();
            }
        }

        private CutEnd Ended(MonotonicCut cut, CancellationToken cancellation)
        {
            return cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
        }

        private static NativeLaunchOutcome NotSubmitted(CutEnd end)
        {
            if (end == CutEnd.None) return null;
            return new NativeLaunchOutcome(end == CutEnd.Expired ? NativeLaunchStatus.Expired : NativeLaunchStatus.Cancelled, null, 0);
        }

        private NativeExitOutcome Stopped(CutEnd end)
        {
            return Outcome(end == CutEnd.Expired ? NativeExitStatus.Expired : NativeExitStatus.Cancelled, 0);
        }

        private NativeExitOutcome Outcome(NativeExitStatus status, int code)
        {
            return new NativeExitOutcome(status, code, _time.GetUtcNow());
        }

        private static DateTimeOffset? StartTimeOf(SafeWaitHandle handle)
        {
            long creation, exit, kernel, user;
            if (!GetProcessTimes(handle, out creation, out exit, out kernel, out user)) return null;
            return StartTimeFrom(creation);
        }

        private static DateTimeOffset StartTimeFrom(long creation)
        {
            return new DateTimeOffset(DateTime.FromFileTimeUtc(creation), TimeSpan.Zero);
        }

        // [Constraint] The image is argument zero, always quoted (a path holds no quote). Each argument is quoted so
        //   that CommandLineToArgvW and the C runtime read it back exactly; null when an argument is null or holds a
        //   NUL.
        private static StringBuilder CommandLine(string image, ImmutableArray<string> arguments)
        {
            if (image.IndexOf('"') >= 0 || image.IndexOf('\0') >= 0) return null;
            var line = new StringBuilder();
            line.Append('"').Append(image).Append('"');
            foreach (string argument in arguments)
            {
                if (argument == null || argument.IndexOf('\0') >= 0) return null;
                line.Append(' ');
                AppendArgument(line, argument);
            }
            return line;
        }

        private static void AppendArgument(StringBuilder line, string argument)
        {
            if (argument.Length > 0 && argument.IndexOfAny(new[] { ' ', '\t', '\n', '\v', '"' }) < 0)
            {
                line.Append(argument);
                return;
            }
            line.Append('"');
            int at = 0;
            while (at < argument.Length)
            {
                int slashes = 0;
                while (at < argument.Length && argument[at] == '\\')
                {
                    slashes++;
                    at++;
                }
                if (at == argument.Length)
                {
                    line.Append('\\', slashes * 2);
                    break;
                }
                if (argument[at] == '"') line.Append('\\', slashes * 2 + 1).Append('"');
                else line.Append('\\', slashes).Append(argument[at]);
                at++;
            }
            line.Append('"');
        }

        // [Constraint] The port's environment rule, pure: a default array, a missing or malformed entry, or two names
        //   equal ignoring case are invalid. An empty array means the parent's environment unchanged, with no read.
        private static bool ValidEnvironment(ImmutableArray<EnvironmentEntry> entries)
        {
            if (entries.IsDefault) return false;
            var explicitNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (EnvironmentEntry entry in entries)
            {
                if (entry == null || string.IsNullOrEmpty(entry.Name) || entry.Value == null || entry.Name.IndexOf('=') >= 0 || entry.Name.IndexOf('\0') >= 0 || entry.Value.IndexOf('\0') >= 0) return false;
                if (!explicitNames.Add(entry.Name)) return false;
            }
            return true;
        }

        // [Constraint] One native read of this process's raw environment block, every entry included, hidden ones too
        //   (names starting with '=', such as the per-drive =X: directories, which the managed API omits). Null when
        //   the read fails: a failure of unknown cause, since GetEnvironmentStringsW promises no last-error value and
        //   on .NET Framework a prior call's last error can still be in place, so none is read.
        private static List<KeyValuePair<string, string>> ReadEnvironment()
        {
            IntPtr block = GetEnvironmentStrings();
            if (block == IntPtr.Zero) return null;
            var entries = new List<KeyValuePair<string, string>>();
            try
            {
                int offset = 0;
                while (true)
                {
                    string variable = Marshal.PtrToStringUni(block + offset);
                    if (string.IsNullOrEmpty(variable)) break;
                    offset += (variable.Length + 1) * 2;
                    int separator = variable.IndexOf('=', 1);
                    if (separator > 0) entries.Add(new KeyValuePair<string, string>(variable.Substring(0, separator), variable.Substring(separator + 1)));
                }
            }
            finally { FreeEnvironmentStrings(block); }
            return entries;
        }

        // [Constraint] The inherited entries with the explicit ones added or replacing by case-insensitive name, sorted
        //   by name without regard to case, each NAME=value and NUL-terminated, the block ending in one more NUL.
        private static string Overlaid(List<KeyValuePair<string, string>> inherited, ImmutableArray<EnvironmentEntry> entries)
        {
            var merged = new SortedDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (KeyValuePair<string, string> variable in inherited) merged[variable.Key] = variable.Value;
            foreach (EnvironmentEntry entry in entries)
            {
                merged.Remove(entry.Name);
                merged[entry.Name] = entry.Value;
            }
            var text = new StringBuilder();
            foreach (KeyValuePair<string, string> variable in merged) text.Append(variable.Key).Append('=').Append(variable.Value).Append('\0');
            text.Append('\0');
            return text.ToString();
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct StartupInfo
        {
            public int cb;
            public IntPtr lpReserved, lpDesktop, lpTitle;
            public int dwX, dwY, dwXSize, dwYSize, dwXCountChars, dwYCountChars, dwFillAttribute, dwFlags;
            public short wShowWindow, cbReserved2;
            public IntPtr lpReserved2, hStdInput, hStdOutput, hStdError;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct ProcessInformation
        {
            public IntPtr hProcess, hThread;
            public int dwProcessId, dwThreadId;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct StartupInfoEx
        {
            public StartupInfo StartupInfo;
            public IntPtr AttributeList;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct BasicLimitInformation
        {
            public long PerProcessUserTimeLimit, PerJobUserTimeLimit;
            public uint LimitFlags;
            public UIntPtr MinimumWorkingSetSize, MaximumWorkingSetSize;
            public uint ActiveProcessLimit;
            public UIntPtr Affinity;
            public uint PriorityClass, SchedulingClass;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct IoCounters
        {
            public ulong ReadOperationCount, WriteOperationCount, OtherOperationCount, ReadTransferCount, WriteTransferCount, OtherTransferCount;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct ExtendedLimitInformation
        {
            public BasicLimitInformation BasicLimitInformation;
            public IoCounters IoInfo;
            public UIntPtr ProcessMemoryLimit, JobMemoryLimit, PeakProcessMemoryUsed, PeakJobMemoryUsed;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct BasicAccountingInformation
        {
            public long TotalUserTime, TotalKernelTime, ThisPeriodTotalUserTime, ThisPeriodTotalKernelTime;
            public uint TotalPageFaultCount, TotalProcesses, ActiveProcesses, TotalTerminatedProcesses;
        }

        [DllImport("kernel32.dll", EntryPoint = "CreateProcessW", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool CreateProcessInJob(string applicationName, StringBuilder commandLine, IntPtr processAttributes, IntPtr threadAttributes, bool inheritHandles, uint creationFlags, IntPtr environment, string currentDirectory, ref StartupInfoEx startupInfo, out ProcessInformation processInformation);

        // [Constraint] The name argument is always null: the Job is never named, so no other process can open it.
        [DllImport("kernel32.dll", EntryPoint = "CreateJobObjectW", SetLastError = true)]
        private static extern SafeWaitHandle CreateJobObject(IntPtr securityAttributes, IntPtr name);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetInformationJobObject(SafeWaitHandle job, int informationClass, ref ExtendedLimitInformation information, uint length);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool QueryInformationJobObject(SafeWaitHandle job, int informationClass, ref BasicAccountingInformation information, uint length, IntPtr returned);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool QueryInformationJobObject(SafeWaitHandle job, int informationClass, IntPtr information, uint length, IntPtr returned);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool TerminateJobObject(SafeWaitHandle job, uint exitCode);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool IsProcessInJob(SafeWaitHandle process, SafeWaitHandle job, out bool result);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool InitializeProcThreadAttributeList(IntPtr attributeList, int attributeCount, int flags, ref IntPtr size);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool UpdateProcThreadAttribute(IntPtr attributeList, uint flags, IntPtr attribute, IntPtr value, IntPtr size, IntPtr previousValue, IntPtr returnSize);

        [DllImport("kernel32.dll")]
        private static extern void DeleteProcThreadAttributeList(IntPtr attributeList);

        [DllImport("kernel32.dll", EntryPoint = "CreateProcessW", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool CreateProcess(string applicationName, StringBuilder commandLine, IntPtr processAttributes, IntPtr threadAttributes, bool inheritHandles, uint creationFlags, IntPtr environment, string currentDirectory, ref StartupInfo startupInfo, out ProcessInformation processInformation);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr OpenProcess(uint desiredAccess, bool inheritHandle, int processId);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool TerminateProcess(SafeWaitHandle process, uint exitCode);

        [DllImport("kernel32.dll", EntryPoint = "TerminateProcess", SetLastError = true)]
        private static extern bool TerminateRawProcess(IntPtr process, uint exitCode);

        [DllImport("kernel32.dll", EntryPoint = "WaitForSingleObject", SetLastError = true)]
        private static extern uint WaitForRawObject(IntPtr handle, uint milliseconds);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetExitCodeProcess(SafeWaitHandle process, out uint exitCode);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetProcessTimes(SafeWaitHandle process, out long creation, out long exit, out long kernel, out long user);

        [DllImport("kernel32.dll", EntryPoint = "GetProcessTimes", SetLastError = true)]
        private static extern bool GetProcessTimes(IntPtr process, out long creation, out long exit, out long kernel, out long user);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern uint WaitForSingleObject(SafeWaitHandle handle, uint milliseconds);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern uint WaitForMultipleObjects(uint count, IntPtr[] handles, bool waitAll, uint milliseconds);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr handle);

        [DllImport("kernel32.dll", EntryPoint = "GetEnvironmentStringsW")]
        private static extern IntPtr GetEnvironmentStrings();

        [DllImport("kernel32.dll", EntryPoint = "FreeEnvironmentStringsW")]
        private static extern bool FreeEnvironmentStrings(IntPtr block);

        [DllImport("kernel32.dll")]
        private static extern IntPtr GetCurrentProcess();

        [DllImport("kernel32.dll")]
        private static extern int GetCurrentProcessId();
    }
}
