// ◆ Closed values for HostObservation's own cases: exact process references, port rows, machine readings and clocks.
using System;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecution.Observes_HostMachine.Reads_CountersAndClock;

namespace Mega.Tests.TestExecution.Observes_HostMachine.Reads_CountersAndClock
{
    internal static class HostSpecimen
    {
        internal const string Domain = "windows-qpc-boot-133000000000000000";
        internal static readonly DateTimeOffset Boot = new DateTimeOffset(2026, 10, 1, 8, 0, 0, TimeSpan.Zero);
        internal static readonly DateTimeOffset Now = new DateTimeOffset(2026, 10, 24, 12, 0, 0, TimeSpan.Zero);

        internal static readonly OwnedScope Scope = new OwnedScope("scope-1", OwnedScopeKind.Execution);

        internal static ProcessRef Process(int pid, int startSecond) { return new ProcessRef(pid, new DateTimeOffset(2026, 10, 24, 11, 0, startSecond, TimeSpan.Zero), Scope); }

        internal static RawClock Clock(long timestamp) { return new RawClock(Now, timestamp, Now, Domain, Boot); }

        internal static ObservationTime Finding(long tick) { return new ObservationTime(Domain, false, 0, tick, Disposition.Observed, Now, Now, TimeShape.Point, new TimeSpan(1)); }

        internal static ProcessStanding Standing(ProcessRef process, ProcessState state, long tick)
        {
            Disposition code = state == ProcessState.Alive ? Disposition.Absent : Disposition.Unavailable;
            return new ProcessStanding(process, state, new Measured<int>(code, 0), Finding(tick), Finding(tick));
        }

        internal static ProcessCounter Row(ProcessRef process, ProcessState state, TimeSpan processorTime)
        {
            return new ProcessCounter(Standing(process, state, 5), true, processorTime, true, 4096, true, 100, 200);
        }

        internal static CounterSnapshot Machine(TimeSpan idle, TimeSpan capacity, long timestamp)
        {
            return new CounterSnapshot(true, idle, capacity, true, 6000, 2000, true, 50000, Clock(timestamp));
        }
    }
}
