//◆ Scope: Owns a real child whose DACL grants exactly the requested access mask.
using System;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace Mega.Tests.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles
{
    //◆ Scope:        A protected single Everyone ACE grants exactly the supplied access mask. QueryOnly grants
    //◆               SYNCHRONIZE and QUERY_LIMITED_INFORMATION. ControlOnly also grants PROCESS_TERMINATE.
    //◆ Duty:
    //◆   Actor:      The arrangement
    //◆   Do:         Ask for normal release-file shutdown first. Use the full-access creating handle for emergency
    //◆               termination only, and fail the case when that is needed.
    internal sealed class RestrictedChildSetup : IDisposable
    {
        internal const uint QueryOnly = 0x00101000;
        internal const uint ControlOnly = 0x00101001;
        private const uint Synchronize = 0x00100000;
        private const uint QueryLimited = 0x1000;
        private readonly ChildRoot _root;
        private readonly SafeWaitHandle _process;
        private bool _disposed;

        internal RestrictedChildSetup(uint granted)
        {
            _root = new ChildRoot("restricted-");
            string security = "D:P(A;;0x" + granted.ToString("x8", CultureInfo.InvariantCulture) + ";;;WD)";
            IntPtr descriptor;
            if (!ConvertStringSecurityDescriptorToSecurityDescriptor(security, 1, out descriptor, IntPtr.Zero))
                throw FailedStart(new InvalidOperationException("the restricted security descriptor was refused (error "
                    + Marshal.GetLastWin32Error() + ")"));
            try
            {
                var attributes = new SecurityAttributes { nLength = Marshal.SizeOf(typeof(SecurityAttributes)), lpSecurityDescriptor = descriptor, bInheritHandle = false };
                var startup = new StartupInfo { cb = Marshal.SizeOf(typeof(StartupInfo)) };
                var command = new StringBuilder(ChildRoot.Quote(LaunchedChild.Executable) + " worker " + ChildRoot.Quote(_root.Path));
                ProcessInformation created;
                if (!CreateProcess(LaunchedChild.Executable, command, ref attributes, IntPtr.Zero, false, 0, IntPtr.Zero, null, ref startup, out created))
                {
                    int error = Marshal.GetLastWin32Error();
                    throw FailedStart(new InvalidOperationException("the restricted worker could not be created (error "
                        + error + ")"));
                }
                CloseHandle(created.hThread);
                _process = new SafeWaitHandle(created.hProcess, true);
                Pid = created.dwProcessId;
            }
            finally { LocalFree(descriptor); }
        }

        internal int Pid { get; }
        internal string Root { get { return _root.Path; } }

        private Exception FailedStart(Exception primary)
        {
            try { _root.Dispose(); }
            catch (Exception cleanup) { return new AggregateException("restricted-child setup and cleanup failed",
                primary, cleanup); }
            return primary;
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Open the same PID with the query-only rights as the control.
        //◇   Because:    The control: the same pid opens for SYNCHRONIZE and PROCESS_QUERY_LIMITED_INFORMATION, so a
        //◇               refusal of an open that adds PROCESS_TERMINATE is about that right, not a missing or
        //◇               unreachable process.
        internal bool OpensWithoutTerminate()
        {
            IntPtr opened = OpenProcess(Synchronize | QueryLimited, false, Pid);
            if (opened == IntPtr.Zero) return false;
            CloseHandle(opened);
            return true;
        }

        internal bool Running()
        {
            return WaitForSingleObject(_process, 0) == 0x102;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _root.Release();
            bool ended = WaitForSingleObject(_process, 10000) == 0;
            if (!ended)
            {
                TerminateProcess(_process, 1);
                WaitForSingleObject(_process, 10000);
            }
            _process.Dispose();
            _root.Dispose();
            _disposed = true;
            if (!ended) throw new InvalidOperationException("cleanup refused: the restricted worker did not end after its release and was terminated by its creator");
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct SecurityAttributes
        {
            public int nLength;
            public IntPtr lpSecurityDescriptor;
            public bool bInheritHandle;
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

        [DllImport("advapi32.dll", EntryPoint = "ConvertStringSecurityDescriptorToSecurityDescriptorW", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool ConvertStringSecurityDescriptorToSecurityDescriptor(string descriptor, uint revision, out IntPtr securityDescriptor, IntPtr size);

        [DllImport("kernel32.dll", EntryPoint = "CreateProcessW", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool CreateProcess(string applicationName, StringBuilder commandLine, ref SecurityAttributes processAttributes, IntPtr threadAttributes, bool inheritHandles, uint creationFlags, IntPtr environment, string currentDirectory, ref StartupInfo startupInfo, out ProcessInformation processInformation);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr OpenProcess(uint desiredAccess, bool inheritHandle, int processId);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern uint WaitForSingleObject(SafeWaitHandle handle, uint milliseconds);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool TerminateProcess(SafeWaitHandle process, uint exitCode);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr handle);

        [DllImport("kernel32.dll")]
        private static extern IntPtr LocalFree(IntPtr memory);
    }
}
