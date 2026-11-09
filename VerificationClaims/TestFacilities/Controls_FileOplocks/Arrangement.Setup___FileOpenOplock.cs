//◆ Scope: Owns a Windows oplock until close releases its held file open.
//◆ Best-known arts: resource ownership; OS-level fault injection.
//◇ Minimal sufficiency: One file-open break exposes native blocking without simulating Mega.
using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace Mega.Tests.TestFacilities.Controls_FileOplocks
{
    //◆ Precondition: Request a read-write-handle oplock on an existing file held only by this fixture.
    //◆ Invariant:    A competing CreateFile breaks the oplock and remains held until the fixture completes the break.
    public sealed class FileOpenOplock : IDisposable
    {
        private const uint GenericRead = 0x80000000;
        private const uint ShareAll = 0x1 | 0x2 | 0x4;
        private const uint OpenExisting = 3;
        private const uint FileFlagOverlapped = 0x40000000;
        private const uint RequestOplock = 0x00090240;
        private const int ErrorIoPending = 997;
        private const int ErrorOplockNotGranted = 300;
        private const int InputLength = 12;
        private const int OutputLength = 24;
        private static readonly TimeSpan CompletionWait = TimeSpan.FromSeconds(10);

        private readonly SafeFileHandle _handle;
        private readonly ManualResetEvent _broken;
        private readonly IntPtr _memory;
        private bool _closed;

        private FileOpenOplock(SafeFileHandle handle, ManualResetEvent broken, IntPtr memory)
        {
            _handle = handle;
            _broken = broken;
            _memory = memory;
        }

        //◆ Invariant:    Before the subject starts, retry only oplock refusal or a sharing violation.
        public static FileOpenOplock Open(string path)
        {
            Exception last = null;
            for (int attempt = 0; attempt < 40; attempt++)
            {
                try { return TryOpen(path); }
                catch (Win32Exception refused) when (refused.NativeErrorCode == ErrorOplockNotGranted || refused.NativeErrorCode == 32) { last = refused; }
                Thread.Sleep(50);
            }
            throw new InvalidOperationException("no read-write-handle oplock was granted on " + path, last);
        }

        //◆ BoundInference:
        //◆   From:       A pre-close signal in the calibrated competing-open course.
        //◆   Warrants:   Another open reached the oplock.
        public bool WaitBreak(TimeSpan timeout)
        {
            return _broken.WaitOne(timeout);
        }

        //◆ Duty:
        //◆   Actor:      The fixture
        //◆   Do:         Close the oplock handle to release the held open. Free request storage only after Windows
        //◆               signals completion. If the wait ends first, leave the storage allocated.
        public void Close()
        {
            if (_closed) return;
            _closed = true;
            _handle.Dispose();
            if (_broken.WaitOne(CompletionWait)) Marshal.FreeHGlobal(_memory);
            _broken.Dispose();
        }

        public void Dispose()
        {
            Close();
        }

        private static FileOpenOplock TryOpen(string path)
        {
            SafeFileHandle handle = CreateFile(path, GenericRead, ShareAll, IntPtr.Zero, OpenExisting, FileFlagOverlapped, IntPtr.Zero);
            if (handle.IsInvalid)
            {
                int error = Marshal.GetLastWin32Error();
                handle.Dispose();
                throw new Win32Exception(error);
            }
            var broken = new ManualResetEvent(false);
            int overlappedLength = Marshal.SizeOf(typeof(NativeOverlapped));
            IntPtr memory = Marshal.AllocHGlobal(InputLength + OutputLength + overlappedLength);
            IntPtr input = memory, output = memory + InputLength, overlapped = memory + InputLength + OutputLength;
            Marshal.WriteInt16(input, 0, 1);
            Marshal.WriteInt16(input, 2, InputLength);
            Marshal.WriteInt32(input, 4, 1 | 2 | 4);
            Marshal.WriteInt32(input, 8, 1);
            for (int i = 0; i < OutputLength; i++) Marshal.WriteByte(output, i, 0);
            Marshal.WriteInt16(output, 0, 1);
            Marshal.WriteInt16(output, 2, OutputLength);
            Marshal.StructureToPtr(new NativeOverlapped { EventHandle = broken.SafeWaitHandle.DangerousGetHandle() }, overlapped, false);
            if (DeviceIoControl(handle, RequestOplock, input, InputLength, output, OutputLength, IntPtr.Zero, overlapped))
            {
                handle.Dispose();
                broken.Dispose();
                Marshal.FreeHGlobal(memory);
                throw new Win32Exception(ErrorOplockNotGranted);
            }
            int requested = Marshal.GetLastWin32Error();
            if (requested != ErrorIoPending)
            {
                handle.Dispose();
                broken.Dispose();
                Marshal.FreeHGlobal(memory);
                throw new Win32Exception(requested);
            }
            return new FileOpenOplock(handle, broken, memory);
        }

        [DllImport("kernel32.dll", EntryPoint = "CreateFileW", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern SafeFileHandle CreateFile(string fileName, uint desiredAccess, uint shareMode, IntPtr securityAttributes, uint creationDisposition, uint flagsAndAttributes, IntPtr templateFile);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool DeviceIoControl(SafeFileHandle device, uint controlCode, IntPtr input, int inputLength, IntPtr output, int outputLength, IntPtr returned, IntPtr overlapped);
    }
}
