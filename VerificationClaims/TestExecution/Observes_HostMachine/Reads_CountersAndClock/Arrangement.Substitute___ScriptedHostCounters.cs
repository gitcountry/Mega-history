//◆ Scope:        Supplies case-selected counter rows, machine/clock readings and optional post-return stimuli.
//◆ Best-known arts: coherent native-port substitute.
//◇ Minimal sufficiency: no real machine facts or timing conclusions are invented.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Observes_HostMachine.Reads_CountersAndClock;

namespace Mega.Tests.TestExecution.Observes_HostMachine.Reads_CountersAndClock
{
    //◆ Invariant:    A post-read stimulus runs before return without changing the selected answer.
    internal sealed class ScriptedHostCounters : IHostCounters
    {
        internal CounterSnapshot Machine { get; set; }
        internal Func<ImmutableArray<ProcessRef>, ImmutableArray<ProcessCounter>> Processes { get; set; }
        internal RawClock Clock { get; set; }
        internal Action AfterReadMachine { get; set; }
        internal Action AfterReadProcesses { get; set; }
        internal int MachineReads { get; private set; }
        internal int ProcessReads { get; private set; }

        public CounterSnapshot ReadMachine(string storageRoot, MonotonicCut cut, CancellationToken cancellation)
        {
            MachineReads++;
            CounterSnapshot answer = Machine;
            Action after = AfterReadMachine;
            if (after != null) after();
            return answer;
        }

        public ImmutableArray<ProcessCounter> ReadProcesses(ImmutableArray<ProcessRef> processes, MonotonicCut cut, CancellationToken cancellation)
        {
            ProcessReads++;
            ImmutableArray<ProcessCounter> answer = Processes(processes);
            Action after = AfterReadProcesses;
            if (after != null) after();
            return answer;
        }

        public RawClock ReadClock() { return Clock; }
    }
}
