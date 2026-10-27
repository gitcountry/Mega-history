// ◆ Process standings, bounded machine samples and one clock reading: its raw timestamp beside its persisted
//   observation, and no reading at all when no raw read was established.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;

namespace Mega.TestExecution.Observes_HostMachine
{
    // [Constraint] NotPresent is appended last so the existing members keep their values. It is knowledge, not an
    //   event: no process holds the requested exact identity now. It asserts no prior existence, exit, exit code,
    //   occurrence time or cause, and is never read as Exited.
    public enum ProcessState { Alive, Exited, Unknown, NotPresent }

    public sealed class ProcessStanding
    {
        // [Constraint] State is the exact identity's observed standing, never inferred from counter readability or a
        //   disconnect. ExitCode is Observed only when read for an established exit, Absent while alive, Unavailable
        //   when unestablished or NotPresent. SourceTime describes the exit occurrence only when independently
        //   established in its stated clock coordinates and uncertainty; otherwise source coordinates and UTC are
        //   Unavailable, NotPresent included: nonpresence carries no occurrence. Observed is
        //   this reading's finding/receipt, not the occurrence. SourceTime.ReceiptTick is this same port finding
        //   (Observed.ReceiptTick, in the same domain), even when its source is unavailable. Its source/UTC coordinates
        //   describe the occurrence; Observed describes the finding. Callers retaining first-observed loss keep the
        //   first such finding, not a later poll's time.
        public ProcessStanding(ProcessRef process, ProcessState state, Measured<int> exitCode, ObservationTime sourceTime, ObservationTime observed)
        { Process = process; State = state; ExitCode = exitCode; SourceTime = sourceTime; Observed = observed; }
        public ProcessRef Process { get; }
        public ProcessState State { get; }
        public Measured<int> ExitCode { get; }
        public ObservationTime SourceTime { get; }
        public ObservationTime Observed { get; }
    }

    public sealed class ObserveProcessesRequest
    {
        public ObserveProcessesRequest(ImmutableArray<ProcessRef> processes, MonotonicCut cut) { Processes = processes; Cut = cut; }
        public ImmutableArray<ProcessRef> Processes { get; }
        public MonotonicCut Cut { get; }
    }

    public enum ReadingStatus { Found, Expired, Cancelled, Unavailable }

    public sealed class ObserveProcessesResult
    {
        public ObserveProcessesResult(ReadingStatus status, ImmutableArray<ProcessStanding> standings) { Status = status; Standings = standings; }
        public ReadingStatus Status { get; }
        public ImmutableArray<ProcessStanding> Standings { get; }
    }

    public sealed class OwnProcessSample
    {
        public OwnProcessSample(ProcessRef process, Measured<double> cpuPercentOfMachine, Measured<TimeSpan> processorTime, Measured<long> privateBytes, Measured<long> ioReadBytes, Measured<long> ioWriteBytes)
        { Process = process; CpuPercentOfMachine = cpuPercentOfMachine; ProcessorTime = processorTime; PrivateBytes = privateBytes; IoReadBytes = ioReadBytes; IoWriteBytes = ioWriteBytes; }
        public ProcessRef Process { get; }
        // [Constraint] this process's share of the whole machine's processor capacity over the sample's CPU interval
        //   (the same interval as MachineSample.CpuPercent): ΔProcessorTime / ΔCpuCapacityTime x 100, so 0..100
        //   whatever the core count. Unavailable for the first sample of an interval, when the process was not in the
        //   previous sample with the same identity, or when either input is Unavailable.
        public Measured<double> CpuPercentOfMachine { get; }
        // [Constraint] cumulative kernel plus user processor time of all the process's threads since it started; the
        //   raw input of the next interval.
        public Measured<TimeSpan> ProcessorTime { get; }
        // [Constraint] the process's private committed memory in bytes (Windows PrivateUsage): memory only this process
        //   holds. Working set is not recorded.
        public Measured<long> PrivateBytes { get; }
        // [Constraint] cumulative bytes the process has read and written since it started, as the OS reports them;
        //   Unavailable when unreadable. Kept because they were already recorded (REQ-016 O75); no rate, machine-wide
        //   I/O or threshold is derived here.
        public Measured<long> IoReadBytes { get; }
        public Measured<long> IoWriteBytes { get; }
    }

    public sealed class MachineSample
    {
        public MachineSample(Measured<double> cpuPercent, Measured<TimeSpan> cpuBusyTime, Measured<TimeSpan> cpuCapacityTime, Measured<long> memoryInUseBytes, Measured<long> memoryAvailableBytes, Measured<long> freeDiskBytes, ImmutableArray<OwnProcessSample> own, ObservationTime observed)
        { CpuPercent = cpuPercent; CpuBusyTime = cpuBusyTime; CpuCapacityTime = cpuCapacityTime; MemoryInUseBytes = memoryInUseBytes; MemoryAvailableBytes = memoryAvailableBytes; FreeDiskBytes = freeDiskBytes; Own = own; Observed = observed; }
        // [Constraint] the busy share of all logical processors over the CPU interval, which runs from the request's
        //   Previous sample to this one: ΔCpuBusyTime / ΔCpuCapacityTime x 100. Unavailable with no Previous, another
        //   clock domain, an Unavailable input, a counter that went backwards or no capacity elapsed. Every consumer
        //   (the series, encoding admission) reads this same interval.
        public Measured<double> CpuPercent { get; }
        // [Constraint] cumulative processor time summed over all logical processors since boot: busy (kernel plus user
        //   minus idle) and capacity (kernel plus user, idle included); the raw inputs of the next interval.
        public Measured<TimeSpan> CpuBusyTime { get; }
        public Measured<TimeSpan> CpuCapacityTime { get; }
        public Measured<long> MemoryInUseBytes { get; }
        public Measured<long> MemoryAvailableBytes { get; }
        public Measured<long> FreeDiskBytes { get; }
        public ImmutableArray<OwnProcessSample> Own { get; }
        public ObservationTime Observed { get; }
    }

    public sealed class MachineSampleRequest
    {
        public MachineSampleRequest(string storageRoot, ImmutableArray<ProcessRef> ownProcesses, MachineSample previous, MonotonicCut cut) { StorageRoot = storageRoot; OwnProcesses = ownProcesses; Previous = previous; Cut = cut; }
        public string StorageRoot { get; }
        public ImmutableArray<ProcessRef> OwnProcesses { get; }
        // [Constraint] the caller's own last successful sample, which opens this sample's CPU interval; null for a
        //   caller's first sample. Each caller keeps its own, so two callers never shorten each other's interval.
        public MachineSample Previous { get; }
        public MonotonicCut Cut { get; }
    }

    public sealed class MachineSampleResult
    {
        public MachineSampleResult(ReadingStatus status, MachineSample sample) { Status = status; Sample = sample; }
        public ReadingStatus Status { get; }
        public MachineSample Sample { get; }
    }

    public sealed class ClockReading
    {
        public ClockReading(long timestamp, ObservationTime observed) { Timestamp = timestamp; Observed = observed; }
        // [Constraint] the raw timestamp of this reading, from the process's one TimeProvider: the input of
        //   TimeProvider.GetElapsedTime against a MonotonicCut's EntryTimestamp, so one reading both decides
        //   elapsed-first and is persisted (Observed). Process-local: never serialized, never derived back from
        //   Observed's ticks, and meaningless to another process. Always the actual timestamp of an established read:
        //   without one there is no ClockReading (ReadClock answers null), never one with a made-up timestamp.
        public long Timestamp { get; }
        // [Constraint] the persisted observation of this same reading, a finding: ReceiptTick is Timestamp converted
        //   once to persisted units, Precision never finer than one unit or one timestamp period, no source time, and
        //   UTC the read's before/after bracket, Unavailable when a backward or discontinuous step is detected inside
        //   the read. ClockDomain is the producing clock context: "mega-clock-" and the namespace the process entry
        //   acquired for its one TimeProvider (HostMachineOptions); every tick stamped with that TimeProvider in this
        //   process run is in this domain, and only those: an independently started process has another. A reading
        //   whose received domain is unestablished (null or empty) keeps it exactly so: no domain is substituted and
        //   no other reading taken, Timestamp, ReceiptTick and the UTC bracket stay this reading's, and no consumer
        //   compares that domain as established.
        public ObservationTime Observed { get; }
    }
}
