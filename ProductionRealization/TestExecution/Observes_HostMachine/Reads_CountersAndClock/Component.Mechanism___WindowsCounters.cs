// ◆ Windows counter and clock reads; decides nothing.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;

namespace Mega.TestExecution.Observes_HostMachine.Reads_CountersAndClock
{
    internal sealed class WindowsCounters : IHostCounters
    {
        internal WindowsCounters(TimeProvider time) { throw new NotImplementedException(); }
        public CounterSnapshot ReadMachine(string storageRoot, MonotonicCut cut, CancellationToken cancellation) { throw new NotImplementedException(); }
        public ImmutableArray<ProcessCounter> ReadProcesses(ImmutableArray<ProcessRef> processes, MonotonicCut cut, CancellationToken cancellation) { throw new NotImplementedException(); }
        public RawClock ReadClock() { throw new NotImplementedException(); }
    }
}
