// ◆ Consumer-local controlled process standings; the other observation operations are outside recovery's use.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.TestExecution.Observes_HostMachine;

namespace Mega.Tests.TestExecution.Settles_ExecutionObligations.Reconciles_ExecutionsAsLaterWriter
{
    internal sealed class ScriptedHostObservation : IHostObservation
    {
        private readonly NeighbourCalls _calls;
        internal ScriptedHostObservation(NeighbourCalls calls) { _calls = calls; }
        internal Func<ObserveProcessesRequest, ObserveProcessesResult> OnObserve { get; set; } = request => new ObserveProcessesResult(ReadingStatus.Unavailable, ImmutableArray<ProcessStanding>.Empty);
        public ObserveProcessesResult ObserveProcesses(ObserveProcessesRequest request, CancellationToken cancellation) { _calls.Add("ObserveProcesses", request, cancellation); return OnObserve(request); }
        public MachineSampleResult SampleMachine(MachineSampleRequest request, CancellationToken cancellation) { throw new InvalidOperationException("Recovery does not sample resources"); }
        public ClockReading ReadClock() { throw new InvalidOperationException("Recovery does not invent process timing"); }
    }
}
