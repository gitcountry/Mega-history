// ◆ Scripted exact inventory rows for EncodingAttempt: the qualified job and its scratch duty, with scan/pressure
//   answers and release receipts controlled by each case.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;

namespace Mega.Tests.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    // [Constraint] Only exact Job/JobCleanup selections are modeled. Unstored qualified jobs are missing expected
    //   data; a missing scratch duty is qualified absence. Other inventory/payload/source selections fail the case.
    internal sealed class ScriptedJobRead : IEvidenceRead
    {
        private readonly object _gate = new object();
        private readonly List<JobSummary> _jobs = new List<JobSummary>();
        private readonly List<CleanupDuty> _open = new List<CleanupDuty>();
        private int _reads;
        internal ScriptedJobRead(SourceReadAdmissionLimits limits) { Limits = limits; }
        internal SourceReadAdmissionLimits Limits { get; }

        internal EvidenceReadStatus Status { get; set; } = EvidenceReadStatus.Ready;
        internal Func<ReadEvidenceRequest, EvidenceAnswer> OnRead { get; set; }
        internal List<ReadEvidenceRequest> Requests { get; } = new List<ReadEvidenceRequest>();
        internal List<EvidenceReadCursor> Released { get; } = new List<EvidenceReadCursor>();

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
                Requests.Add(request);
                if (OnRead != null) return OnRead(request);
                return ReadModel(request);
            }
        }

        internal EvidenceAnswer ReadModel(ReadEvidenceRequest request)
        {
            lock (_gate)
            {
                if (Status != EvidenceReadStatus.Ready) return new EvidenceAnswer(Status, null, null, null, SourceReadIssue.Storage);
                var pin = new InventoryReadPin(request.Binding, 3, 256, new string('a', 64));
                if (request.Expected != null && request.Expected.ExactPin != null)
                {
                    InventoryReadPin expected = request.Expected.ExactPin;
                    if (expected.Revision != pin.Revision || expected.CommittedEndOffset != pin.CommittedEndOffset || expected.TailDigest != pin.TailDigest)
                        return new EvidenceAnswer(EvidenceReadStatus.Changing, null, null, null, SourceReadIssue.None);
                }
                if (request.Selection.Kind == EvidenceReadKind.Job)
                {
                    foreach (JobSummary job in _jobs)
                        if (Same(job.Job, request.Selection.Job)) return new EvidenceAnswer(EvidenceReadStatus.Ready,
                            new EvidenceReadPage(pin, request.Selection, 0, ImmutableArray.Create(job), SourcePageEnd.Complete, null), null, null, SourceReadIssue.None);
                    return new EvidenceAnswer(EvidenceReadStatus.Unavailable, null, null, null, SourceReadIssue.ExpectedDataMissing);
                }
                if (request.Selection.Kind == EvidenceReadKind.JobCleanup)
                {
                    foreach (CleanupDuty duty in _open)
                        if (duty.Kind == CleanupKind.EncoderScratch && Same(duty.Job, request.Selection.Job)) return new EvidenceAnswer(EvidenceReadStatus.Ready,
                            new EvidenceReadPage(pin, request.Selection, 0, ImmutableArray.Create(duty), SourcePageEnd.Complete, null), null, null, SourceReadIssue.None);
                    return new EvidenceAnswer(EvidenceReadStatus.SelectionAbsent, null,
                        new EvidenceReadConclusion(pin, request.Selection, EvidenceSelectionIssue.None), null, SourceReadIssue.None);
                }
                throw new InvalidOperationException("EncodingAttempt selects only exact job and job cleanup rows");
            }
        }

        private static bool Same(JobRef a, JobRef b)
        { return a != null && b != null && string.Equals(a.ExecutionId, b.ExecutionId, StringComparison.OrdinalIgnoreCase)
            && a.JobId == b.JobId && a.TriggerId == b.TriggerId && a.AcceptedRevision == b.AcceptedRevision; }

        public void ReleaseEvidenceRead(EvidenceReadCursor cursor) { lock (_gate) Released.Add(cursor); }

        public SourcePageAnswer ReadSourcePage(ReadSourcePageRequest request, CancellationToken cancellation)
        { throw new InvalidOperationException("EncodingAttempt never reads a sealed source page"); }

        public void ReleaseSourceRead(SourceReadCursor cursor)
        { throw new InvalidOperationException("EncodingAttempt never holds a sealed source cursor"); }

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
