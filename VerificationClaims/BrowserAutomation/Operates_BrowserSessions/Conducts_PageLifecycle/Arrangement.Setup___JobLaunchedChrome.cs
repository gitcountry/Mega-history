//◆ Scope: Own a pinned suspended Chrome root in a kill-on-close Job with no inherited handles.
using System;
using System.Collections.Immutable;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    //◆ Precondition: Use pinned Chrome for Testing 149.0.7827.55 and verify its exact hash before use.
    internal static class PinnedChrome
    {
        internal const string Image = @"C:\MegaTools\ms-playwright\chromium-1228\chrome-win64\chrome.exe";
        internal const string Sha256 = "b798f9e53a98d29eb7f36f8c409f905d3184780a04d2bcb56989067194784bd1";

        internal static string ActualSha256()
        {
            using (var sha = new SHA256Managed())
            using (FileStream image = File.OpenRead(Image))
            {
                byte[] hash = sha.ComputeHash(image);
                var text = new StringBuilder(hash.Length * 2);
                foreach (byte b in hash) text.Append(b.ToString("x2"));
                return text.ToString();
            }
        }

        //◆ Invariant:    Profiles use an owned directory beneath the acceptance process’s TEMP.
        internal static string ProfileRoot()
        {
            string root = Path.Combine(Path.GetTempPath(), "mega-chrome-profiles");
            Directory.CreateDirectory(root);
            return root;
        }
    }

    //◆ Scope:
    //◆   Covers:     Real Chrome tree containment and a retained exact driver pin. Launch suspended, contain before
    //◆               resume, and establish creation from the held handle. Register and release perform real handle
    //◆               observations.
    //◆   Excludes:   Shipping B1 registry, acquisition slot or admission. This arrangement holds one scope and pin,
    //◆               refuses busy registration, and observes only the launched root with Partial member coverage.
    internal sealed class JobLaunchedChrome : IOwnedProcessControl, IDisposable
    {
        private readonly object _gate = new object();
        private IntPtr _job;
        private IntPtr _process;
        private IntPtr _driverPin;
        private ProcessRef _driver;
        private ProcessRef _root;
        private int _launches;
        private int _observations;
        private int _registrations;
        private int _registrationAsked;
        private int _releases;
        private ProcessContainment? _containment;

        internal int Launches { get { lock (_gate) return _launches; } }
        internal int Observations { get { lock (_gate) return _observations; } }
        //◆ Invariant:    Count admitted identities separately from pins returned after observed exit, to distinguish
        //◆               unregistered from unjoined.
        internal int Registrations { get { lock (_gate) return _registrations; } }
        internal int Releases { get { lock (_gate) return _releases; } }
        internal bool DriverPinHeld { get { lock (_gate) return _driverPin != IntPtr.Zero; } }
        internal ProcessRef Driver { get { lock (_gate) return _driver; } }

        //◆ BoundInference:
        //◆   From:       Pin drop without termination
        //◆   Warrants:   Later ReleaseExited answers NoPin because the fixture cleared its pin. A false wasSignalled
        //◆               records no observed exit signal.
        //◆   LeavesOpen: Whether the driver was alive at the drop; the wait flag also covers failures.
        internal bool DropDriverPinWithoutTerminating(out bool wasSignalled)
        {
            wasSignalled = false;
            lock (_gate)
            {
                if (_driverPin == IntPtr.Zero) return false;
                wasSignalled = Signalled(_driverPin);
                CloseHandle(_driverPin);
                _driverPin = IntPtr.Zero;
                _driver = null;
                return true;
            }
        }
        internal ProcessContainment? Containment { get { lock (_gate) return _containment; } }

        //◆ Invariant:    Script only the scope-closed registration refusal. The provider’s authentication still runs.
        internal bool RefusesDriverRegistration { get; set; }
        //◆ BoundInference:
        //◆   From:       RegistrationAsked
        //◆   Warrants:   The PID passed to Register.
        //◆   LeavesOpen: Process identity, birth and adoption.
        internal int RegistrationAsked { get { lock (_gate) return _registrationAsked; } }

        //◆ Invariant:    Starting at SlowFrom, wait outside the gate so a case can detect a caller waiting on
        //◆               observation.
        internal int SlowFrom { get; set; } = int.MaxValue;
        internal TimeSpan SlowObservation { get; set; }
        internal ProcessRef Root { get { lock (_gate) return _root; } }

        public LaunchResult Launch(LaunchRequest request, CancellationToken cancellation)
        {
            lock (_gate)
            {
                _launches++;
                _containment = request.Containment;
                if (_job != IntPtr.Zero) return new LaunchResult(LaunchStatus.Refused, null, 0, OwnedRefusal.AcquisitionBusy);
                _job = CreateJobObject(IntPtr.Zero, null);
                if (_job == IntPtr.Zero) return new LaunchResult(LaunchStatus.Failed, null, Marshal.GetLastWin32Error(), OwnedRefusal.None);
                var limits = new JOBOBJECT_EXTENDED_LIMIT_INFORMATION();
                limits.BasicLimitInformation.LimitFlags = KillOnJobClose;
                if (!SetInformationJobObject(_job, ExtendedLimitInformation, ref limits, Marshal.SizeOf(typeof(JOBOBJECT_EXTENDED_LIMIT_INFORMATION)))) return new LaunchResult(LaunchStatus.Failed, null, Marshal.GetLastWin32Error(), OwnedRefusal.None);
                var startup = new STARTUPINFO();
                startup.cb = Marshal.SizeOf(typeof(STARTUPINFO));
                PROCESS_INFORMATION created;
                var command = new StringBuilder(CommandLine(request.Image, request.Arguments));
                if (!CreateProcess(request.Image, command, IntPtr.Zero, IntPtr.Zero, false, CreateSuspended | CreateNoWindow, IntPtr.Zero, null, ref startup, out created)) return new LaunchResult(LaunchStatus.Failed, null, Marshal.GetLastWin32Error(), OwnedRefusal.None);
                _process = created.hProcess;
                if (!AssignProcessToJobObject(_job, created.hProcess))
                {
                    int error = Marshal.GetLastWin32Error();
                    TerminateProcess(created.hProcess, 1);
                    CloseHandle(created.hThread);
                    return new LaunchResult(LaunchStatus.Failed, null, error, OwnedRefusal.None);
                }
                ResumeThread(created.hThread);
                CloseHandle(created.hThread);
                long creation, exit, kernel, user;
                if (!GetProcessTimes(created.hProcess, out creation, out exit, out kernel, out user)) return new LaunchResult(LaunchStatus.Unknown, null, 0, OwnedRefusal.None);
                _root = new ProcessRef(created.dwProcessId, DateTimeOffset.FromFileTime(creation), request.Scope);
                return new LaunchResult(LaunchStatus.Launched, _root, 0, OwnedRefusal.None);
            }
        }

        //◆ Invariant:    Terminate this Job and observe its root exit through the retained handle. A driver pin is
        //◆               returned only after observed signal; otherwise keep it Owed. Unlike shipping cleanup, this
        //◆               arrangement waits for SDK disposal instead of terminating the driver.
        public RetireOwnedResult Retire(RetireOwnedRequest request, CancellationToken cancellation)
        {
            lock (_gate)
            {
                bool rootExited = true;
                if (_job != IntPtr.Zero)
                {
                    if (!TerminateJobObject(_job, 1)) throw new Win32Exception(Marshal.GetLastWin32Error());
                    rootExited = WaitForSingleObject(_process, ExitWaitMilliseconds) == 0;
                }
                ProcessRef driverOwed = null;
                if (_driverPin != IntPtr.Zero)
                {
                    if (WaitForSingleObject(_driverPin, DriverExitWaitMilliseconds) == 0)
                    {
                        CloseHandle(_driverPin);
                        _driverPin = IntPtr.Zero;
                        _driver = null;
                        _releases++;
                    }
                    else driverOwed = _driver;
                }
                if (rootExited && driverOwed == null) return new RetireOwnedResult(RetireOwnedStatus.Retired, ImmutableArray<ProcessRef>.Empty);
                if (rootExited) return new RetireOwnedResult(RetireOwnedStatus.Owed, ImmutableArray.Create(driverOwed));
                if (driverOwed == null) return new RetireOwnedResult(RetireOwnedStatus.Owed, ImmutableArray.Create(_root));
                return new RetireOwnedResult(RetireOwnedStatus.Owed, ImmutableArray.Create(_root, driverOwed));
            }
        }

        internal void KillRoot()
        {
            lock (_gate)
            {
                if (_process == IntPtr.Zero) throw new InvalidOperationException("nothing launched");
                if (!TerminateProcess(_process, 9)) throw new Win32Exception(Marshal.GetLastWin32Error());
                WaitForSingleObject(_process, ExitWaitMilliseconds);
            }
        }

        internal bool RootExited
        {
            get { lock (_gate) return _process != IntPtr.Zero && WaitForSingleObject(_process, 0) == 0; }
        }

        //◆ Duty:
        //◆   Actor:      Arrangement
        //◆   Do:         Open a temporary terminate-capable handle for the registered identity, revalidate exact birth,
        //◆               then observe exit through the retained pin. Keep that pin for ordinary Retire.
        //◆ Scope:
        //◆   Covers:     Mechanical exact-process stop.
        //◆   Excludes:   Shipping B1 registry, cleanup budget, Job or scope closure.
        internal bool KillDriver()
        {
            int pid;
            DateTimeOffset registered;
            IntPtr pin;
            lock (_gate)
            {
                if (_driverPin == IntPtr.Zero || _driver == null) throw new InvalidOperationException("no driver pin is held");
                pin = _driverPin;
                pid = _driver.Pid;
                registered = _driver.StartTime;
            }
            IntPtr terminable = OpenProcess(ProcessTerminate | Synchronize | QueryLimitedInformation, false, pid);
            if (terminable == IntPtr.Zero) return false;
            try
            {
                long creation, exit, kernel, user;
                if (!GetProcessTimes(terminable, out creation, out exit, out kernel, out user)) return false;
                var observed = new DateTimeOffset(DateTime.FromFileTimeUtc(creation), TimeSpan.Zero);
                if (observed.UtcTicks != registered.UtcTicks) return false;
                if (!TerminateProcess(terminable, 9)) return false;
            }
            finally
            {
                CloseHandle(terminable);
            }
            return WaitForSingleObject(pin, DriverExitWaitMilliseconds) == 0;
        }

        //◆ Duty:
        //◆   Actor:      Arrangement
        //◆   Do:         Suspend, or resume, every thread of the registered driver through a temporary exact handle
        //◆               whose birth is revalidated first. The driver then answers no SDK call until it is resumed.
        //◆ Scope:
        //◆   Covers:     A held SDK call, as a stimulus. A case resumes what it suspends.
        //◆   Excludes:   The Chrome tree, which the Job holds and this leaves running.
        internal bool SuspendDriver() { return SwitchDriver(true); }

        internal bool ResumeDriver() { return SwitchDriver(false); }

        private bool SwitchDriver(bool suspend)
        {
            int pid;
            DateTimeOffset registered;
            lock (_gate)
            {
                if (_driverPin == IntPtr.Zero || _driver == null) throw new InvalidOperationException("no driver pin is held");
                pid = _driver.Pid;
                registered = _driver.StartTime;
            }
            IntPtr switchable = OpenProcess(ProcessSuspendResume | QueryLimitedInformation, false, pid);
            if (switchable == IntPtr.Zero) return false;
            try
            {
                long creation, exit, kernel, user;
                if (!GetProcessTimes(switchable, out creation, out exit, out kernel, out user)) return false;
                var observed = new DateTimeOffset(DateTime.FromFileTimeUtc(creation), TimeSpan.Zero);
                if (observed.UtcTicks != registered.UtcTicks) return false;
                return (suspend ? NtSuspendProcess(switchable) : NtResumeProcess(switchable)) == 0;
            }
            finally
            {
                CloseHandle(switchable);
            }
        }

        internal int ActiveProcesses()
        {
            lock (_gate)
            {
                if (_job == IntPtr.Zero) return 0;
                JOBOBJECT_BASIC_ACCOUNTING_INFORMATION accounting;
                if (!QueryInformationJobObject(_job, BasicAccountingInformation, out accounting, Marshal.SizeOf(typeof(JOBOBJECT_BASIC_ACCOUNTING_INFORMATION)), IntPtr.Zero)) throw new Win32Exception(Marshal.GetLastWin32Error());
                return (int)accounting.ActiveProcesses;
            }
        }

        //◆ Scope:        Diagnostic Job snapshot for branch w/cast-trace-1115: process totals and ids.
        internal string ProcessSnapshot()
        {
            lock (_gate)
            {
                if (_job == IntPtr.Zero) return "no-job";
                JOBOBJECT_BASIC_ACCOUNTING_INFORMATION accounting;
                if (!QueryInformationJobObject(_job, BasicAccountingInformation, out accounting, Marshal.SizeOf(typeof(JOBOBJECT_BASIC_ACCOUNTING_INFORMATION)), IntPtr.Zero)) return "accounting-failed";
                const int slots = 256;
                int size = 8 + slots * IntPtr.Size;
                IntPtr buffer = Marshal.AllocHGlobal(size);
                try
                {
                    var ids = new StringBuilder();
                    if (QueryInformationJobObject(_job, BasicProcessIdList, buffer, size, IntPtr.Zero))
                    {
                        int listed = Marshal.ReadInt32(buffer, 4);
                        for (int at = 0; at < listed && at < slots; at++)
                        {
                            if (at > 0) ids.Append(',');
                            ids.Append(Marshal.ReadIntPtr(buffer, 8 + at * IntPtr.Size).ToInt64().ToString(System.Globalization.CultureInfo.InvariantCulture));
                        }
                    }
                    else ids.Append("list-failed");
                    return "total=" + accounting.TotalProcesses.ToString(System.Globalization.CultureInfo.InvariantCulture)
                        + " active=" + accounting.ActiveProcesses.ToString(System.Globalization.CultureInfo.InvariantCulture)
                        + " pids=" + ids.ToString();
                }
                finally
                {
                    Marshal.FreeHGlobal(buffer);
                }
            }
        }

        internal static string ProcessDetails(string snapshot)
        {
            int at = snapshot == null ? -1 : snapshot.IndexOf("pids=", StringComparison.Ordinal);
            if (at < 0) return "no-pids";
            var details = new StringBuilder();
            foreach (string each in snapshot.Substring(at + 5).Split(','))
            {
                int pid;
                if (!int.TryParse(each, out pid)) continue;
                if (details.Length > 0) details.Append(' ');
                details.Append(pid.ToString(System.Globalization.CultureInfo.InvariantCulture));
                IntPtr handle = OpenProcess(QueryLimitedInformation, false, pid);
                if (handle == IntPtr.Zero) { details.Append(":gone"); continue; }
                try
                {
                    long creation, exit, kernel, user;
                    if (GetProcessTimes(handle, out creation, out exit, out kernel, out user)) details.Append(":c").Append(creation.ToString(System.Globalization.CultureInfo.InvariantCulture));
                    const int length = 65536;
                    IntPtr buffer = Marshal.AllocHGlobal(length);
                    try
                    {
                        int returned;
                        if (NtQueryInformationProcess(handle, ProcessCommandLineInformation, buffer, length, out returned) == 0)
                        {
                            int bytes = Marshal.ReadInt16(buffer) & 0xffff;
                            IntPtr text = Marshal.ReadIntPtr(buffer, IntPtr.Size);
                            string line = Marshal.PtrToStringUni(text, bytes / 2);
                            details.Append(":").Append(Flag(line, "--type=") ?? "browser");
                            string sub = Flag(line, "--utility-sub-type=");
                            if (sub != null) details.Append("/").Append(sub);
                            string client = Flag(line, "--renderer-client-id=");
                            if (client != null) details.Append("/client").Append(client);
                        }
                        else details.Append(":cmdline-failed");
                    }
                    finally { Marshal.FreeHGlobal(buffer); }
                }
                finally { CloseHandle(handle); }
            }
            return details.ToString();
        }

        private static string Flag(string line, string name)
        {
            int at = line.IndexOf(name, StringComparison.Ordinal);
            if (at < 0) return null;
            int end = line.IndexOf(' ', at);
            string value = end < 0 ? line.Substring(at + name.Length) : line.Substring(at + name.Length, end - at - name.Length);
            return value.Trim('"');
        }

        private const int ProcessCommandLineInformation = 60;
        [DllImport("ntdll.dll")] private static extern int NtQueryInformationProcess(IntPtr process, int infoClass, IntPtr info, int length, out int returned);

        private const int BasicProcessIdList = 3;
        [DllImport("kernel32.dll", SetLastError = true, EntryPoint = "QueryInformationJobObject")] private static extern bool QueryInformationJobObject(IntPtr job, int infoClass, IntPtr info, int length, IntPtr returnLength);

        //◆ Invariant:    Dispose’s kill-on-close is a safety net, not a successful test join. Closing an unreleased
        //◆               driver pin does not stop the SDK driver.
        public void Dispose()
        {
            lock (_gate)
            {
                if (_job != IntPtr.Zero) CloseHandle(_job);
                if (_process != IntPtr.Zero) CloseHandle(_process);
                if (_driverPin != IntPtr.Zero) CloseHandle(_driverPin);
                _job = IntPtr.Zero;
                _process = IntPtr.Zero;
                _driverPin = IntPtr.Zero;
                _driver = null;
            }
        }

        public ContainedMembersResult ObserveContainedMembers(OwnedScope scope, MonotonicCut cut, CancellationToken cancellation)
        {
            int ordinal;
            lock (_gate) ordinal = ++_observations;
            if (ordinal >= SlowFrom) Thread.Sleep(SlowObservation);
            lock (_gate)
            {
                if (_job == IntPtr.Zero) return new ContainedMembersResult(ContainedMembersStatus.NoContainment, ImmutableArray<ProcessRef>.Empty, ContainedMembersCoverage.Unknown, 0, OwnedRefusal.None, null);
                return new ContainedMembersResult(ContainedMembersStatus.Observed, ImmutableArray.Create(_root), ContainedMembersCoverage.Partial, 0, OwnedRefusal.None, null);
            }
        }

        //◆ Invariant:    Admit only the announced identity whose held handle exactly matches expected birth. Mismatch
        //◆               is AlreadyExited; unavailable handle or birth is Unavailable. No search. Refuse another
        //◆               registration while the pin is held.
        public RegisterResult Register(RegisterRequest request, CancellationToken cancellation)
        {
            if (request == null || request.Scope == null || string.IsNullOrEmpty(request.Scope.ScopeId) || request.Pid <= 0
                || request.ExpectedStartTime.UtcTicks < FileTimeEpochTicks) return new RegisterResult(RegisterStatus.Refused, null, OwnedRefusal.Invalid);
            lock (_gate) _registrationAsked = request.Pid;
            if (RefusesDriverRegistration) return new RegisterResult(RegisterStatus.Refused, null, OwnedRefusal.RetiredScope);
            CutEnd before = request.Cut.End(TimeProvider.System.GetElapsedTime(request.Cut.EntryTimestamp), cancellation.IsCancellationRequested);
            if (before != CutEnd.None) return new RegisterResult(before == CutEnd.Expired ? RegisterStatus.Expired : RegisterStatus.Cancelled, null, OwnedRefusal.None);
            lock (_gate)
            {
                if (_driverPin != IntPtr.Zero) return new RegisterResult(RegisterStatus.Refused, null, OwnedRefusal.AcquisitionBusy);
            }
            IntPtr pin = OpenProcess(Synchronize | QueryLimitedInformation, false, request.Pid);
            if (pin == IntPtr.Zero) return new RegisterResult(RegisterStatus.Unavailable, null, OwnedRefusal.None);
            long creation, exit, kernel, user;
            if (!GetProcessTimes(pin, out creation, out exit, out kernel, out user))
            {
                CloseHandle(pin);
                return new RegisterResult(RegisterStatus.Unavailable, null, OwnedRefusal.None);
            }
            var observed = new DateTimeOffset(DateTime.FromFileTimeUtc(creation), TimeSpan.Zero);
            if (observed.UtcTicks != request.ExpectedStartTime.UtcTicks)
            {
                CloseHandle(pin);
                return new RegisterResult(RegisterStatus.AlreadyExited, null, OwnedRefusal.None);
            }
            if (request.Pid == GetCurrentProcessId())
            {
                CloseHandle(pin);
                return new RegisterResult(RegisterStatus.Refused, null, OwnedRefusal.Invalid);
            }
            if (Signalled(pin))
            {
                CloseHandle(pin);
                return new RegisterResult(RegisterStatus.AlreadyExited, null, OwnedRefusal.None);
            }
            var adopted = new ProcessRef(request.Pid, observed, request.Scope);
            lock (_gate)
            {
                if (_driverPin != IntPtr.Zero)
                {
                    CloseHandle(pin);
                    return new RegisterResult(RegisterStatus.Refused, null, OwnedRefusal.AcquisitionBusy);
                }
                _driverPin = pin;
                _driver = adopted;
                _registrations++;
            }
            return new RegisterResult(RegisterStatus.Registered, adopted, OwnedRefusal.None);
        }

        public InterveneResult Intervene(InterveneRequest request, CancellationToken cancellation)
        {
            throw new NotSupportedException("the provider never intervenes on a process");
        }

        //◆ Invariant:    Poll the retained pin once under the supplied cut and token, elapsed first. NoPin establishes
        //◆               only that no matching pin is held. Without a signal the pin stays Owed.
        public ExitPinRelease ReleaseExited(ProcessRef process, MonotonicCut cut, CancellationToken cancellation)
        {
            CutEnd before = cut.End(TimeProvider.System.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
            if (before != CutEnd.None) return before == CutEnd.Expired ? ExitPinRelease.Expired : ExitPinRelease.Cancelled;
            IntPtr pin;
            lock (_gate)
            {
                if (process == null || _driverPin == IntPtr.Zero || _driver == null
                    || process.Pid != _driver.Pid || process.StartTime.UtcTicks != _driver.StartTime.UtcTicks) return ExitPinRelease.NoPin;
                pin = _driverPin;
            }
            if (!Signalled(pin)) return ExitPinRelease.Owed;
            lock (_gate)
            {
                if (_driverPin == pin)
                {
                    CloseHandle(_driverPin);
                    _driverPin = IntPtr.Zero;
                    _driver = null;
                    _releases++;
                }
            }
            return ExitPinRelease.Released;
        }

        private static bool Signalled(IntPtr handle)
        {
            return WaitForSingleObject(handle, 0) == 0;
        }

        private static string CommandLine(string image, ImmutableArray<string> arguments)
        {
            var line = new StringBuilder(Quote(image));
            foreach (string argument in arguments) line.Append(' ').Append(Quote(argument));
            return line.ToString();
        }

        private static string Quote(string argument)
        {
            if (argument.Length > 0 && argument.IndexOfAny(new[] { ' ', '\t', '"' }) < 0) return argument;
            var quoted = new StringBuilder("\"");
            int slashes = 0;
            foreach (char c in argument)
            {
                if (c == '\\')
                {
                    slashes++;
                    continue;
                }
                quoted.Append('\\', c == '"' ? slashes * 2 + 1 : slashes);
                slashes = 0;
                quoted.Append(c);
            }
            return quoted.Append('\\', slashes * 2).Append('"').ToString();
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Leave headroom for root exit.
        //◇   Because:    A terminated Chrome root may take longer under machine load.
        internal const uint ExitWaitMilliseconds = 60000;
        internal const uint DriverExitWaitMilliseconds = 30000;
        private const uint CreateSuspended = 0x00000004;
        private const uint CreateNoWindow = 0x08000000;
        private const uint KillOnJobClose = 0x00002000;
        private const int BasicAccountingInformation = 1;
        private const int ExtendedLimitInformation = 9;
        //◆ Invariant:    A driver pin has wait and query rights, not termination; the stop stimulus uses a separate
        //◆               exact handle.
        private const int Synchronize = 0x00100000;
        private const int QueryLimitedInformation = 0x1000;
        private const int ProcessTerminate = 0x0001;
        private const int ProcessSuspendResume = 0x0800;
        //◇ CiteReliedOnFact:
        //◇   Source:     Windows FILETIME
        //◇   Fact:       Birth before 1601-01-01 UTC is not a valid expected creation time.
        private const long FileTimeEpochTicks = 504911232000000000;

        [StructLayout(LayoutKind.Sequential)]
        private struct JOBOBJECT_BASIC_LIMIT_INFORMATION { public long PerProcessUserTimeLimit; public long PerJobUserTimeLimit; public uint LimitFlags; public UIntPtr MinimumWorkingSetSize; public UIntPtr MaximumWorkingSetSize; public uint ActiveProcessLimit; public UIntPtr Affinity; public uint PriorityClass; public uint SchedulingClass; }
        [StructLayout(LayoutKind.Sequential)]
        private struct IO_COUNTERS { public ulong ReadOperationCount, WriteOperationCount, OtherOperationCount, ReadTransferCount, WriteTransferCount, OtherTransferCount; }
        [StructLayout(LayoutKind.Sequential)]
        private struct JOBOBJECT_EXTENDED_LIMIT_INFORMATION { public JOBOBJECT_BASIC_LIMIT_INFORMATION BasicLimitInformation; public IO_COUNTERS IoInfo; public UIntPtr ProcessMemoryLimit; public UIntPtr JobMemoryLimit; public UIntPtr PeakProcessMemoryUsed; public UIntPtr PeakJobMemoryUsed; }
        [StructLayout(LayoutKind.Sequential)]
        private struct JOBOBJECT_BASIC_ACCOUNTING_INFORMATION { public long TotalUserTime, TotalKernelTime, ThisPeriodTotalUserTime, ThisPeriodTotalKernelTime; public uint TotalPageFaultCount, TotalProcesses, ActiveProcesses, TotalTerminatedProcesses; }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct STARTUPINFO { public int cb; public string lpReserved, lpDesktop, lpTitle; public int dwX, dwY, dwXSize, dwYSize, dwXCountChars, dwYCountChars, dwFillAttribute, dwFlags; public short wShowWindow, cbReserved2; public IntPtr lpReserved2, hStdInput, hStdOutput, hStdError; }
        [StructLayout(LayoutKind.Sequential)]
        private struct PROCESS_INFORMATION { public IntPtr hProcess, hThread; public int dwProcessId, dwThreadId; }

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)] private static extern IntPtr CreateJobObject(IntPtr attributes, string name);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool SetInformationJobObject(IntPtr job, int infoClass, ref JOBOBJECT_EXTENDED_LIMIT_INFORMATION info, int length);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool QueryInformationJobObject(IntPtr job, int infoClass, out JOBOBJECT_BASIC_ACCOUNTING_INFORMATION info, int length, IntPtr returnLength);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool TerminateJobObject(IntPtr job, uint exitCode);
        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)] private static extern bool CreateProcess(string application, StringBuilder commandLine, IntPtr processAttributes, IntPtr threadAttributes, bool inheritHandles, uint flags, IntPtr environment, string directory, ref STARTUPINFO startup, out PROCESS_INFORMATION information);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern uint ResumeThread(IntPtr thread);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool TerminateProcess(IntPtr process, uint exitCode);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern uint WaitForSingleObject(IntPtr handle, uint milliseconds);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern IntPtr OpenProcess(int desiredAccess, bool inheritHandle, int processId);
        [DllImport("kernel32.dll")] private static extern int GetCurrentProcessId();
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool GetProcessTimes(IntPtr process, out long creation, out long exit, out long kernel, out long user);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool CloseHandle(IntPtr handle);
        //◇ CiteReliedOnFact:
        //◇   Source:     ntdll process control
        //◇   Fact:       NtSuspendProcess and NtResumeProcess suspend and resume every thread of the process behind a
        //◇               handle holding PROCESS_SUSPEND_RESUME, and return zero on success.
        [DllImport("ntdll.dll")] private static extern int NtSuspendProcess(IntPtr process);
        [DllImport("ntdll.dll")] private static extern int NtResumeProcess(IntPtr process);
    }
}
