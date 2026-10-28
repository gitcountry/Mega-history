// ◆ Real Windows fixture: holds a batch oplock on one existing file and leaves its break unacknowledged, so another
//   open of that file stays inside its native open until Release; no Mega behavior or outcome is scripted here.
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace Mega.Tests.TestExecution.Maintains_ExecutionRecord.Commits_ExecutionHistory
{
    // [Constraint] BreakStarted is the positive observation that another open reached the file and is now held in the
    //   kernel's oplock break; Release closes the handle, which ends the break and lets that open return. The
    //   overlapped block stays allocated until its request has completed.
    internal sealed class HistoryFileOplock : IDisposable
    {
        private const uint GenericRead = 0x80000000;
        private const uint ShareAll = 0x7;
        private const uint OpenExisting = 3;
        private const uint FlagOverlapped = 0x40000000;
        private const uint RequestBatchOplock = 0x00090008;
        private const int ErrorIoPending = 997;

        private readonly SafeFileHandle _handle;
        private readonly ManualResetEvent _completed = new ManualResetEvent(false);
        private readonly IntPtr _overlapped;
        private bool _released;

        private HistoryFileOplock(string path)
        {
            _handle = CreateFileW(path, GenericRead, ShareAll, IntPtr.Zero, OpenExisting, FlagOverlapped, IntPtr.Zero);
            if (_handle.IsInvalid) throw new IOException("oplock fixture could not open " + path + " (error " + Marshal.GetLastWin32Error() + ")");
            _overlapped = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(NativeOverlapped)));
            var overlapped = new NativeOverlapped { EventHandle = _completed.SafeWaitHandle.DangerousGetHandle() };
            Marshal.StructureToPtr(overlapped, _overlapped, false);
            if (DeviceIoControl(_handle, RequestBatchOplock, IntPtr.Zero, 0, IntPtr.Zero, 0, IntPtr.Zero, _overlapped)) { Cleanup(); throw new IOException("batch oplock completed at once; not granted"); }
            int error = Marshal.GetLastWin32Error();
            if (error != ErrorIoPending) { Cleanup(); throw new IOException("batch oplock not granted (error " + error + ")"); }
        }

        internal static HistoryFileOplock Hold(string path) { return new HistoryFileOplock(path); }

        internal bool BreakStarted(TimeSpan bound) { return _completed.WaitOne(bound); }

        internal void Release()
        {
            if (_released) return;
            _released = true;
            Cleanup();
        }

        public void Dispose() { Release(); }

        private void Cleanup()
        {
            if (!_completed.WaitOne(0)) CancelIoEx(_handle, _overlapped);
            _handle.Dispose();
            // [Constraint] the kernel may write the overlapped block until the request completes; if completion is
            //   not observed within the bound the block is deliberately leaked rather than freed under it.
            if (_completed.WaitOne(TimeSpan.FromSeconds(10))) Marshal.FreeHGlobal(_overlapped);
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern SafeFileHandle CreateFileW(string name, uint access, uint share, IntPtr security, uint disposition, uint flags, IntPtr template);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool DeviceIoControl(SafeFileHandle handle, uint code, IntPtr input, uint inputSize, IntPtr output, uint outputSize, IntPtr returned, IntPtr overlapped);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool CancelIoEx(SafeFileHandle handle, IntPtr overlapped);
    }
}
