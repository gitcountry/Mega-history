// ◆ Unit-internal raw readings.
using System;
using Mega.TestExecution.Controls_OwnedProcesses;

namespace Mega.TestExecution.Observes_HostMachine.Reads_CountersAndClock
{
    internal sealed class CounterSnapshot
    {
        internal CounterSnapshot(bool valid, TimeSpan idleTime, TimeSpan capacityTime, long memoryInUse, long memoryAvailable, long freeDisk, long timestamp)
        { Valid = valid; IdleTime = idleTime; CapacityTime = capacityTime; MemoryInUse = memoryInUse; MemoryAvailable = memoryAvailable; FreeDisk = freeDisk; Timestamp = timestamp; }
        internal bool Valid { get; }
        // [Constraint] GetSystemTimes summed over all logical processors since boot: idle, and capacity as kernel plus
        //   user (Windows kernel time includes idle).
        internal TimeSpan IdleTime { get; }
        internal TimeSpan CapacityTime { get; }
        internal long MemoryInUse { get; }
        internal long MemoryAvailable { get; }
        internal long FreeDisk { get; }
        // [Constraint] the process TimeProvider's raw timestamp when the reading was taken; converted only through
        //   ObservedDuration.
        internal long Timestamp { get; }
    }

    internal sealed class ProcessCounter
    {
        // [Constraint] one shared observation shape on the raw port and public answer, so raw input cannot collapse
        //   Unknown into false/Exited or lose exit-source availability. Resource readability is independent of this
        //   standing.
        internal ProcessCounter(ProcessStanding standing, bool processorReadable, TimeSpan processorTime, bool memoryReadable, long privateBytes, bool ioReadable, long ioReadBytes, long ioWriteBytes)
        { Standing = standing; ProcessorReadable = processorReadable; ProcessorTime = processorTime; MemoryReadable = memoryReadable; PrivateBytes = privateBytes; IoReadable = ioReadable; IoReadBytes = ioReadBytes; IoWriteBytes = ioWriteBytes; }
        internal ProcessStanding Standing { get; }
        // [Constraint] GetProcessTimes kernel plus user time for the exact process (PID and start time validated) and
        //   PROCESS_MEMORY_COUNTERS_EX.PrivateUsage; each flag is false when its value could not be read.
        internal bool ProcessorReadable { get; }
        internal TimeSpan ProcessorTime { get; }
        internal bool MemoryReadable { get; }
        internal long PrivateBytes { get; }
        // [Constraint] the OS cumulative read and write transfer byte counts for the exact process
        //   (GetProcessIoCounters after the PID and start time were validated); IoReadable is false when they could not
        //   be read.
        internal bool IoReadable { get; }
        internal long IoReadBytes { get; }
        internal long IoWriteBytes { get; }
    }

    internal sealed class RawClock
    {
        internal RawClock(DateTimeOffset utc, long timestamp, string bootDomain) { Utc = utc; Timestamp = timestamp; BootDomain = bootDomain; }
        internal DateTimeOffset Utc { get; }
        // [Constraint] the process TimeProvider's raw timestamp; HostObservation converts it with that TimeProvider's
        //   frequency.
        internal long Timestamp { get; }
        internal string BootDomain { get; }
    }
}
