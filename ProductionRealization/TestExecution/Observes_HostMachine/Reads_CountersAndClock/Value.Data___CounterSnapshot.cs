//◆ Unit-internal raw readings.
using System;
using Mega.TestExecution.Controls_OwnedProcesses;

namespace Mega.TestExecution.Observes_HostMachine.Reads_CountersAndClock
{
    internal sealed class CounterSnapshot
    {
        internal CounterSnapshot(bool cpuReadable, TimeSpan idleTime, TimeSpan capacityTime, bool memoryReadable, long memoryInUse, long memoryAvailable, bool diskReadable, long freeDisk, RawClock clock)
        { CpuReadable = cpuReadable; IdleTime = idleTime; CapacityTime = capacityTime; MemoryReadable = memoryReadable; MemoryInUse = memoryInUse; MemoryAvailable = memoryAvailable; DiskReadable = diskReadable; FreeDisk = freeDisk; Clock = clock; }
        //◆ GetSystemTimes summed over all logical processors since boot: idle, and capacity as kernel plus
        //◆  user (Windows kernel time includes idle). CpuReadable is false when they could not be read, and also when
        //◆  the host's one active processor group was not established (several groups, or the count unreadable),
        //◆  because the times would then cover only a part of the machine.
        internal bool CpuReadable { get; }
        internal TimeSpan IdleTime { get; }
        internal TimeSpan CapacityTime { get; }
        //◆ GlobalMemoryStatusEx physical memory: in use is total minus available. MemoryReadable is false
        //◆  when it could not be read.
        internal bool MemoryReadable { get; }
        internal long MemoryInUse { get; }
        internal long MemoryAvailable { get; }
        //◆ GetDiskFreeSpaceEx bytes free to the caller on the storage root's volume; DiskReadable is false
        //◆  when it could not be read or was not submitted.
        internal bool DiskReadable { get; }
        internal long FreeDisk { get; }
        //◆ the clock read when the machine reading finished; it timestamps the sample.
        internal RawClock Clock { get; }
    }

    internal sealed class ProcessCounter
    {
        //◆ one shared observation shape on the raw port and public answer, so raw input cannot collapse
        //◆  Unknown into false/Exited or lose exit-source availability. Resource readability is independent of this
        //◆  standing.
        internal ProcessCounter(ProcessStanding standing, bool processorReadable, TimeSpan processorTime, bool memoryReadable, long privateBytes, bool ioReadable, long ioReadBytes, long ioWriteBytes)
        { Standing = standing; ProcessorReadable = processorReadable; ProcessorTime = processorTime; MemoryReadable = memoryReadable; PrivateBytes = privateBytes; IoReadable = ioReadable; IoReadBytes = ioReadBytes; IoWriteBytes = ioWriteBytes; }
        internal ProcessStanding Standing { get; }
        //◆ GetProcessTimes kernel plus user time for the exact process (PID and start time validated) and
        //◆  PROCESS_MEMORY_COUNTERS_EX.PrivateUsage; each flag is false when its value could not be read.
        internal bool ProcessorReadable { get; }
        internal TimeSpan ProcessorTime { get; }
        internal bool MemoryReadable { get; }
        internal long PrivateBytes { get; }
        //◆ the OS cumulative read and write transfer byte counts for the exact process
        //◆  (GetProcessIoCounters after the PID and start time were validated); IoReadable is false when they could not
        //◆  be read.
        internal bool IoReadable { get; }
        internal long IoReadBytes { get; }
        internal long IoWriteBytes { get; }
    }

    internal sealed class RawClock
    {
        internal RawClock(DateTimeOffset utcBefore, long timestamp, DateTimeOffset utcAfter, string clockDomain)
        { UtcBefore = utcBefore; Timestamp = timestamp; UtcAfter = utcAfter; ClockDomain = clockDomain; }
        //◆ the system UTC read just before and just after Timestamp, in that order.
        internal DateTimeOffset UtcBefore { get; }
        //◆ the process TimeProvider's raw timestamp; converted only with that TimeProvider's frequency
        //◆  (ObservedDuration).
        internal long Timestamp { get; }
        internal DateTimeOffset UtcAfter { get; }
        //◆ the producing clock context's domain of Timestamp; null or empty when that context is not
        //◆  established, passed on unchanged.
        internal string ClockDomain { get; }
    }
}
