// ◆ CreateProcess with inheritance disabled (an explicit list of newly created stdio pipes is owed); pins handles and
//   closes each only in Release; decides nothing. No Process.Start shortcut stands in for Create.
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
    //   - ObserveExit: the zero-timeout poll, then the exit-code read.
    // [Constraint] When the check before Create's start-time read fails, the process is Created with a null StartTime
    //   and its handle stays retained, so it remains owned, governed and killable (no identity-read exception).
    // [Constraint] Stop and OwnedPipes stay owed. Their public refusal, Unsupported before any native call, is owed to
    //   the Protocol's Launch and Intervene; here Terminate(Stop) and Create(OwnedPipes) answer Failed with
    //   ERROR_NOT_SUPPORTED and submit nothing.
    // [Constraint] Bounded return is owed: CreateProcess, OpenProcess, GetProcessTimes and TerminateProcess are
    //   synchronous and cannot be cancelled, so a stalled one delays its caller past the cut; only the waits here are
    //   bounded by it.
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
        // [Constraint] Failed with this Win32Error is this host's own failure: a native call failed and Windows set no
        //   error code, so no OS cause is claimed. Zero is never an observed Win32 failure code.
        private const int NoEstablishedCode = 0;
        private const int ErrorInvalidParameter = 87;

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
                EnvironmentSnapshot inherited = ReadEnvironment();
                if (!inherited.Read) return new NativeLaunchOutcome(NativeLaunchStatus.Failed, null, inherited.HasCode ? inherited.Code : NoEstablishedCode);
                environment = Overlaid(inherited.Entries, spec.Environment);
            }
            StringBuilder commandLine = CommandLine(spec.Image, spec.Arguments);
            if (commandLine == null) return new NativeLaunchOutcome(NativeLaunchStatus.Failed, null, ErrorInvalidParameter);
            var startup = new StartupInfo { cb = Marshal.SizeOf(typeof(StartupInfo)) };
            ProcessInformation created;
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
            var handle = new SafeWaitHandle(created.hProcess, true);
            DateTimeOffset? startTime = Ended(cut, cancellation) == CutEnd.None ? StartTimeOf(handle) : null;
            return new NativeLaunchOutcome(NativeLaunchStatus.Created, new PinnedProcess(created.dwProcessId, startTime, handle), 0);
        }

        // [Constraint] A handle opened for this exact pid, bound to the start time read through that same handle; null
        //   when the cut lapsed or the caller withdrew before the open, or the process cannot be opened with the rights
        //   below or its start time read (then nothing stays open).
        // [Constraint] SYNCHRONIZE for the exit poll and wait, PROCESS_QUERY_LIMITED_INFORMATION for the start time and
        //   exit code, PROCESS_TERMINATE for Kill through the retained handle (IProcessHost.Pin's control rights);
        //   nothing else, never inheritable.
        // [Constraint] A lapse or withdrawal found by the check before the start-time read also answers null, after
        //   the opened handle is closed: Pin never issues an unidentified capability.
        public PinnedProcess Pin(int pid, MonotonicCut cut, CancellationToken cancellation)
        {
            if (Ended(cut, cancellation) != CutEnd.None) return null;
            IntPtr opened = OpenProcess(Synchronize | ProcessQueryLimitedInformation | ProcessTerminate, false, pid);
            if (opened == IntPtr.Zero) return null;
            var handle = new SafeWaitHandle(opened, true);
            DateTimeOffset? startTime = Ended(cut, cancellation) == CutEnd.None ? StartTimeOf(handle) : null;
            if (startTime == null)
            {
                handle.Dispose();
                return null;
            }
            return new PinnedProcess(pid, startTime, handle);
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

        // [Constraint] One wait on the process object and, when the token can be cancelled, its wait handle; both are
        //   referenced for the wait's duration so neither closes under it.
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
        //   (names starting with '=', such as the per-drive =X: directories, which the managed API omits). A failed
        //   read carries the Win32 error only when Windows set one; otherwise HasCode is false and no cause is claimed.
        private static EnvironmentSnapshot ReadEnvironment()
        {
            IntPtr block = GetEnvironmentStrings();
            if (block == IntPtr.Zero)
            {
                int code = Marshal.GetLastWin32Error();
                return new EnvironmentSnapshot(false, code != 0, code, null);
            }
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
            return new EnvironmentSnapshot(true, false, 0, entries);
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

        // [Constraint] The read's result: Read with its entries, or not Read with an error code only when one was set.
        private struct EnvironmentSnapshot
        {
            internal EnvironmentSnapshot(bool read, bool hasCode, int code, List<KeyValuePair<string, string>> entries)
            {
                Read = read;
                HasCode = hasCode;
                Code = code;
                Entries = entries;
            }

            internal bool Read { get; }
            internal bool HasCode { get; }
            internal int Code { get; }
            internal List<KeyValuePair<string, string>> Entries { get; }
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

        [DllImport("kernel32.dll", EntryPoint = "CreateProcessW", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool CreateProcess(string applicationName, StringBuilder commandLine, IntPtr processAttributes, IntPtr threadAttributes, bool inheritHandles, uint creationFlags, IntPtr environment, string currentDirectory, ref StartupInfo startupInfo, out ProcessInformation processInformation);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr OpenProcess(uint desiredAccess, bool inheritHandle, int processId);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool TerminateProcess(SafeWaitHandle process, uint exitCode);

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

        [DllImport("kernel32.dll", EntryPoint = "GetEnvironmentStringsW", SetLastError = true)]
        private static extern IntPtr GetEnvironmentStrings();

        [DllImport("kernel32.dll", EntryPoint = "FreeEnvironmentStringsW")]
        private static extern bool FreeEnvironmentStrings(IntPtr block);

        [DllImport("kernel32.dll")]
        private static extern IntPtr GetCurrentProcess();

        [DllImport("kernel32.dll")]
        private static extern int GetCurrentProcessId();
    }
}
