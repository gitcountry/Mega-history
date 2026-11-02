//◆ Scripts the host-observation port this unit samples through, recording the exact request it received.
//◆ Best-known arts: scripted collaborator protocol; recorded actual arguments; refusing unscripted members.
//◇ Minimal sufficiency: only SampleMachine, the one member this unit reaches; no host counter claim at all.
using System;
using System.Collections.Generic;
using System.Threading;
using Mega.TestExecution.Observes_HostMachine;

namespace Mega.Tests.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    //◆ Records the storage root, previous sample and cut of every request, so a case can check that the
    //◆  sample was taken on the attempt's own scratch volume against this unit's own prior reading.
    internal sealed class HostObservationPort : IHostObservation
    {
        private readonly List<MachineSampleResult> _samples = new List<MachineSampleResult>();
        private Exception _sampleFault;

        internal int SampleCalls { get; private set; }
        internal string SampledRoot { get; private set; }
        internal MachineSample SampledPrevious { get; private set; }
        internal bool SampledOwnProcessesPresent { get; private set; }
        internal int SampledOwnProcessCount { get; private set; }

        //◆ One answer per later SampleMachine call, in the order the case adds them.
        internal void WillSample(MachineSampleResult answer) { _samples.Add(answer); }

        //◆ The next SampleMachine call escapes with exactly this fault, once.
        internal void WillFailSample(Exception thrown) { _sampleFault = thrown; }

        public MachineSampleResult SampleMachine(MachineSampleRequest request, CancellationToken cancellation)
        {
            SampleCalls++;
            SampledRoot = request == null ? null : request.StorageRoot;
            SampledPrevious = request == null ? null : request.Previous;
            SampledOwnProcessesPresent = request != null && !request.OwnProcesses.IsDefault;
            SampledOwnProcessCount = SampledOwnProcessesPresent ? request.OwnProcesses.Length : -1;
            if (_sampleFault != null)
            {
                Exception thrown = _sampleFault;
                _sampleFault = null;
                throw thrown;
            }
            if (_samples.Count == 0) throw new InvalidOperationException("this case scripted no machine sample");
            MachineSampleResult answer = _samples[0];
            _samples.RemoveAt(0);
            return answer;
        }

        public ObserveProcessesResult ObserveProcesses(ObserveProcessesRequest request, CancellationToken cancellation)
        {
            throw new InvalidOperationException("this unit observes no process through this port");
        }

        public ClockReading ReadClock()
        {
            throw new InvalidOperationException("this unit reads no clock through this port");
        }
    }
}
