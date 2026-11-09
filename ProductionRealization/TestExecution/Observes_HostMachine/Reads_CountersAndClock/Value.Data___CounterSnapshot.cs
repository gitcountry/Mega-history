//◆ Scope: Unit-internal raw readings.
using System;

namespace Mega.TestExecution.Observes_HostMachine.Reads_CountersAndClock
{
    internal sealed class CounterSnapshot
    {
        internal CounterSnapshot(bool cpuReadable, TimeSpan idleTime, TimeSpan capacityTime, bool memoryReadable, long memoryInUse, long memoryAvailable, bool diskReadable, long freeDisk, RawClock clock)
        { CpuReadable = cpuReadable; IdleTime = idleTime; CapacityTime = capacityTime; MemoryReadable = memoryReadable; MemoryInUse = memoryInUse; MemoryAvailable = memoryAvailable; DiskReadable = diskReadable; FreeDisk = freeDisk; Clock = clock; }
        //◆ BoundInference:
        //◆   From:       CpuReadable.
        //◆   Warrants:   Readable idle and total capacity from the machine’s single active group.
        internal bool CpuReadable { get; }
        internal TimeSpan IdleTime { get; }
        internal TimeSpan CapacityTime { get; }
        internal bool MemoryReadable { get; }
        internal long MemoryInUse { get; }
        internal long MemoryAvailable { get; }
        //◆ BoundInference:
        //◆   From:       Readable disk bytes.
        //◆   Warrants:   Free bytes available to the caller on the storage root’s volume.
        internal bool DiskReadable { get; }
        internal long FreeDisk { get; }
        internal RawClock Clock { get; }
    }

    internal sealed class ProcessCounter
    {
        internal ProcessCounter(ProcessStanding standing, bool processorReadable, TimeSpan processorTime, bool memoryReadable, long privateBytes, bool ioReadable, long ioReadBytes, long ioWriteBytes)
        { Standing = standing; ProcessorReadable = processorReadable; ProcessorTime = processorTime; MemoryReadable = memoryReadable; PrivateBytes = privateBytes; IoReadable = ioReadable; IoReadBytes = ioReadBytes; IoWriteBytes = ioWriteBytes; }
        internal ProcessStanding Standing { get; }
        //◆ BoundInference:
        //◆   From:       Readable process totals.
        //◆   Warrants:   Kernel plus user time and Windows PrivateUsage after exact identity validation.
        internal bool ProcessorReadable { get; }
        internal TimeSpan ProcessorTime { get; }
        internal bool MemoryReadable { get; }
        internal long PrivateBytes { get; }
        //◆ BoundInference:
        //◆   From:       Readable I/O.
        //◆   Warrants:   The exact process’s cumulative OS read and write transfer bytes.
        internal bool IoReadable { get; }
        internal long IoReadBytes { get; }
        internal long IoWriteBytes { get; }
    }

    internal sealed class RawClock
    {
        internal RawClock(DateTimeOffset utcBefore, long timestamp, DateTimeOffset utcAfter, string clockDomain)
        { UtcBefore = utcBefore; Timestamp = timestamp; UtcAfter = utcAfter; ClockDomain = clockDomain; }
        internal DateTimeOffset UtcBefore { get; }
        internal long Timestamp { get; }
        internal DateTimeOffset UtcAfter { get; }
        internal string ClockDomain { get; }
    }
}
