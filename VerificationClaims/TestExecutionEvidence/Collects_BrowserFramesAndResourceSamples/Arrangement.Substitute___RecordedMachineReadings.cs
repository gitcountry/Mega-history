// ◆ Observes the real host reader's successful sample values without changing its requests, answers or timing, so
//   the Pair can compare actual producer data with durable inventory read-back.
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.TestExecution.Observes_HostMachine;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples
{
    internal sealed class RecordedMachineReadings : IHostObservation
    {
        private readonly IHostObservation _actual;
        private readonly object _gate = new object();
        private readonly List<MachineSample> _samples = new List<MachineSample>();

        internal RecordedMachineReadings(IHostObservation actual) { _actual = actual; }
        internal ImmutableArray<MachineSample> Samples { get { lock (_gate) return ImmutableArray.CreateRange(_samples); } }
        public MachineSampleResult SampleMachine(MachineSampleRequest request, CancellationToken cancellation)
        {
            MachineSampleResult result = _actual.SampleMachine(request, cancellation);
            if (result != null && result.Status == ReadingStatus.Found && result.Sample != null)
                lock (_gate) _samples.Add(result.Sample);
            return result;
        }
        public ObserveProcessesResult ObserveProcesses(ObserveProcessesRequest request, CancellationToken cancellation) { return _actual.ObserveProcesses(request, cancellation); }
        public ClockReading ReadClock() { return _actual.ReadClock(); }
    }
}
