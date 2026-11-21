//◆ Scope: Observe pending native reads, join the owned thread and preserve observer and reader failures.
using System;
using System.Collections.Generic;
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
            var ready = new ManualResetEventSlim();
            var start = new ManualResetEventSlim();
            var complete = new ManualResetEventSlim();
            uint threadId = 0;
            Exception fault = null;
            var failures = new List<Exception>();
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
            bool started = false;
            bool joined = false;
            IntPtr handle = IntPtr.Zero;
            try
            {
                reader.Start();
                started = true;
                if (!ready.Wait(5000)) throw new TimeoutException("Reader identity was not established");
                handle = OpenThread(QueryInformation, false, threadId);
                if (handle == IntPtr.Zero) throw new Win32Exception(Marshal.GetLastWin32Error());
                if (Pending(handle)) throw new InvalidOperationException("Reader had pending I/O before the operation");
                start.Set();
                observe(() => Pending(handle), () => complete.IsSet);
            }
            catch (Exception failure) { failures.Add(failure); }
            finally
            {
                try { start.Set(); }
                catch (Exception failure) { failures.Add(failure); }
                if (started)
                {
                    try
                    {
                        joined = reader.Join(30000);
                        if (!joined) failures.Add(new TimeoutException("Owned reader thread did not join"));
                    }
                    catch (Exception failure) { failures.Add(failure); }
                }
                if (joined && fault != null) failures.Add(fault);
                if (handle != IntPtr.Zero && !CloseHandle(handle))
                    failures.Add(new Win32Exception(Marshal.GetLastWin32Error()));
                //◆ Invariant:    An unjoined reader keeps its signaling resources alive.
                if (!started || joined)
                {
                    ready.Dispose();
                    start.Dispose();
                    complete.Dispose();
                }
            }
            if (failures.Count == 1) ExceptionDispatchInfo.Capture(failures[0]).Throw();
            if (failures.Count > 1) throw new AggregateException(failures);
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
