//◆ Scope: Forwards real process control and holds the exactly registered SDK driver for a bounded suspension.
using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;

namespace Mega.Tests.CooperationGuarantees
{
    //◆ Invariant:    Registration and every control result come from the real process owner unchanged. The extra
    //◆               handle is validated against its registered creation time and only suspends or resumes that driver.
    internal sealed class RegisteredDriverHold : IOwnedProcessControl, IDisposable
    {
        private const int Synchronize = 0x00100000;
        private const int QueryLimitedInformation = 0x1000;
        private const int SuspendResume = 0x0800;
        private IOwnedProcessControl _control;
        private IntPtr _pin;
        private bool _suspended;

        internal IOwnedProcessControl Bind(IOwnedProcessControl control)
        {
            if (_control != null) throw new InvalidOperationException("the driver observer was already bound");
            _control = control;
            return this;
        }

        internal bool Exited
        {
            get
            {
                if (_pin == IntPtr.Zero) throw new InvalidOperationException("no registered driver was held");
                uint answer = WaitForSingleObject(_pin, 0);
                if (answer == 0) return true;
                if (answer == 258) return false;
                throw new Win32Exception(Marshal.GetLastWin32Error());
            }
        }

        internal void Suspend()
        {
            if (_pin == IntPtr.Zero || NtSuspendProcess(_pin) != 0)
                throw new InvalidOperationException("the exact registered driver could not be suspended");
            _suspended = true;
        }

        public LaunchResult Launch(LaunchRequest request, CancellationToken cancellation)
        {
            return _control.Launch(request, cancellation);
        }

        public RegisterResult Register(RegisterRequest request, CancellationToken cancellation)
        {
            RegisterResult result = _control.Register(request, cancellation);
            if (result.Status != RegisterStatus.Registered) return result;
            if (_pin != IntPtr.Zero) throw new InvalidOperationException("a second driver was registered");
            IntPtr pin = OpenProcess(Synchronize | QueryLimitedInformation | SuspendResume, false, result.Process.Pid);
            if (pin == IntPtr.Zero) throw new Win32Exception(Marshal.GetLastWin32Error());
            _pin = pin;
            if (!GetProcessTimes(pin, out long creation, out _, out _, out _)
                || DateTimeOffset.FromFileTime(creation) != result.Process.StartTime)
                throw new InvalidOperationException("the registered driver's creation identity changed");
            return result;
        }

        public RetireOwnedResult Retire(RetireOwnedRequest request, CancellationToken cancellation)
        {
            return _control.Retire(request, cancellation);
        }

        public ExitPinRelease ReleaseExited(ProcessRef process, MonotonicCut cut, CancellationToken cancellation)
        {
            return _control.ReleaseExited(process, cut, cancellation);
        }

        public ContainedMembersResult ObserveContainedMembers(OwnedScope scope, MonotonicCut cut, CancellationToken cancellation)
        {
            return _control.ObserveContainedMembers(scope, cut, cancellation);
        }

        public void Dispose()
        {
            if (_pin == IntPtr.Zero) return;
            try
            {
                if (_suspended && !Exited && NtResumeProcess(_pin) != 0)
                    throw new InvalidOperationException("the exact driver could not be resumed for cleanup");
            }
            finally
            {
                if (!CloseHandle(_pin)) throw new Win32Exception(Marshal.GetLastWin32Error());
                _pin = IntPtr.Zero;
            }
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr OpenProcess(int desiredAccess, bool inheritHandle, int processId);
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetProcessTimes(IntPtr process, out long creation, out long exit, out long kernel, out long user);
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern uint WaitForSingleObject(IntPtr handle, uint milliseconds);
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr handle);
        [DllImport("ntdll.dll")]
        private static extern int NtSuspendProcess(IntPtr process);
        [DllImport("ntdll.dll")]
        private static extern int NtResumeProcess(IntPtr process);
    }
}
