// ◆ Windows counter and clock reads; decides nothing.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32.SafeHandles;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Controls_OwnedProcesses;

namespace Mega.TestExecution.Observes_HostMachine.Reads_CountersAndClock
{
    // [Constraint] every native submission is preceded by a check against the original cut and token; once either has
    //   ended nothing further is submitted, an opened process handle is still closed, and a process whose standing was
    //   not established is Unknown (ReadProcess owns the whole standing mapping).
    //   GetDiskFreeSpaceEx is the one storage call and may return late. Processes are opened with exactly
    //   PROCESS_QUERY_LIMITED_INFORMATION | SYNCHRONIZE: never terminate, write or read-memory rights.
    internal sealed class WindowsCounters : IHostCounters
    {
        private const uint QueryLimitedInformation = 0x1000;
        private const uint Synchronize = 0x00100000;
        private const uint WaitObject0 = 0;
        private const uint WaitTimeout = 0x102;
        // [Constraint] ERROR_INVALID_PARAMETER: the one refusal that means no process has the requested pid.
        private const int ErrorInvalidParameter = 87;
        private const long FileTimeEpochTicks = 504911232000000000L;
        private const string DomainPrefix = "mega-clock-";

        private readonly TimeProvider _time;
        private readonly string _domain;

        // [Constraint] the producing clock context: time is the process's one TimeProvider and context the namespace
        //   its entry acquired once for it; every reading of time is in the domain "mega-clock-" and that namespace. An
        //   unacquired (empty) context is refused: construction fails, so the process does not start observing.
        internal WindowsCounters(TimeProvider time, Guid context)
        {
            if (context == Guid.Empty) throw new ArgumentException("the producing clock context was not acquired", nameof(context));
            _time = time;
            _domain = DomainPrefix + context.ToString("N");
        }

        public CounterSnapshot ReadMachine(string storageRoot, MonotonicCut cut, CancellationToken cancellation)
        {
            bool cpuReadable = false, memoryReadable = false, diskReadable = false;
            long idle = 0, kernel = 0, user = 0, inUse = 0, available = 0, freeDisk = 0;
            ushort groups = 0;
            if (Open(cut, cancellation)) groups = GetActiveProcessorGroupCount();
            if (Open(cut, cancellation) && CoversTheWholeMachine(groups)) cpuReadable = GetSystemTimes(out idle, out kernel, out user);
            if (Open(cut, cancellation))
            {
                var status = new MemoryStatus { Length = (uint)Marshal.SizeOf(typeof(MemoryStatus)) };
                memoryReadable = GlobalMemoryStatusEx(ref status) && status.TotalPhysical >= status.AvailablePhysical;
                if (memoryReadable)
                {
                    inUse = (long)(status.TotalPhysical - status.AvailablePhysical);
                    available = (long)status.AvailablePhysical;
                }
            }
            if (!string.IsNullOrEmpty(storageRoot) && Open(cut, cancellation))
            {
                ulong toCaller, total, totalFree;
                diskReadable = GetDiskFreeSpaceEx(storageRoot, out toCaller, out total, out totalFree);
                if (diskReadable) freeDisk = (long)toCaller;
            }
            return new CounterSnapshot(cpuReadable, new TimeSpan(idle), new TimeSpan(kernel + user), memoryReadable, inUse, available, diskReadable, freeDisk, ReadClock());
        }

        // [Constraint] GetSystemTimes covers every logical processor only when the host has one active processor
        //   group; with more it covers the calling thread's primary group alone, and 0 is a failed group read. Only
        //   one group makes its processor times the whole machine's.
        internal static bool CoversTheWholeMachine(ushort activeProcessorGroups) { return activeProcessorGroups == 1; }

        public ImmutableArray<ProcessCounter> ReadProcesses(ImmutableArray<ProcessRef> processes, MonotonicCut cut, CancellationToken cancellation)
        {
            ImmutableArray<ProcessCounter>.Builder rows = ImmutableArray.CreateBuilder<ProcessCounter>(processes.Length);
            for (int i = 0; i < processes.Length; i++) rows.Add(ReadProcess(processes[i], cut, cancellation));
            return rows.MoveToImmutable();
        }

        // [Constraint] a reading of the producing clock: UTC before and after its timestamp, in this context's domain.
        //   It submits no native call.
        public RawClock ReadClock()
        {
            DateTimeOffset before = _time.GetUtcNow();
            long timestamp = _time.GetTimestamp();
            return new RawClock(before, timestamp, _time.GetUtcNow(), _domain);
        }

        // [Constraint] the exact process: opened with the one fixed mask for a positive pid, its creation time equal to
        //   the reference's start time, then a zero wait decides Alive (timeout) or Exited (signalled). NotPresent is
        //   an open Windows refused because no process has that pid, or a creation time read successfully that names
        //   another birth: both state only that nothing holds the requested identity now, never an exit. Anything
        //   denied, unsupported, unreadable or malformed, and anything the cut or token stopped before the identity was
        //   confirmed, is Unknown.
        //   Exit code and exit time are read only for an established exit; resource values are read independently.
        private ProcessCounter ReadProcess(ProcessRef process, MonotonicCut cut, CancellationToken cancellation)
        {
            ProcessState state = ProcessState.Unknown;
            bool processorReadable = false, memoryReadable = false, ioReadable = false, codeRead = false;
            long creation = 0, exit = 0, kernel = 0, user = 0, privateBytes = 0, ioRead = 0, ioWrite = 0;
            uint code = 0;
            long expectedCreation = process == null ? -1 : process.StartTime.UtcTicks - FileTimeEpochTicks;
            if (process != null && process.Pid > 0 && expectedCreation >= 0 && Open(cut, cancellation))
            {
                using (SafeProcessHandle handle = OpenProcess(QueryLimitedInformation | Synchronize, false, process.Pid))
                {
                    // [Constraint] the refused open's error is read in the statement after it, before this reader's own
                    //   clock read or any other native call can replace it; classifying it submits nothing further, so
                    //   it needs no further admission. The reading's own elapsed-first classification stays the
                    //   protocol's (HostObservation).
                    int refusal = Marshal.GetLastWin32Error();
                    if (handle.IsInvalid)
                    {
                        if (refusal == ErrorInvalidParameter) state = ProcessState.NotPresent;
                    }
                    else if (Open(cut, cancellation))
                    {
                        uint wait = WaitForSingleObject(handle, 0);
                        if (Open(cut, cancellation) && GetProcessTimes(handle, out creation, out exit, out kernel, out user))
                        {
                            // [Constraint] another birth on this pid is the requested identity's nonpresence, and the
                            //   processor times just read belong to that other process: they are discarded, not
                            //   reported as this identity's.
                            if (creation != expectedCreation) { state = ProcessState.NotPresent; kernel = 0; user = 0; }
                            else
                            {
                                processorReadable = true;
                                if (wait == WaitTimeout) state = ProcessState.Alive;
                                else if (wait == WaitObject0) state = ProcessState.Exited;
                                if (state == ProcessState.Exited && Open(cut, cancellation)) codeRead = GetExitCodeProcess(handle, out code);
                                if (Open(cut, cancellation))
                                {
                                    var memory = new MemoryCounters { Size = (uint)Marshal.SizeOf(typeof(MemoryCounters)) };
                                    memoryReadable = K32GetProcessMemoryInfo(handle, ref memory, memory.Size);
                                    if (memoryReadable) privateBytes = (long)memory.PrivateUsage.ToUInt64();
                                }
                                if (Open(cut, cancellation))
                                {
                                    IoCounters io;
                                    ioReadable = GetProcessIoCounters(handle, out io);
                                    if (ioReadable) { ioRead = (long)io.ReadTransferCount; ioWrite = (long)io.WriteTransferCount; }
                                }
                            }
                        }
                    }
                }
            }
            RawClock finding = ReadClock();
            long frequency = _time.TimestampFrequency;
            Measured<int> exitCode;
            ObservationTime source;
            if (state == ProcessState.Exited)
            {
                exitCode = codeRead ? new Measured<int>(Disposition.Observed, unchecked((int)code)) : new Measured<int>(Disposition.Unavailable, 0);
                source = exit > 0 ? ClockCoordinates.Exit(finding, frequency, process.StartTime, new DateTimeOffset(exit + FileTimeEpochTicks, TimeSpan.Zero), Open(cut, cancellation) ? ExitResolution() : TimeSpan.Zero) : ClockCoordinates.Unestablished(finding, frequency);
            }
            else
            {
                exitCode = new Measured<int>(state == ProcessState.Alive ? Disposition.Absent : Disposition.Unavailable, 0);
                source = ClockCoordinates.Unestablished(finding, frequency);
            }
            var standing = new ProcessStanding(process, state, exitCode, source, ClockCoordinates.Finding(finding, frequency));
            return new ProcessCounter(standing, processorReadable, new TimeSpan(kernel + user), memoryReadable, privateBytes, ioReadable, ioRead, ioWrite);
        }

        // [Constraint] true while neither the cut nor the token has ended: a further native call may be submitted.
        private bool Open(MonotonicCut cut, CancellationToken cancellation)
        {
            return cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested) == CutEnd.None;
        }

        // [Constraint] the system time's update interval, the resolution at which Windows records an exit time; zero
        //   when unreadable (the exit time is then not related).
        private static TimeSpan ExitResolution()
        {
            uint adjustment, increment;
            bool disabled;
            return GetSystemTimeAdjustment(out adjustment, out increment, out disabled) ? new TimeSpan(increment) : TimeSpan.Zero;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MemoryStatus
        {
            public uint Length;
            public uint MemoryLoad;
            public ulong TotalPhysical;
            public ulong AvailablePhysical;
            public ulong TotalPageFile;
            public ulong AvailablePageFile;
            public ulong TotalVirtual;
            public ulong AvailableVirtual;
            public ulong AvailableExtendedVirtual;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MemoryCounters
        {
            public uint Size;
            public uint PageFaultCount;
            public UIntPtr PeakWorkingSetSize;
            public UIntPtr WorkingSetSize;
            public UIntPtr QuotaPeakPagedPoolUsage;
            public UIntPtr QuotaPagedPoolUsage;
            public UIntPtr QuotaPeakNonPagedPoolUsage;
            public UIntPtr QuotaNonPagedPoolUsage;
            public UIntPtr PagefileUsage;
            public UIntPtr PeakPagefileUsage;
            public UIntPtr PrivateUsage;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct IoCounters
        {
            public ulong ReadOperationCount;
            public ulong WriteOperationCount;
            public ulong OtherOperationCount;
            public ulong ReadTransferCount;
            public ulong WriteTransferCount;
            public ulong OtherTransferCount;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern ushort GetActiveProcessorGroupCount();

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetSystemTimes(out long idle, out long kernel, out long user);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true, EntryPoint = "GetDiskFreeSpaceExW")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetDiskFreeSpaceEx(string directory, out ulong freeToCaller, out ulong total, out ulong totalFree);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern SafeProcessHandle OpenProcess(uint access, [MarshalAs(UnmanagedType.Bool)] bool inherit, int pid);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern uint WaitForSingleObject(SafeProcessHandle handle, uint milliseconds);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetProcessTimes(SafeProcessHandle handle, out long creation, out long exit, out long kernel, out long user);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetExitCodeProcess(SafeProcessHandle handle, out uint code);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool K32GetProcessMemoryInfo(SafeProcessHandle handle, ref MemoryCounters counters, uint size);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetProcessIoCounters(SafeProcessHandle handle, out IoCounters counters);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetSystemTimeAdjustment(out uint adjustment, out uint increment, [MarshalAs(UnmanagedType.Bool)] out bool disabled);
    }
}
