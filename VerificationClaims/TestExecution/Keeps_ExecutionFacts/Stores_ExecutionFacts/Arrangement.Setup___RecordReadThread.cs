//◆ Observes pending native I/O on one test-owned reader thread and fails if its bounded join does not complete.
//◆ Best-known arts: owned concurrency, positive observation, bounded cleanup.
//◇ Minimal sufficiency: the Windows pending flag needs no production hook or system trace.
using System;
using System.ComponentModel;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Threading;

namespace Mega.Tests.TestExecution.Keeps_ExecutionFacts.Stores_ExecutionFacts
{
    internal static class RecordReadThread
    {
        private const uint QueryInformation = 0x0040;

        internal static void Observe(Action operation, Action<Func<bool>, Func<bool>> observe)
        {
            using (var ready = new ManualResetEventSlim())
            using (var start = new ManualResetEventSlim())
            using (var complete = new ManualResetEventSlim())
            {
                uint threadId = 0;
                Exception fault = null;
                var reader = new Thread(() =>
                {
                    try
                    {
                        threadId = GetCurrentThreadId();
                        ready.Set();
                        if (!start.Wait(5000)) throw new TimeoutException("Reader start was not signaled");
                        operation();
                    }
                    catch (Exception failure) { fault = failure; }
                    finally { complete.Set(); }
                });
                reader.IsBackground = true;
                reader.Start();
                IntPtr handle = IntPtr.Zero;
                try
                {
                    if (!ready.Wait(5000)) throw new TimeoutException("Reader identity was not established");
                    handle = OpenThread(QueryInformation, false, threadId);
                    if (handle == IntPtr.Zero) throw new Win32Exception(Marshal.GetLastWin32Error());
                    if (Pending(handle)) throw new InvalidOperationException("Reader had pending I/O before the operation");
                    start.Set();
                    observe(() => Pending(handle), () => complete.IsSet);
                }
                finally
                {
                    start.Set();
                    bool joined = reader.Join(30000);
                    bool closed = handle == IntPtr.Zero || CloseHandle(handle);
                    if (!joined) throw new TimeoutException("Owned reader thread did not join");
                    if (!closed) throw new Win32Exception(Marshal.GetLastWin32Error());
                }
                if (fault != null) ExceptionDispatchInfo.Capture(fault).Throw();
            }
        }

        private static bool Pending(IntPtr handle)
        {
            bool pending;
            if (!GetThreadIOPendingFlag(handle, out pending)) throw new Win32Exception(Marshal.GetLastWin32Error());
            return pending;
        }

        [DllImport("kernel32.dll")]
        private static extern uint GetCurrentThreadId();

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr OpenThread(uint access, bool inherit, uint threadId);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetThreadIOPendingFlag(IntPtr thread, out bool pending);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr handle);
    }
}
