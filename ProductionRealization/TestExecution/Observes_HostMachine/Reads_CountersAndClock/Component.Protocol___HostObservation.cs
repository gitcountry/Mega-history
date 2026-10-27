// ◆ Preserves exact-identity process observations from its Port, derives resource samples and correlates the received
//   clock.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Controls_OwnedProcesses;

namespace Mega.TestExecution.Observes_HostMachine.Reads_CountersAndClock
{
    internal sealed class HostObservation : IHostObservation
    {
        private readonly IHostCounters _counters;
        private readonly TimeProvider _time;

        // [Constraint] Owns: original-cut/token admission and final elapsed-first classification; exact requested
        //   observation membership; resource-interval derivation (ResourceInterval) and clock-coordinate conversion
        //   (ClockCoordinates). Process standing/source time are native observations, not decisions from resource
        //   counters. Preserve the port's SourceTime and Observed without relabelling either. A missing, duplicate or
        //   foreign port row makes the whole reading Unavailable; it never invents Exited. Consumers retaining first
        //   loss own deduplication; this reader makes no read-local cache and no durable state.
        internal HostObservation(IHostCounters counters, TimeProvider time) { _counters = counters; _time = time; }

        public ObserveProcessesResult ObserveProcesses(ObserveProcessesRequest request, CancellationToken cancellation)
        {
            if (request == null || request.Processes.IsDefault) return new ObserveProcessesResult(ReadingStatus.Unavailable, ImmutableArray<ProcessStanding>.Empty);
            CutEnd before = End(request.Cut, cancellation);
            if (before != CutEnd.None) return new ObserveProcessesResult(Status(before), ImmutableArray<ProcessStanding>.Empty);
            ImmutableArray<ProcessCounter> rows = _counters.ReadProcesses(request.Processes, request.Cut, cancellation);
            CutEnd after = End(request.Cut, cancellation);
            if (after != CutEnd.None) return new ObserveProcessesResult(Status(after), ImmutableArray<ProcessStanding>.Empty);
            if (!Matches(request.Processes, rows)) return new ObserveProcessesResult(ReadingStatus.Unavailable, ImmutableArray<ProcessStanding>.Empty);
            ProcessStanding[] standings = new ProcessStanding[rows.Length];
            for (int i = 0; i < rows.Length; i++) standings[i] = rows[i].Standing;
            return new ObserveProcessesResult(ReadingStatus.Found, ImmutableArray.Create(standings));
        }

        public MachineSampleResult SampleMachine(MachineSampleRequest request, CancellationToken cancellation)
        {
            if (request == null || request.OwnProcesses.IsDefault) return new MachineSampleResult(ReadingStatus.Unavailable, null);
            CutEnd before = End(request.Cut, cancellation);
            if (before != CutEnd.None) return new MachineSampleResult(Status(before), null);
            CounterSnapshot machine = _counters.ReadMachine(request.StorageRoot, request.Cut, cancellation);
            CutEnd between = End(request.Cut, cancellation);
            if (between != CutEnd.None) return new MachineSampleResult(Status(between), null);
            ImmutableArray<ProcessCounter> own = _counters.ReadProcesses(request.OwnProcesses, request.Cut, cancellation);
            CutEnd after = End(request.Cut, cancellation);
            if (after != CutEnd.None) return new MachineSampleResult(Status(after), null);
            if (machine == null || machine.Clock == null || !Matches(request.OwnProcesses, own)) return new MachineSampleResult(ReadingStatus.Unavailable, null);

            long frequency = _time.TimestampFrequency;
            ObservationTime observed = ClockCoordinates.Finding(machine.Clock, frequency);
            Measured<TimeSpan> busy = machine.CpuReadable ? Observed(machine.CapacityTime - machine.IdleTime) : UnavailableTime();
            Measured<TimeSpan> capacity = machine.CpuReadable ? Observed(machine.CapacityTime) : UnavailableTime();
            MachineSample previous = request.Previous;
            string domainBefore = previous == null || previous.Observed == null ? null : previous.Observed.ClockDomain;
            Measured<double> cpu = previous == null ? UnavailableShare() : ResourceInterval.Share(domainBefore, observed.ClockDomain, previous.CpuBusyTime, busy, previous.CpuCapacityTime, capacity);

            OwnProcessSample[] samples = new OwnProcessSample[own.Length];
            for (int i = 0; i < own.Length; i++)
            {
                ProcessCounter row = own[i];
                Measured<TimeSpan> processor = row.ProcessorReadable ? Observed(row.ProcessorTime) : UnavailableTime();
                OwnProcessSample earlier = Find(previous, row.Standing.Process);
                Measured<double> share = earlier == null ? UnavailableShare() : ResourceInterval.Share(domainBefore, observed.ClockDomain, earlier.ProcessorTime, processor, previous.CpuCapacityTime, capacity);
                samples[i] = new OwnProcessSample(row.Standing.Process, share, processor,
                    row.MemoryReadable ? Observed(row.PrivateBytes) : UnavailableCount(),
                    row.IoReadable ? Observed(row.IoReadBytes) : UnavailableCount(),
                    row.IoReadable ? Observed(row.IoWriteBytes) : UnavailableCount());
            }
            var sample = new MachineSample(cpu, busy, capacity,
                machine.MemoryReadable ? Observed(machine.MemoryInUse) : UnavailableCount(),
                machine.MemoryReadable ? Observed(machine.MemoryAvailable) : UnavailableCount(),
                machine.DiskReadable ? Observed(machine.FreeDisk) : UnavailableCount(),
                ImmutableArray.Create(samples), observed);
            return new MachineSampleResult(ReadingStatus.Found, sample);
        }

        // [Constraint] no raw reading established: null, never a reading with a substituted timestamp or domain.
        public ClockReading ReadClock()
        {
            RawClock clock = _counters.ReadClock();
            if (clock == null) return null;
            return new ClockReading(clock.Timestamp, ClockCoordinates.Finding(clock, _time.TimestampFrequency));
        }

        // [Constraint] exactly one row per requested process, in request order, each naming that exact process (PID and
        //   start time).
        private static bool Matches(ImmutableArray<ProcessRef> requested, ImmutableArray<ProcessCounter> rows)
        {
            if (rows.IsDefault || rows.Length != requested.Length) return false;
            for (int i = 0; i < rows.Length; i++)
            {
                ProcessCounter row = rows[i];
                if (row == null || row.Standing == null || !Same(requested[i], row.Standing.Process)) return false;
            }
            return true;
        }

        private static OwnProcessSample Find(MachineSample previous, ProcessRef process)
        {
            if (previous == null || previous.Own.IsDefault) return null;
            for (int i = 0; i < previous.Own.Length; i++)
            {
                OwnProcessSample candidate = previous.Own[i];
                if (candidate != null && Same(candidate.Process, process)) return candidate;
            }
            return null;
        }

        private static bool Same(ProcessRef first, ProcessRef second)
        {
            return first != null && second != null && first.Pid == second.Pid && first.StartTime.UtcTicks == second.StartTime.UtcTicks;
        }

        private CutEnd End(MonotonicCut cut, CancellationToken cancellation)
        {
            return cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
        }

        private static ReadingStatus Status(CutEnd end) { return end == CutEnd.Withdrawn ? ReadingStatus.Cancelled : ReadingStatus.Expired; }

        private static Measured<TimeSpan> Observed(TimeSpan value) { return new Measured<TimeSpan>(Disposition.Observed, value); }

        private static Measured<long> Observed(long value) { return new Measured<long>(Disposition.Observed, value); }

        private static Measured<TimeSpan> UnavailableTime() { return new Measured<TimeSpan>(Disposition.Unavailable, TimeSpan.Zero); }

        private static Measured<long> UnavailableCount() { return new Measured<long>(Disposition.Unavailable, 0); }

        private static Measured<double> UnavailableShare() { return new Measured<double>(Disposition.Unavailable, 0); }
    }
}
