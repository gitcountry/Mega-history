// ◆ IHostObservation over the real host that answers ObserveProcesses as Unavailable while told to withhold it;
//   every other reading, and ObserveProcesses otherwise, is the real host's.
using System.Collections.Immutable;
using System.Threading;
using Mega.TestExecution.Observes_HostMachine;

namespace Mega.Tests.CooperationGuarantees
{
    internal sealed class WithheldProcessObservation : IHostObservation
    {
        private readonly IHostObservation _real;

        internal WithheldProcessObservation(IHostObservation real)
        {
            _real = real;
        }

        internal bool Withholding { get; set; }

        public ObserveProcessesResult ObserveProcesses(ObserveProcessesRequest request, CancellationToken cancellation)
        {
            if (Withholding) return new ObserveProcessesResult(ReadingStatus.Unavailable, ImmutableArray<ProcessStanding>.Empty);
            return _real.ObserveProcesses(request, cancellation);
        }

        public MachineSampleResult SampleMachine(MachineSampleRequest request, CancellationToken cancellation)
        {
            return _real.SampleMachine(request, cancellation);
        }

        public ClockReading ReadClock()
        {
            return _real.ReadClock();
        }
    }
}
