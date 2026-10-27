// ◆ A recording evidence inventory for capture box cases: accepts registrations, candidates, gaps, samples and
//   retirements, records each request, scripts the still, job and frame-registration answers and can hold job calls.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples
{
    // [Constraint] Accept answers Accepted with a JobRef; LoseReply answers Uncertain (the job's outcome stays
    //   unknown); Refuse answers Refused(OverBound); Stale answers StaleAuthority.
    internal enum JobScript { Accept, LoseReply, Refuse, Stale }

    // [Constraint] the AdmittedStill candidate answer: Accept, LoseReply (Uncertain), Refuse (Refused(Conflict)), or
    //   ThrowOnce (the next still call throws, later ones are accepted). Window frames are always accepted.
    internal enum StillScript { Accept, LoseReply, Refuse, ThrowOnce }

    // [Constraint] a recording model, not the inventory: what capture sent is observed here; the real Capture-to-
    //   inventory Pair stays owed.
    internal sealed class RecordingInventory : IEvidenceIntake, IVideoJobs, IDisposable
    {
        private readonly object _gate = new object();
        private ManualResetEventSlim _holdJobs;
        private int _actingJobs;
        private bool _closed, _retired;

        internal JobScript Jobs { get; set; } = JobScript.Accept;
        internal StillScript Stills { get; set; } = StillScript.Accept;
        // [Constraint] when true, the BrowserFrames producer's registration answer stays unknown (Uncertain), so its
        //   records stay owed without any send.
        internal bool UncertainFrameRegistration { get; set; }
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
            bool unknown;
            lock (_gate)
            {
                Registrations.Add(request);
                unknown = UncertainFrameRegistration && request.Producer.Source == EvidenceSourceKind.BrowserFrames;
            }
            return new ProducerAnswer(unknown ? ProducerStatus.Uncertain : ProducerStatus.Registered, 0, EvidenceRefusal.None);
        }

        public ProducerAnswer RetireProducer(RetireProducerRequest request, CancellationToken cancellation)
        {
            lock (_gate) Retirements.Add(request);
            return new ProducerAnswer(ProducerStatus.Retired, request.FinalGaps.IsDefault ? 0 : request.FinalGaps.Length, EvidenceRefusal.None);
        }

        public AcceptAnswer AcceptCandidate(CandidateRequest request, CancellationToken cancellation)
        {
            StillScript script = StillScript.Accept;
            lock (_gate)
            {
                Candidates.Add(request);
                if (request.Use.Role == ItemRole.AdmittedStill)
                {
                    script = Stills;
                    if (script == StillScript.ThrowOnce) Stills = StillScript.Accept;
                }
            }
            if (script == StillScript.ThrowOnce) throw new InvalidOperationException("scripted still intake fault");
            if (script == StillScript.LoseReply) return new AcceptAnswer(AcceptStatus.Uncertain, null, request.Use.Requirement, CandidateRejection.None, EvidenceRefusal.None);
            if (script == StillScript.Refuse) return new AcceptAnswer(AcceptStatus.Refused, null, request.Use.Requirement, CandidateRejection.None, EvidenceRefusal.Conflict);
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
                if (_closed) throw new ObjectDisposedException(nameof(RecordingInventory));
                _actingJobs++;
                JobRequests.Add(request);
                hold = _holdJobs;
                script = Jobs;
            }
            try
            {
                if (hold != null)
                {
                    JobEntered.Set();
                    if (!hold.Wait(TimeSpan.FromSeconds(30))) throw new TimeoutException("the held job call was never released");
                }
                switch (script)
                {
                    case JobScript.LoseReply: return new JobAnswer(AcceptStatus.Uncertain, null, EvidenceRefusal.None);
                    case JobScript.Refuse: return new JobAnswer(AcceptStatus.Refused, null, EvidenceRefusal.OverBound);
                    case JobScript.Stale: return new JobAnswer(AcceptStatus.StaleAuthority, null, EvidenceRefusal.None);
                    default: return new JobAnswer(AcceptStatus.Accepted, new JobRef(request.Producer.ExecutionId, request.JobId, request.TriggerId, 1), EvidenceRefusal.None);
                }
            }
            finally
            {
                lock (_gate) { _actingJobs--; Monitor.PulseAll(_gate); }
            }
        }

        internal void ReleaseHeldJobs()
        {
            ManualResetEventSlim held;
            lock (_gate)
            {
                held = _actingJobs > 0 ? _holdJobs : null;
                _holdJobs = null;
            }
            if (held != null) held.Set();
        }

        public void Dispose()
        {
            lock (_gate)
            {
                if (_retired) return;
                _closed = true;
            }
            Exception releaseFailure = null;
            try { ReleaseHeldJobs(); }
            catch (Exception failure) { releaseFailure = failure; }
            DateTime limit = DateTime.UtcNow + TimeSpan.FromSeconds(30);
            lock (_gate)
            {
                while (_actingJobs > 0)
                {
                    TimeSpan left = limit - DateTime.UtcNow;
                    if (left <= TimeSpan.Zero)
                    {
                        var timeout = new TimeoutException("recording inventory calls did not end");
                        if (releaseFailure != null) throw new AggregateException(releaseFailure, timeout);
                        throw timeout;
                    }
                    Monitor.Wait(_gate, left);
                }
            }
            JobEntered.Dispose();
            lock (_gate) _retired = true;
            if (releaseFailure != null) throw releaseFailure;
        }

        public ProgressAnswer RecordWorkProgress(ProgressRequest request, CancellationToken cancellation) { throw new InvalidOperationException("capture records no work progress"); }

        public RetireInputsAnswer RetireInputs(RetireInputsRequest request, CancellationToken cancellation) { throw new InvalidOperationException("capture retires no inputs"); }

        internal GapRequest[] GapsSnapshot() { lock (_gate) return Gaps.ToArray(); }
        internal JobRequest[] JobsSnapshot() { lock (_gate) return JobRequests.ToArray(); }
        internal RetireProducerRequest[] RetirementsSnapshot() { lock (_gate) return Retirements.ToArray(); }
        internal CandidateRequest[] CandidatesSnapshot() { lock (_gate) return Candidates.ToArray(); }
    }
}
