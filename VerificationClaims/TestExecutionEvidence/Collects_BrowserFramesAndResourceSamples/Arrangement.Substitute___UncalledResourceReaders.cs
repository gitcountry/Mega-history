// ◆ Host and owned-process readers that must stay uncalled: these cases start the series with a lapsed execution cut,
//   so no tick and no reading is admitted.
using System;
using System.Threading;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Observes_HostMachine;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples
{
    internal sealed class UncalledHostObservation : IHostObservation
    {
        public ObserveProcessesResult ObserveProcesses(ObserveProcessesRequest request, CancellationToken cancellation) { throw new InvalidOperationException("no process observation is admitted"); }
        public MachineSampleResult SampleMachine(MachineSampleRequest request, CancellationToken cancellation) { throw new InvalidOperationException("no tick is admitted"); }
        public ClockReading ReadClock() { throw new InvalidOperationException("no clock reading is admitted"); }
    }

    internal sealed class UncalledOwnedProcesses : IOwnedProcessRead
    {
        public OwnedMembers ReadMembers(OwnedScope scope) { throw new InvalidOperationException("no tick is admitted"); }
    }
}
