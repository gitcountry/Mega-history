// ◆ A recording evidence inventory for capture box cases: accepts registrations, candidates, gaps, samples and
//   retirements, records each request, scripts the video-job answer and can hold one job call open.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples
{
    // [Constraint] Accept answers Accepted with a JobRef; LoseReply answers Uncertain (the job's outcome stays
    //   unknown).
    internal enum JobScript { Accept, LoseReply }

    // [Constraint] a recording model, not the inventory: what capture sent is observed here; the real Capture-to-
    //   inventory Pair stays owed.
    internal sealed class RecordingInventory : IEvidenceIntake, IVideoJobs
    {
        private readonly object _gate = new object();
        private ManualResetEventSlim _holdJobs;

        internal JobScript Jobs { get; set; } = JobScript.Accept;
        internal List<RegisterProducerRequest> Registrations { get; } = new List<RegisterProducerRequest>();
        internal List<CandidateRequest> Candidates { get; } = new List<CandidateRequest>();
        internal List<GapRequest> Gaps { get; } = new List<GapRequest>();
        internal List<JobRequest> JobRequests { get; } = new List<JobRequest>();
        internal List<RetireProducerRequest> Retirements { get; } = new List<RetireProducerRequest>();

        // [Constraint] the next AcceptVideoWork calls block on `gate` until it is set (bounded by the case's own wait);
        //   JobEntered is set once one such call is inside.
        internal void HoldJobs(ManualResetEventSlim gate) { lock (_gate) _holdJobs = gate; }
        internal ManualResetEventSlim JobEntered { get; } = new ManualResetEventSlim(false);

        public ProducerAnswer RegisterProducer(RegisterProducerRequest request, CancellationToken cancellation)
        {
            lock (_gate) Registrations.Add(request);
            return new ProducerAnswer(ProducerStatus.Registered, 0, EvidenceRefusal.None);
        }

        public ProducerAnswer RetireProducer(RetireProducerRequest request, CancellationToken cancellation)
        {
            lock (_gate) Retirements.Add(request);
            return new ProducerAnswer(ProducerStatus.Retired, request.FinalGaps.IsDefault ? 0 : request.FinalGaps.Length, EvidenceRefusal.None);
        }

        // [Constraint] when true, every AdmittedStill candidate's reply is lost (Uncertain); window frames are
        //   accepted.
        internal bool LoseStillReplies { get; set; }

        public AcceptAnswer AcceptCandidate(CandidateRequest request, CancellationToken cancellation)
        {
            bool lose;
            lock (_gate)
            {
                Candidates.Add(request);
                lose = LoseStillReplies && request.Use.Role == ItemRole.AdmittedStill;
            }
            if (lose) return new AcceptAnswer(AcceptStatus.Uncertain, null, request.Use.Requirement, CandidateRejection.None, EvidenceRefusal.None);
            var item = new EvidenceReference(request.Producer.ExecutionId, "item-" + request.Occurrence.OccurrenceId, 1, "g", request.Occurrence.Binding.Length, request.Occurrence.Binding.Sha256);
            return new AcceptAnswer(AcceptStatus.Accepted, item, request.Use.Requirement, CandidateRejection.None, EvidenceRefusal.None);
        }

        public GapAnswer RecordGap(GapRequest request, CancellationToken cancellation)
        {
            lock (_gate) Gaps.Add(request);
            return new GapAnswer(AcceptStatus.Accepted, EvidenceRefusal.None);
        }

        public SamplesAnswer RecordSamples(SamplesRequest request, CancellationToken cancellation)
        {
            return new SamplesAnswer(AcceptStatus.Accepted, request.Samples.Length, EvidenceRefusal.None);
        }

        public JobAnswer AcceptVideoWork(JobRequest request, CancellationToken cancellation)
        {
            ManualResetEventSlim hold;
            JobScript script;
            lock (_gate)
            {
                JobRequests.Add(request);
                hold = _holdJobs;
                script = Jobs;
            }
            if (hold != null)
            {
                JobEntered.Set();
                if (!hold.Wait(TimeSpan.FromSeconds(30))) throw new TimeoutException("the held job call was never released");
            }
            if (script == JobScript.LoseReply) return new JobAnswer(AcceptStatus.Uncertain, null, EvidenceRefusal.None);
            return new JobAnswer(AcceptStatus.Accepted, new JobRef(request.Producer.ExecutionId, request.JobId, request.TriggerId, 1), EvidenceRefusal.None);
        }

        public ProgressAnswer RecordWorkProgress(ProgressRequest request, CancellationToken cancellation) { throw new InvalidOperationException("capture records no work progress"); }

        public RetireInputsAnswer RetireInputs(RetireInputsRequest request, CancellationToken cancellation) { throw new InvalidOperationException("capture retires no inputs"); }

        internal GapRequest[] GapsSnapshot() { lock (_gate) return Gaps.ToArray(); }
        internal JobRequest[] JobsSnapshot() { lock (_gate) return JobRequests.ToArray(); }
        internal RetireProducerRequest[] RetirementsSnapshot() { lock (_gate) return Retirements.ToArray(); }
        internal CandidateRequest[] CandidatesSnapshot() { lock (_gate) return Candidates.ToArray(); }
    }
}
