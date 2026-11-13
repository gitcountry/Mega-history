//◆ Scope: Creates contained processes and pins native identities through handle release.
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
    //◆ Invariant:    Synchronous Windows calls can return after the original cut. A cut bounds waiting and further
    //◆               submission, and does not detach native custody.
    //◆ Invariant:    Pin and Self use UTC creation FILETIME at 100 ns resolution. PID alone is insufficient.
    internal sealed class NativeProcessHost : IProcessHost
    {
        private const uint KillExitCode = 137;
        private const uint Synchronize = 0x00100000;
        private const uint ProcessQueryLimitedInformation = 0x1000;
        private const uint ProcessTerminate = 0x0001;
        private const uint ProcessSetInformation = 0x0200;
        private const uint IdlePriorityClass = 0x0040;
        private const uint BelowNormalPriorityClass = 0x4000;
        private const uint NormalPriorityClass = 0x0020;
        private const uint CreateUnicodeEnvironment = 0x00000400;
        private const uint DetachedProcess = 0x00000008;
        private const uint WaitObject0 = 0;
        private const uint WaitTimeout = 0x102;
        private const uint WaitFailed = 0xFFFFFFFF;
        private const uint LongestWait = 0xFFFFFFFE;
        private const int ErrorInvalidHandle = 6;
        private const int ErrorNotSupported = 50;
        //◆ Invariant:    Zero Win32Error records an unestablished cause for Failed, never a native success.
        private const int NoEstablishedCode = 0;
        private const int ErrorInvalidParameter = 87;
        private const int ErrorMoreData = 234;
        //◆ Invariant:    Disabled stdio uses bInheritHandles=false and STARTF_USESTDHANDLES with three null handles.
        //◆               Console attachment and Job assignment still follow the creation flags.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Set STARTF_USESTDHANDLES even with inheritance disabled.
        //◇   Because:    Without it, Windows can supply the parent console process’s standard handles.
        private const int UseStdHandles = 0x00000100;
        private const uint ExtendedStartupInfoPresent = 0x00080000;
        private const uint KillOnJobClose = 0x00002000;
        private const int JobBasicAccounting = 1;
        private const int JobBasicProcessIdList = 3;
        private const int JobExtendedLimits = 9;
        private const int ProcThreadAttributeJobList = 0x0002000D;
        private static readonly TimeSpan EmptinessPoll = TimeSpan.FromMilliseconds(10);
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
            if (string.IsNullOrEmpty(spec.Image) || spec.Arguments.IsDefault || !ValidEnvironment(spec.Environment) || !KnownConsole(spec.Console)) return new NativeLaunchOutcome(NativeLaunchStatus.Failed, null, ErrorInvalidParameter);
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
                    started = CreateProcess(spec.Image, commandLine, IntPtr.Zero, IntPtr.Zero, false, ConsoleFlags(spec.Console) | (environment == null ? 0 : CreateUnicodeEnvironment), block, null, ref startup, out created);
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
                if (issued == null && (handle != null || created.hProcess != IntPtr.Zero))
                {
                    keeper.Handle = handle;
                    keeper.Raw = handle == null ? created.hProcess : IntPtr.Zero;
                    Volatile.Write(ref keeper.State, KeptFilled);
                }
                else Volatile.Write(ref keeper.State, KeptVacant);
            }
        }

        //◆ Invariant:    An unissued creation keeps its exact wrapped or raw handle until SettleUnissued. The caller’s
        //◆               course decides whether to kill it or release the independent pin.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Keep the injection seam internal.
        //◇   Because:    A real process can exercise settlement without simulating the allocation failure itself.
        internal void KeepUnissued(SafeWaitHandle handle, IntPtr rawProcess)
        {
            KeepUnissued(handle, rawProcess, null);
        }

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

        //◆ Invariant:    Reserve the keeper before submitting creation. The post-effect fault transfer needs no
        //◆               allocation or lock.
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

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     After reading the Job empty, wait on the root’s retained handle under the remaining cut.
        //◇   Because:    An empty accounting reading can precede the root’s signal, and killing a dying root can be
        //◇               refused.
        private bool KeptEnded(KeptProcess process, MonotonicCut cut, CancellationToken cancellation)
        {
            if (process.Job == null) return KilledAndExited(process.Handle, process.Raw, cut, cancellation);
            if (TerminateContainment(new ContainmentJob(process.Job), cut, cancellation).Status != ContainmentEndStatus.Empty) return false;
            if (Ended(cut, cancellation) != CutEnd.None) return false;
            TimeSpan remaining = cut.Remaining(_time.GetElapsedTime(cut.EntryTimestamp));
            return SignalledWithinCut(process.Handle, process.Raw, remaining, cut, cancellation);
        }

        //◆ Invariant:    Wait for the retained handle’s signal after an accepted kill. If the request is refused, poll
        //◆               once because the process may already have ended. Both checks use the original cut.
        private bool KilledAndExited(SafeWaitHandle handle, IntPtr rawProcess, MonotonicCut cut, CancellationToken cancellation)
        {
            if (Ended(cut, cancellation) != CutEnd.None) return false;
            bool killed = handle != null ? TerminateProcess(handle, KillExitCode) : TerminateRawProcess(rawProcess, KillExitCode);
            if (Ended(cut, cancellation) != CutEnd.None) return false;
            TimeSpan remaining = killed ? cut.Remaining(_time.GetElapsedTime(cut.EntryTimestamp)) : TimeSpan.Zero;
            return SignalledWithinCut(handle, rawProcess, remaining, cut, cancellation);
        }

        private bool SignalledWithinCut(SafeWaitHandle handle, IntPtr rawProcess, TimeSpan remaining,
            MonotonicCut cut, CancellationToken cancellation)
        {
            return WaitForExit(handle, remaining, cancellation, rawProcess) == WaitObject0
                && Ended(cut, cancellation) == CutEnd.None;
        }

        //◆ Invariant:    After removing a settled keeper, close its process handle and any Job handle without throwing.
        private void Drop(KeptProcess process)
        {
            lock (_keptGate)
            {
                if (!_kept.Remove(process)) return;
            }
            if (process.Handle != null) process.Handle.Dispose();
            else CloseHandle(process.Raw);
            if (process.Job != null) process.Job.Dispose();
        }

        private enum KeptClaim { Unclaimed, Released, Stopping }

        //◆ Invariant:    The keeper is registered empty, then filled with exact raw or wrapped handles or vacated.
        //◆               Publish State last with Volatile.Write, and read it with Volatile.Read. Plain stores keep the
        //◆               fault transfer allocation-free.
        private sealed class KeptProcess
        {
            internal SafeWaitHandle Handle;
            internal IntPtr Raw;
            internal SafeWaitHandle Job;
            internal int State;
            internal KeptClaim Claim;
        }

        //◆ Invariant:    The handle stays temporary until the pin answer exists. On lapse, withdrawal or fault before
        //◆               issue, close it without killing, including the raw handle if a wrapper was never made.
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

        public NativeSelf ObserveSelf()
        {
            int pid = GetCurrentProcessId();
            long creation, exit, kernel, user;
            if (!GetProcessTimes(GetCurrentProcess(), out creation, out exit, out kernel, out user)) return new NativeSelf(NativeSelfStatus.Unavailable, pid, default(DateTimeOffset), Marshal.GetLastWin32Error());
            return new NativeSelf(NativeSelfStatus.Observed, pid, StartTimeFrom(creation), 0);
        }

        //◆ Invariant:    The unnamed, non-inheritable Job uses kill-on-close and no breakaway. Supply it in the
        //◆               creation Job-list attribute, available from Windows 10 / Server 2016. Until issuance, close it
        //◆               if no root was created. If a fault leaves a root, keep its exact handle and Job for
        //◆               SettleUnissued. The blittable out structure is pinned, so the root handle is visible even if
        //◆               later setup cleanup fails.
        public NativeContainedLaunch CreateContained(NativeLaunchSpec spec, MonotonicCut cut, CancellationToken cancellation)
        {
            NativeContainedLaunch stopped = ContainedNotSubmitted(Ended(cut, cancellation));
            if (stopped != null) return stopped;
            if (spec.Stdio != StdioInheritance.Disabled) return ContainedFailed(ErrorNotSupported);
            if (string.IsNullOrEmpty(spec.Image) || spec.Arguments.IsDefault || !ValidEnvironment(spec.Environment) || !KnownConsole(spec.Console)) return ContainedFailed(ErrorInvalidParameter);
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
                bool started = StartInJob(job, spec.Image, commandLine, environment, ConsoleFlags(spec.Console), cut, cancellation, out created, out error, out beforeCreation);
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

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Skip reopening a listed PID already held by this observation.
        //◇   Because:    The open pin keeps that PID from reuse and already establishes identity.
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

        //◆ Invariant:    A refused TerminateJobObject takes no accounting reading. After each native return, elapsed
        //◆               time precedes cancellation. A late zero-active reading survives as Last, without establishing
        //◆               Empty.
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
            NormalizeJobMemberPriority(containment, cut, cancellation);
            if (Ended(cut, cancellation) != CutEnd.None) return false;
            return TerminateJobObject(containment.Handle, KillExitCode);
        }

        //◆ Invariant: Normalize only low-priority members verified against this owned Job through the same handle.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Normalize at retirement with temporary handles.
        //◇   Because:    Low-priority renderers can delay exit under contention. Preserve scheduling during live work.
        private void NormalizeJobMemberPriority(ContainmentJob containment, MonotonicCut cut, CancellationToken cancellation)
        {
            int[] members = ProcessIds(containment.Handle, cut, cancellation, out _, out CutEnd end);
            if (members == null || end != CutEnd.None) return;
            foreach (int pid in members)
            {
                if (Ended(cut, cancellation) != CutEnd.None) return;
                IntPtr raw = OpenProcess(ProcessQueryLimitedInformation | ProcessSetInformation, false, pid);
                if (raw == IntPtr.Zero) continue;
                using (var process = new SafeWaitHandle(raw, true))
                {
                    if (!IsProcessInJob(process, containment.Handle, out bool member) || !member) continue;
                    uint priority = GetPriorityClass(process);
                    if (priority != IdlePriorityClass && priority != BelowNormalPriorityClass) continue;
                    if (Ended(cut, cancellation) != CutEnd.None) return;
                    SetPriorityClass(process, NormalPriorityClass);
                }
            }
        }

        public void ReleaseContainment(ContainmentJob containment)
        {
            containment.Handle.Dispose();
        }

        //◆ Invariant:    Keep the Job handle referenced until CreateProcess returns. Check the original cut again after
        //◆               attribute setup and before submission, then free setup on every path.
        private bool StartInJob(SafeWaitHandle job, string image, StringBuilder commandLine, string environment, uint consoleFlags, MonotonicCut cut, CancellationToken cancellation, out ProcessInformation created, out int error, out CutEnd beforeCreation)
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
                bool started = CreateProcessInJob(image, commandLine, IntPtr.Zero, IntPtr.Zero, false, ExtendedStartupInfoPresent | consoleFlags | (environment == null ? 0 : CreateUnicodeEnvironment), block, null, ref startup, out created);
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

        private static uint ConsoleFlags(ConsoleAttachment console)
        {
            return console == ConsoleAttachment.Detached ? DetachedProcess : 0;
        }

        private static bool KnownConsole(ConsoleAttachment console)
        {
            return console == ConsoleAttachment.Ordinary || console == ConsoleAttachment.Detached;
        }

        private enum MemberRead { Pinned, Gone, Outside, Unestablished, Stopped }

        //◆ Invariant:    Check the original cut before each native step. PinMember checks membership and start time
        //◆               through one handle. ERROR_INVALID_PARAMETER on open means Gone. Anything not issued closes
        //◆               here, including a raw handle if allocation failed.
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

        //◆ Invariant:    A listing starts with room for one PID and makes at most eight queries, sizing each retry from
        //◆               the previous assigned count. Recheck the original cut before a retry. A stopped or failed
        //◆               listing returns no partial PID array.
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

        //◆ Invariant:    Pause no longer than the poll interval or remaining cut, with early withdrawal. Recheck the
        //◆               original clock before a later accounting decision.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Wait on an idle event rather than the Job.
        //◇   Because:    The Job’s signal belongs to its time limit and can turn a pause into a busy loop.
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

        //◆ Invariant:    Keep each wrapped process, idle event or cancellation handle referenced through the wait.
        //◆               For an unwrapped process the settlement turn keeps its keeper alive through this call.
        private static uint WaitForExit(SafeWaitHandle process, TimeSpan remaining, CancellationToken cancellation,
            IntPtr rawProcess = default(IntPtr))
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
                if (process != null)
                {
                    process.DangerousAddRef(ref processHeld);
                    rawProcess = process.DangerousGetHandle();
                }
                if (withdrawal != null) withdrawal.DangerousAddRef(ref withdrawalHeld);
                IntPtr[] handles = withdrawalHeld ? new[] { rawProcess, withdrawal.DangerousGetHandle() } : new[] { rawProcess };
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

        //◆ Invariant:    Build argument zero from the quoted image. Quote other arguments for exact CommandLineToArgvW
        //◆               and C runtime round-trip. Null or embedded NUL cannot be passed.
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

        //◆ Invariant:    An empty overlay uses the parent environment unchanged without reading the native block.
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

        //◆ Invariant:    Read the native environment block to retain hidden per-drive entries that managed enumeration
        //◆               omits.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Report an unestablished cause for failed GetEnvironmentStringsW.
        //◇   Because:    It does not provide a last-error value and .NET Framework can leave a previous error in place.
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

        //◆ Invariant:    Write an ordinal case-insensitive NAME=value block with NUL after each entry and a final NUL.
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

        [DllImport("kernel32.dll", EntryPoint = "CreateJobObjectW", SetLastError = true)]
        private static extern SafeWaitHandle CreateJobObject(IntPtr securityAttributes, IntPtr name);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetInformationJobObject(SafeWaitHandle job, int informationClass, ref ExtendedLimitInformation information, uint length);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool QueryInformationJobObject(SafeWaitHandle job, int informationClass, ref BasicAccountingInformation information, uint length, IntPtr returned);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool QueryInformationJobObject(SafeWaitHandle job, int informationClass, IntPtr information, uint length, IntPtr returned);

        [DllImport("kernel32.dll")]
        private static extern uint GetPriorityClass(SafeWaitHandle process);

        [DllImport("kernel32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetPriorityClass(SafeWaitHandle process, uint priority);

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
