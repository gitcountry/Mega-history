// ◆ Test-owned launch of the pinned Chrome image for the ChromeProvider's real-child cases: a created-suspended root in
//   a kill-on-close Job with handle inheritance disabled; test containment and cleanup only, never B1 or product proof.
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
    // [Constraint] the one local proof image Root pinned: Chrome for Testing 149.0.7827.55 at this path, verified by
    //   its SHA-256 before every use; never a system Chrome substitute or a download.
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

        // [Constraint] a fresh directory under this run's own TEMP (the acceptance route sets it per launched
        //   process), so profiles never land in a shared or default location.
        internal static string ProfileRoot()
        {
            string root = Path.Combine(Path.GetTempPath(), "mega-chrome-profiles");
            Directory.CreateDirectory(root);
            return root;
        }
    }

    // [Constraint] Launch creates the image suspended with bInheritHandles false, assigns it to this arrangement's
    //   kill-on-close Job, then resumes it, so Chrome and every descendant are contained before running; the start
    //   time comes from the retained handle. Retire terminates the Job and observes the root's exit through that
    //   handle. The provider reaches Launch (its requested containment is kept for the case), ObserveContainedMembers
    //   (counted; it answers Observed with the root alone and Partial coverage, ObservedAt not established, since the
    //   provider never reads that answer) and Retire; the rest fail the case if called.
    internal sealed class JobLaunchedChrome : IOwnedProcessControl, IDisposable
    {
        private readonly object _gate = new object();
        private IntPtr _job;
        private IntPtr _process;
        private ProcessRef _root;
        private int _launches;
        private int _observations;
        private ProcessContainment? _containment;

        internal int Launches { get { lock (_gate) return _launches; } }
        internal int Observations { get { lock (_gate) return _observations; } }
        internal ProcessContainment? Containment { get { lock (_gate) return _containment; } }

        // [Constraint] when set, the observation with this ordinal and every later one first waits SlowObservation
        //   (real time, outside the gate), so a case can tell whether a provider call waits for its observation.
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

        public RetireOwnedResult Retire(RetireOwnedRequest request, CancellationToken cancellation)
        {
            lock (_gate)
            {
                if (_job == IntPtr.Zero) return new RetireOwnedResult(RetireOwnedStatus.Retired, ImmutableArray<ProcessRef>.Empty);
                if (!TerminateJobObject(_job, 1)) throw new Win32Exception(Marshal.GetLastWin32Error());
                bool exited = WaitForSingleObject(_process, ExitWaitMilliseconds) == 0;
                return exited ? new RetireOwnedResult(RetireOwnedStatus.Retired, ImmutableArray<ProcessRef>.Empty) : new RetireOwnedResult(RetireOwnedStatus.Owed, ImmutableArray.Create(_root));
            }
        }

        // [Constraint] a native loss of the exact root alone (its children are left to end by themselves or by
        //   Retire), for the distinct-loss case.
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

        // [Constraint] the Job's own accounting of processes still active (every Chrome descendant included).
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

        // [Constraint] closing the kill-on-close Job ends anything left; the case still asserts its own cleanup first.
        public void Dispose()
        {
            lock (_gate)
            {
                if (_job != IntPtr.Zero) CloseHandle(_job);
                if (_process != IntPtr.Zero) CloseHandle(_process);
                _job = IntPtr.Zero;
                _process = IntPtr.Zero;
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

        public RegisterResult Register(RegisterRequest request, CancellationToken cancellation)
        {
            throw new NotSupportedException("the provider never registers CDP-only processes");
        }

        public InterveneResult Intervene(InterveneRequest request, CancellationToken cancellation)
        {
            throw new NotSupportedException("the provider never intervenes on a process");
        }

        public ExitPinRelease ReleaseExited(ProcessRef process, MonotonicCut cut, CancellationToken cancellation)
        {
            throw new NotSupportedException("the provider never releases a pin");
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

        // [Constraint] how long the arrangement waits for its root to exit after its own kill: generous, because under
        //   heavy machine load a terminated Chrome root was seen to take more than 20 s (native-done-8).
        internal const uint ExitWaitMilliseconds = 60000;
        private const uint CreateSuspended = 0x00000004;
        private const uint CreateNoWindow = 0x08000000;
        private const uint KillOnJobClose = 0x00002000;
        private const int BasicAccountingInformation = 1;
        private const int ExtendedLimitInformation = 9;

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
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool GetProcessTimes(IntPtr process, out long creation, out long exit, out long kernel, out long user);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool CloseHandle(IntPtr handle);
    }
}
