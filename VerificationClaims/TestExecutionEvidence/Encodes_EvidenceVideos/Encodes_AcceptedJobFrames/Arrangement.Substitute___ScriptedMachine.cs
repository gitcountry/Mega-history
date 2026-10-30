// ◆ A scripted host observation for EncodingAttempt: machine samples and clock readings chosen by the case, with
//   every sample request kept.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Observes_HostMachine;

namespace Mega.Tests.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    // [Constraint] SampleMachine answers a queued status (Found unless queued otherwise); a Found sample is a new
    //   instance each time, so a case can tell which sample was handed back as Previous. ReadClock answers a reading at
    //   the next receipt tick (100, 200, ...) unless ClockAbsent, when it answers null as an unestablished read does.
    //   ObserveProcesses is never EncodingAttempt's and fails the case if reached.
    internal sealed class ScriptedMachine : IHostObservation
    {
        internal const string Domain = "mega-clock-attempt";
        private readonly object _gate = new object();
        private readonly List<MachineSampleRequest> _requests = new List<MachineSampleRequest>();
        private readonly List<MachineSample> _samples = new List<MachineSample>();
        private long _tick;

        internal Queue<ReadingStatus> Statuses { get; } = new Queue<ReadingStatus>();
        internal bool ClockAbsent { get; set; }

        // [Constraint] When set, a Found sample's free disk is this reading of the request's StorageRoot (a case gives
        //   EncoderScratchSetup.FreeDisk, this host's actual call); otherwise it is Observed long.MaxValue.
        internal Func<string, Measured<long>> DiskAt { get; set; }

        internal MachineSampleRequest[] Requests()
        {
            lock (_gate) return _requests.ToArray();
        }

        internal MachineSample[] Samples()
        {
            lock (_gate) return _samples.ToArray();
        }

        public MachineSampleResult SampleMachine(MachineSampleRequest request, CancellationToken cancellation)
        {
            lock (_gate)
            {
                _requests.Add(request);
                ReadingStatus status = Statuses.Count > 0 ? Statuses.Dequeue() : ReadingStatus.Found;
                if (status != ReadingStatus.Found) return new MachineSampleResult(status, null);
                _tick += 100;
                var observed = new ObservationTime(Domain, false, 0, _tick, Disposition.Unavailable, default(DateTimeOffset), default(DateTimeOffset), TimeShape.Point, TimeSpan.FromTicks(1));
                var sample = new MachineSample(new Measured<double>(Disposition.Observed, 10.0), new Measured<TimeSpan>(Disposition.Observed, TimeSpan.FromTicks(_tick)), new Measured<TimeSpan>(Disposition.Observed, TimeSpan.FromTicks(_tick * 4)), new Measured<long>(Disposition.Observed, 1), new Measured<long>(Disposition.Observed, 1), Disk(request.StorageRoot), ImmutableArray<OwnProcessSample>.Empty, observed);
                _samples.Add(sample);
                return new MachineSampleResult(ReadingStatus.Found, sample);
            }
        }

        private Measured<long> Disk(string storageRoot)
        {
            return DiskAt == null ? new Measured<long>(Disposition.Observed, long.MaxValue) : DiskAt(storageRoot);
        }

        public ClockReading ReadClock()
        {
            lock (_gate)
            {
                if (ClockAbsent) return null;
                _tick += 100;
                return new ClockReading(_tick, new ObservationTime(Domain, false, 0, _tick, Disposition.Unavailable, default(DateTimeOffset), default(DateTimeOffset), TimeShape.Point, TimeSpan.FromTicks(1)));
            }
        }

        public ObserveProcessesResult ObserveProcesses(ObserveProcessesRequest request, CancellationToken cancellation)
        {
            throw new InvalidOperationException("EncodingAttempt never observes processes");
        }
    }
}
