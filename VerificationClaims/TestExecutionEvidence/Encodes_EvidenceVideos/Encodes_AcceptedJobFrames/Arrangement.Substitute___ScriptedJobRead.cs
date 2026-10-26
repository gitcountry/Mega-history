// ◆ A scripted inventory read for EncodingAttempt's job reads: the jobs and open cleanup duties the case set, as one
//   Found snapshot.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;

namespace Mega.Tests.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    // [Constraint] ReadEvidence answers Status (Found unless the case sets another) with the current jobs and open
    //   duties, and counts the reads; the payload, series and source reads are never EncodingAttempt's and fail the
    //   case if reached.
    internal sealed class ScriptedJobRead : IEvidenceRead
    {
        private readonly object _gate = new object();
        private readonly List<JobSummary> _jobs = new List<JobSummary>();
        private readonly List<CleanupDuty> _open = new List<CleanupDuty>();
        private int _reads;

        internal EvidenceReadStatus Status { get; set; } = EvidenceReadStatus.Found;

        // [Constraint] Thrown once by the next ReadEvidence (then cleared), as a fault escaping the read port.
        internal Exception Fault { get; set; }

        internal int Reads
        {
            get { lock (_gate) return _reads; }
        }

        // [Constraint] Replaces any summary of the same exact job.
        internal void Set(JobSummary job)
        {
            lock (_gate)
            {
                _jobs.RemoveAll(j => j.Job.ExecutionId == job.Job.ExecutionId && j.Job.JobId == job.Job.JobId);
                _jobs.Add(job);
            }
        }

        internal void Open(CleanupDuty duty)
        {
            lock (_gate) _open.Add(duty);
        }

        public EvidenceAnswer ReadEvidence(ReadEvidenceRequest request, CancellationToken cancellation)
        {
            lock (_gate)
            {
                _reads++;
                Exception fault = Fault;
                Fault = null;
                if (fault != null) throw fault;
                if (Status != EvidenceReadStatus.Found) return new EvidenceAnswer(Status, null, EvidenceRefusal.None);
                var snapshot = new EvidenceSnapshot(3, EvidenceStage.Open, ImmutableArray<ProducerSummary>.Empty, ImmutableArray<ItemSummary>.Empty, ImmutableArray<EvidenceGap>.Empty, null, ImmutableArray.CreateRange(_jobs), null, null, Completeness.Unknown, ImmutableArray<string>.Empty, ImmutableArray.CreateRange(_open));
                return new EvidenceAnswer(EvidenceReadStatus.Found, snapshot, EvidenceRefusal.None);
            }
        }

        public SeriesAnswer ReadSeries(ReadSeriesRequest request, CancellationToken cancellation)
        {
            throw new InvalidOperationException("EncodingAttempt never reads the series");
        }

        public SourceAnswer OpenSource(OpenSourceRequest request, CancellationToken cancellation)
        {
            throw new InvalidOperationException("EncodingAttempt never opens a source");
        }

        public PayloadAnswer ReadPayload(PayloadRequest request, CancellationToken cancellation)
        {
            throw new InvalidOperationException("EncodingAttempt reads no payload itself");
        }
    }
}
