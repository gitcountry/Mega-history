// ◆ Real-effects arrangement: an idle child of this assembly's own entry that inherits every inheritable handle of
//   this process, beside a deliberately inheritable control handle; the setup owns the child's kill-on-close Job.
using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace Mega.Tests.TestExecution.Enforces_SingleExecutionWriter.Leases_ExecutionWriteAuthority
{
    // [Constraint] The Controls_TestProcesses launcher passes an explicit handle list, which would hide inheritance;
    //   this launch passes bInheritHandles with no list, so the child receives every inheritable handle. The child is
    //   created suspended and assigned to this setup's Job before it runs any code. The control file is opened with
    //   no sharing and an inheritable handle: while any copy of that handle is open, the file cannot be opened.
    internal sealed class InheritingChildSetup : IDisposable
    {
        private const uint GenericRead = 0x80000000;
        private const uint GenericWrite = 0x40000000;
        private const uint CreateNew = 1;
        private const uint FileAttributeNormal = 0x80;
        private const uint CreateSuspended = 0x4;
        private const uint WaitTimeout = 0x102;
        private const int ExtendedLimitInformation = 9;
        private const uint KillOnJobClose = 0x2000;
        private static readonly TimeSpan ReadyWait = TimeSpan.FromSeconds(30);

        private readonly string _control;
        private readonly string _controlFile;
        private SafeFileHandle _parentControl;
        private IntPtr _job;
        private IntPtr _process;
        private bool _ended;

        internal InheritingChildSetup(string control)
        {
            _control = control;
            _controlFile = Path.Combine(control, "inherited-control.bin");
            var security = new SecurityAttributes { Length = Marshal.SizeOf(typeof(SecurityAttributes)), InheritHandle = true };
            _parentControl = CreateFile(_controlFile, GenericRead | GenericWrite, 0, ref security, CreateNew, FileAttributeNormal, IntPtr.Zero);
            if (_parentControl.IsInvalid) throw new Win32Exception(Marshal.GetLastWin32Error(), "the inheritable control handle could not be created");
        }

        internal void Launch()
        {
            _job = CreateJobObject(IntPtr.Zero, null);
            if (_job == IntPtr.Zero) throw new Win32Exception();
            var limits = new ExtendedLimits();
            limits.Basic.LimitFlags = KillOnJobClose;
            if (!SetInformationJobObject(_job, ExtendedLimitInformation, ref limits, Marshal.SizeOf(typeof(ExtendedLimits)))) throw new Win32Exception();
            var startup = new StartupInfo { Size = Marshal.SizeOf(typeof(StartupInfo)) };
            string command = AuthorityStoreChildSetup.Quote(AuthorityStoreChildSetup.BoundEntry()) + " idle " + AuthorityStoreChildSetup.Quote(_control);
            ProcessInformation created;
            if (!CreateProcess(null, command, IntPtr.Zero, IntPtr.Zero, true, CreateSuspended, IntPtr.Zero, _control, ref startup, out created)) throw new Win32Exception();
            _process = created.Process;
            try
            {
                if (!AssignProcessToJobObject(_job, created.Process))
                {
                    int error = Marshal.GetLastWin32Error();
                    TerminateProcess(created.Process, 1);
                    WaitForSingleObject(created.Process, 10000);
                    _ended = true;
                    throw new Win32Exception(error, "the child could not be placed in the owned Job");
                }
                if (ResumeThread(created.Thread) == 0xFFFFFFFF) throw new Win32Exception();
            }
            finally
            {
                CloseHandle(created.Thread);
            }
        }

        internal bool WaitReady()
        {
            string ready = AuthorityStoreChildSetup.ReadyFile(_control);
            DateTime until = DateTime.UtcNow + ReadyWait;
            while (DateTime.UtcNow < until)
            {
                if (File.Exists(ready)) return AuthorityStoreChildSetup.ReadControl(ready) == "idle";
                if (!Alive) return false;
                Thread.Sleep(5);
            }
            return false;
        }

        internal bool Alive { get { return _process != IntPtr.Zero && WaitForSingleObject(_process, 0) == WaitTimeout; } }

        internal void CloseParentControl()
        {
            _parentControl.Dispose();
        }

        // [Constraint] True while some handle to the control file is still open; only the child's inherited copy can be
        //   once the parent closed its own.
        internal bool ControlHeld()
        {
            try
            {
                using (new FileStream(_controlFile, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) return false;
            }
            catch (IOException)
            {
                return true;
            }
        }

        internal int Exit()
        {
            if (!File.Exists(AuthorityStoreChildSetup.ExitOrder(_control))) AuthorityStoreChildSetup.Publish(AuthorityStoreChildSetup.ExitOrder(_control), "exit");
            if (WaitForSingleObject(_process, 30000) != 0) throw new InvalidOperationException("the idle child did not exit after its order");
            _ended = true;
            uint code;
            if (!GetExitCodeProcess(_process, out code)) throw new Win32Exception();
            return unchecked((int)code);
        }

        // [Constraint] Orders an exit if the case did not, kills the Job if the child does not end, and fails unless
        //   the child's end is observed.
        public void Dispose()
        {
            bool confirmed = true;
            if (_process != IntPtr.Zero && !_ended)
            {
                if (!File.Exists(AuthorityStoreChildSetup.ExitOrder(_control))) AuthorityStoreChildSetup.Publish(AuthorityStoreChildSetup.ExitOrder(_control), "exit");
                if (WaitForSingleObject(_process, 10000) != 0)
                {
                    TerminateJobObject(_job, 3);
                    confirmed = WaitForSingleObject(_process, 10000) == 0;
                }
            }
            if (_job != IntPtr.Zero) CloseHandle(_job);
            if (_process != IntPtr.Zero) CloseHandle(_process);
            _job = IntPtr.Zero;
            _process = IntPtr.Zero;
            _parentControl.Dispose();
            if (!confirmed) throw new InvalidOperationException("the inheriting child's end was not observed");
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct SecurityAttributes { public int Length; public IntPtr Descriptor; public bool InheritHandle; }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct StartupInfo
        {
            public int Size; public string Reserved; public string Desktop; public string Title;
            public int X, Y, XSize, YSize, XCountChars, YCountChars, FillAttribute, Flags;
            public short ShowWindow, Reserved2Size; public IntPtr Reserved2, StdInput, StdOutput, StdError;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct ProcessInformation { public IntPtr Process, Thread; public int ProcessId, ThreadId; }

        [StructLayout(LayoutKind.Sequential)]
        private struct BasicLimits
        {
            public long PerProcessUserTimeLimit, PerJobUserTimeLimit; public uint LimitFlags;
            public UIntPtr MinimumWorkingSetSize, MaximumWorkingSetSize; public uint ActiveProcessLimit;
            public UIntPtr Affinity; public uint PriorityClass, SchedulingClass;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct IoCounters { public ulong Reads, Writes, Others, ReadBytes, WriteBytes, OtherBytes; }

        [StructLayout(LayoutKind.Sequential)]
        private struct ExtendedLimits
        {
            public BasicLimits Basic; public IoCounters Io;
            public UIntPtr ProcessMemoryLimit, JobMemoryLimit, PeakProcessMemoryUsed, PeakJobMemoryUsed;
        }

        [DllImport("kernel32.dll", EntryPoint = "CreateFileW", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern SafeFileHandle CreateFile(string fileName, uint access, uint share, ref SecurityAttributes security, uint disposition, uint flags, IntPtr template);

        [DllImport("kernel32.dll", EntryPoint = "CreateProcessW", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool CreateProcess(string application, string commandLine, IntPtr processAttributes, IntPtr threadAttributes, bool inheritHandles, uint flags, IntPtr environment, string directory, ref StartupInfo startup, out ProcessInformation information);

        [DllImport("kernel32.dll", EntryPoint = "CreateJobObjectW", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr CreateJobObject(IntPtr attributes, string name);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetInformationJobObject(IntPtr job, int informationClass, ref ExtendedLimits information, int length);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool TerminateJobObject(IntPtr job, uint exitCode);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool TerminateProcess(IntPtr process, uint exitCode);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern uint ResumeThread(IntPtr thread);

        [DllImport("kernel32.dll")]
        private static extern uint WaitForSingleObject(IntPtr handle, uint milliseconds);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetExitCodeProcess(IntPtr process, out uint exitCode);

        [DllImport("kernel32.dll")]
        private static extern bool CloseHandle(IntPtr handle);
    }
}
