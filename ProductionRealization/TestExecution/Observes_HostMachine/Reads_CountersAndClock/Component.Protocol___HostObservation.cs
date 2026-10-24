// ◆ Preserves exact-identity process observations from its Port, derives resource samples and correlates the received
//   clock.
using System;
using System.Threading;

namespace Mega.TestExecution.Observes_HostMachine.Reads_CountersAndClock
{
    internal sealed class HostObservation : IHostObservation
    {
        // [Constraint] Owns: original-cut/token admission and final elapsed-first classification; exact requested
        //   observation membership; resource-interval derivation and clock-coordinate conversion. Process
        //   standing/source time are native observations, not decisions from resource counters. Preserve the port's
        //   SourceTime and Observed without relabelling either. A missing, duplicate or foreign port row makes the
        //   whole reading Unavailable; it never invents Exited. Consumers retaining first loss own deduplication; this
        //   reader makes no read-local cache and no durable state.
        internal HostObservation(IHostCounters counters, TimeProvider time) { throw new NotImplementedException(); }
        public ObserveProcessesResult ObserveProcesses(ObserveProcessesRequest request, CancellationToken cancellation) { throw new NotImplementedException(); }
        public MachineSampleResult SampleMachine(MachineSampleRequest request, CancellationToken cancellation) { throw new NotImplementedException(); }
        public ClockReading ReadClock() { throw new NotImplementedException(); }
    }
}
