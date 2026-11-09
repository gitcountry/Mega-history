//◆ Scope: Carries measured host values and original clock readings with explicit missing knowledge.
using System;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;

namespace Mega.TestExecution.Observes_HostMachine
{
    //◇ JustifyNonobviousChoice:
    //◇   Choice:     Append NotPresent after existing members.
    //◇   Because:    Their durable numeric values stay fixed.
    public enum ProcessState { Alive, Exited, Unknown, NotPresent }

    public sealed class ProcessStanding
    {
        //◆ Invariant:    SourceTime.ReceiptTick and Observed name the same finding and domain, even without source
        //◆               coordinates.
        //◆ BoundInference:
        //◆   From:       ExitCode disposition.
        //◆   Warrants:   Observed for a read exit code and Absent while Alive. Unavailable covers an unreadable
        //◆               code after Exited, Unknown standing or NotPresent.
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
        //◆ BoundInference:
        //◆   From:       Own process CPU share.
        //◆   Warrants:   Exact-process CPU delta divided by the same capacity delta as the machine sample.
        public Measured<double> CpuPercentOfMachine { get; }
        public Measured<TimeSpan> ProcessorTime { get; }
        //◆ BoundInference:
        //◆   From:       PrivateBytes.
        //◆   Warrants:   Windows private committed bytes.
        //◆   LeavesOpen: Working set.
        public Measured<long> PrivateBytes { get; }
        //◆ BoundInference:
        //◆   From:       Own process I/O.
        //◆   Warrants:   OS cumulative transfer bytes, Unavailable if unreadable.
        //◆   LeavesOpen: A rate, a machine total or a threshold.
        public Measured<long> IoReadBytes { get; }
        public Measured<long> IoWriteBytes { get; }
    }

    public sealed class MachineSample
    {
        public MachineSample(Measured<double> cpuPercent, Measured<TimeSpan> cpuBusyTime, Measured<TimeSpan> cpuCapacityTime, Measured<long> memoryInUseBytes, Measured<long> memoryAvailableBytes, Measured<long> freeDiskBytes, ImmutableArray<OwnProcessSample> own, ObservationTime observed)
        { CpuPercent = cpuPercent; CpuBusyTime = cpuBusyTime; CpuCapacityTime = cpuCapacityTime; MemoryInUseBytes = memoryInUseBytes; MemoryAvailableBytes = memoryAvailableBytes; FreeDiskBytes = freeDiskBytes; Own = own; Observed = observed; }
        public Measured<double> CpuPercent { get; }
        //◆ BoundInference:
        //◆   From:       Cumulative CPU times.
        //◆   Warrants:   Busy is kernel plus user minus idle. Capacity includes idle.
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
        //◆ Duty:
        //◆   Actor:      Sampling caller.
        //◆   Do:         Supply its own last successful sample, or null on its first read.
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
        //◆ Invariant:    The original raw timestamp serves elapsed checks on its own clock and is never serialized.
        public long Timestamp { get; }
        //◆ Invariant:    Persisted coordinates describe the same read. An unestablished domain stays unestablished.
        public ObservationTime Observed { get; }
    }
}
