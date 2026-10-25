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
    //   ended nothing further is submitted, an opened process handle is still closed, and an unread process is Unknown.
    //   GetDiskFreeSpaceEx is the one storage call and may return late. Processes are opened with exactly
    //   PROCESS_QUERY_LIMITED_INFORMATION | SYNCHRONIZE: never terminate, write or read-memory rights.
    internal sealed class WindowsCounters : IHostCounters
    {
        private const uint QueryLimitedInformation = 0x1000;
        private const uint Synchronize = 0x00100000;
        private const uint WaitObject0 = 0;
        private const uint WaitTimeout = 0x102;
        private const long FileTimeEpochTicks = 504911232000000000L;
        private const int SystemTimeOfDayInformation = 3;
        private const string BootDomainPrefix = "windows-qpc-boot-";

        private readonly TimeProvider _time;

        internal WindowsCounters(TimeProvider time) { _time = time; }

        public CounterSnapshot ReadMachine(string storageRoot, MonotonicCut cut, CancellationToken cancellation)
        {
            bool cpuReadable = false, memoryReadable = false, diskReadable = false;
            long idle = 0, kernel = 0, user = 0, inUse = 0, available = 0, freeDisk = 0;
            if (Open(cut, cancellation)) cpuReadable = GetSystemTimes(out idle, out kernel, out user);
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
            return new CounterSnapshot(cpuReadable, new TimeSpan(idle), new TimeSpan(kernel + user), memoryReadable, inUse, available, diskReadable, freeDisk, Finding(cut, cancellation));
        }

        public ImmutableArray<ProcessCounter> ReadProcesses(ImmutableArray<ProcessRef> processes, MonotonicCut cut, CancellationToken cancellation)
        {
            ImmutableArray<ProcessCounter>.Builder rows = ImmutableArray.CreateBuilder<ProcessCounter>(processes.Length);
            for (int i = 0; i < processes.Length; i++) rows.Add(ReadProcess(processes[i], cut, cancellation));
            return rows.MoveToImmutable();
        }

        // [Constraint] the domain is named only when the TimeProvider's timestamp is the system performance counter:
        //   its frequency equals QueryPerformanceFrequency and the timestamp lies between two QueryPerformanceCounter
        //   reads taken around it. Any other provider's ticks get an empty domain.
        public RawClock ReadClock()
        {
            string domain = BootDomain();
            long counterBefore, counterAfter, counterFrequency;
            DateTimeOffset before = _time.GetUtcNow();
            bool counterRead = QueryPerformanceCounter(out counterBefore);
            long timestamp = _time.GetTimestamp();
            counterRead = QueryPerformanceCounter(out counterAfter) && counterRead;
            DateTimeOffset after = _time.GetUtcNow();
            bool performanceCounter = counterRead && QueryPerformanceFrequency(out counterFrequency) && counterFrequency == _time.TimestampFrequency && counterBefore <= timestamp && timestamp <= counterAfter;
            return new RawClock(before, timestamp, after, performanceCounter ? domain : "");
        }

        // [Constraint] a reading's finding clock: the native clock reads only while the original cut and token are
        //   open; otherwise just the TimeProvider's UTC and timestamp, with an empty domain.
        private RawClock Finding(MonotonicCut cut, CancellationToken cancellation)
        {
            if (Open(cut, cancellation)) return ReadClock();
            DateTimeOffset before = _time.GetUtcNow();
            long timestamp = _time.GetTimestamp();
            return new RawClock(before, timestamp, _time.GetUtcNow(), "");
        }

        // [Constraint] the exact process: opened, its creation time equal to the reference's start time, then a zero
        //   wait decides Alive (timeout) or Exited (signalled); anything unopenable, unreadable or mismatched is
        //   Unknown.
        //   Exit code and exit time are read only for an established exit; resource values are read independently.
        private ProcessCounter ReadProcess(ProcessRef process, MonotonicCut cut, CancellationToken cancellation)
        {
            ProcessState state = ProcessState.Unknown;
            bool processorReadable = false, memoryReadable = false, ioReadable = false, codeRead = false;
            long creation = 0, exit = 0, kernel = 0, user = 0, privateBytes = 0, ioRead = 0, ioWrite = 0;
            uint code = 0;
            long expectedCreation = process == null ? -1 : process.StartTime.UtcTicks - FileTimeEpochTicks;
            if (process != null && expectedCreation >= 0 && Open(cut, cancellation))
            {
                using (SafeProcessHandle handle = OpenProcess(QueryLimitedInformation | Synchronize, false, process.Pid))
                {
                    if (!handle.IsInvalid && Open(cut, cancellation))
                    {
                        uint wait = WaitForSingleObject(handle, 0);
                        if (Open(cut, cancellation) && GetProcessTimes(handle, out creation, out exit, out kernel, out user) && creation == expectedCreation)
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
            RawClock finding = Finding(cut, cancellation);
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

        // [Constraint] the source is NtQuerySystemInformation(SystemTimeOfDayInformation), the 48-byte layout
        //   BootTime, CurrentTime, TimeZoneBias, TimeZoneId, Reserved, BootTimeBias, SleepTimeBias (FILETIME units).
        //   The boot start is BootTime less BootTimeBias, the time-change correction the kernel has applied to
        //   BootTime. Any failure, other returned length or implausible value (a non-positive start, or a start after
        //   CurrentTime) leaves the domain empty. It names a boot, not a machine.
        private static string BootDomain()
        {
            TimeOfDay day;
            int returned;
            int length = Marshal.SizeOf(typeof(TimeOfDay));
            if (length != 48 || NtQuerySystemInformation(SystemTimeOfDayInformation, out day, length, out returned) != 0 || returned != length) return "";
            if (day.BootTimeBias > long.MaxValue) return "";
            long boot = day.BootTime - (long)day.BootTimeBias;
            if (boot <= 0 || boot > day.CurrentTime) return "";
            return BootDomainPrefix + boot.ToString(System.Globalization.CultureInfo.InvariantCulture);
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

        [StructLayout(LayoutKind.Sequential)]
        private struct TimeOfDay
        {
            public long BootTime;
            public long CurrentTime;
            public long TimeZoneBias;
            public uint TimeZoneId;
            public uint Reserved;
            public ulong BootTimeBias;
            public ulong SleepTimeBias;
        }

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

        [DllImport("kernel32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool QueryPerformanceCounter(out long counter);

        [DllImport("kernel32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool QueryPerformanceFrequency(out long frequency);

        [DllImport("ntdll.dll")]
        private static extern int NtQuerySystemInformation(int informationClass, out TimeOfDay information, int length, out int returned);
    }
}
