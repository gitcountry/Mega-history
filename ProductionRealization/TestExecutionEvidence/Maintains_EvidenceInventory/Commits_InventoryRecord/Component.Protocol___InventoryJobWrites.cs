// ◆ Existing job acceptance/progress promises with independently qualified counts and requested-row facts.
using System.Collections.Immutable;
using System.Threading;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Decides_VideoJobTransitions;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    internal sealed partial class InventoryCommitter
    {
        private static JobView JobRuleView(ExecutionBinding binding, InventoryCensusRead read,
            ImmutableArray<ItemSummary> items, ImmutableArray<ProducerSummary> producers,
            ImmutableArray<EvidenceGap> gaps, ImmutableArray<CleanupDuty> cleanup,
            ImmutableArray<JobFrameUseFacts> frames, bool? nextItem)
        {
            JobSummary job = read.Row == null ? null : read.Row.Job;
            return new JobView(binding.ExecutionId, read.Census.Revision, items, producers,
                job == null ? ImmutableArray<JobSummary>.Empty : ImmutableArray.Create(job), gaps,
                read.Census.Handoff != null, cleanup, read.Census.Jobs, read.Census.Items, nextItem, frames);
        }

        // [Constraint] under the own gate, IJobRules.Accept on the current record; with `recordedOnly`, null (not a
        //   recorded job) unless the record already holds request.JobId.
        private JobAnswer AdmitJobBounded(JobRequest request, ExecutionBinding binding, PolicyTerms terms,
            bool recordedOnly, CancellationToken cancellation)
        {
            if (!_gate.Enter(binding, request.Cut, cancellation)) return JobOf(AcceptStatusOf(Lapse(request.Cut, cancellation)), null, EvidenceRefusal.None);
            try
            {
                InventoryCensusRead read = WriteKeyCensus(binding, null, new InventoryWriteKey(InventoryLogRowKind.Job, request.JobId), request.Cut, cancellation);
                try
                {
                    Outcome outcome = WriteReadOutcome(read.Status);
                    if (outcome != Outcome.Done) return JobOf(AcceptStatusOf(outcome), null, outcome == Outcome.Refused ? EvidenceRefusal.Foreign : EvidenceRefusal.None);
                    JobSummary existing = read.Row == null ? null : read.Row.Job;
                    if (existing == null && !read.Census.Jobs.HasValue) return JobOf(AcceptStatus.Unavailable, null, EvidenceRefusal.None);
                    if (recordedOnly && existing == null) return null;
                    long held = 2048 + InventoryReadMemoryCharge.Text(request.JobId) + InventoryReadMemoryCharge.Text(request.TriggerId) +
                        InventoryReadMemoryCharge.Producer(request.Producer);
                    if (!ProjectionFits(read, held)) return JobOf(AcceptStatus.Unavailable, null, EvidenceRefusal.None);
                    ImmutableArray<ItemSummary> items = Items();
                    ImmutableArray<JobFrameUseFacts> frames = ImmutableArray<JobFrameUseFacts>.Empty;
                    ImmutableArray<ProducerSummary> producers = Producers();
                    ImmutableArray<EvidenceGap> gaps = Gaps();
                    if (existing == null)
                    {
                        InventoryCensusRead producer = WriteCensus(binding, WritePin(binding, read),
                            EvidenceReadSelection.ForProducers(), 0, request.Producer, request.Cut, cancellation);
                        try
                        {
                            outcome = WriteReadOutcome(producer.Status);
                            if (outcome != Outcome.Done) return JobOf(AcceptStatusOf(outcome), null, EvidenceRefusal.None);
                            if (producer.Row != null)
                            {
                                if (producer.Row.RetainedBytes > _readLimits.MaxStateBytesPerRead - held)
                                    return JobOf(AcceptStatus.Unavailable, null, EvidenceRefusal.None);
                                held += producer.Row.RetainedBytes;
                                if (!ProjectionFits(read, held)) return JobOf(AcceptStatus.Unavailable, null, EvidenceRefusal.None);
                                producers = ImmutableArray.Create(producer.Row.Producer);
                            }
                            else if (!read.Census.Producers.HasValue) return JobOf(AcceptStatus.Unavailable, null, EvidenceRefusal.None);
                        }
                        finally { CloseCensus(producer.Ticket); }
                        outcome = ProjectJobFrames(binding, read, request.Windows, request.Cut, cancellation,
                            out items, out frames, out held, held);
                        if (outcome != Outcome.Done) return JobOf(AcceptStatusOf(outcome), null, EvidenceRefusal.None);
                        outcome = JobMissingGaps(binding, read, request.Windows, request.Cut, cancellation, out gaps, out held, held);
                        if (outcome != Outcome.Done) return JobOf(AcceptStatusOf(outcome), null, EvidenceRefusal.None);
                    }
                    else
                    {
                        long requestGraph = InventoryDeltaMemory.Windows(request.Windows);
                        if (requestGraph > long.MaxValue - held || !ProjectionFits(read, held + requestGraph))
                            return JobOf(AcceptStatus.Unavailable, null, EvidenceRefusal.None);
                        held += requestGraph;
                    }
                    JobDecision decision = _jobs.Accept(JobRuleView(binding, read, items, producers, gaps,
                        ImmutableArray<CleanupDuty>.Empty, frames, null), terms, request);
                    if (decision.Kind == JobDecisionKind.Refused) return JobOf(AcceptStatus.Refused, null, decision.Refusal);
                    JobSummary job = decision.Proposal.Job;
                    if (decision.Kind == JobDecisionKind.NoChange)
                    {
                        outcome = Late(request.Cut, cancellation);
                        return JobOf(outcome == Outcome.Done ? AcceptStatus.Existing : AcceptStatusOf(outcome),
                            outcome == Outcome.Done ? job.Job : null, EvidenceRefusal.None);
                    }
                    var delta = new InventoryDelta(Producers(), Items(), Qualifications(), decision.Proposal.NewGaps, 0,
                        ImmutableArray.Create(job), null, null, ImmutableArray<CleanupDuty>.Empty);
                    outcome = CommitBoundedDelta(request.Grant, binding, read, delta, held, request.Cut, cancellation);
                    return JobOf(outcome == Outcome.Done ? AcceptStatus.Accepted : AcceptStatusOf(outcome),
                        outcome == Outcome.Done ? job.Job : null, EvidenceRefusal.None);
                }
                finally { CloseCensus(read.Ticket); }
            }
            finally { _gate.Exit(binding); }
        }

        // [Constraint] under the own gate, IJobRules.Progress on the current record; with `recordedOnly` (Completed
        //   step 0) only a NoChange answers, anything else is null and the full path continues. Existing carries the
        //   recorded verified output and, for Processing, the recorded attempt's number.
        private ProgressAnswer ProgressBounded(ProgressRequest request, ExecutionBinding binding,
            QualifiedRepresentation qualified, bool recordedOnly, CancellationToken cancellation)
        {
            if (!_gate.Enter(binding, request.Cut, cancellation)) return ProgressOf(AcceptStatusOf(Lapse(request.Cut, cancellation)), null, CandidateRejection.None, EvidenceRefusal.None, 0);
            try
            {
                InventoryCensusRead read = WriteKeyCensus(binding, null, new InventoryWriteKey(InventoryLogRowKind.Job, request.Job.JobId), request.Cut, cancellation);
                try
                {
                    Outcome outcome = WriteReadOutcome(read.Status);
                    if (outcome != Outcome.Done) return ProgressOf(AcceptStatusOf(outcome), null, CandidateRejection.None,
                        outcome == Outcome.Refused ? EvidenceRefusal.Foreign : EvidenceRefusal.None, 0);
                    JobSummary existing = read.Row == null ? null : read.Row.Job;
                    if (existing == null && !read.Census.Jobs.HasValue) return ProgressOf(AcceptStatus.Unavailable, null, CandidateRejection.None, EvidenceRefusal.None, 0);
                    ImmutableArray<ItemSummary> items = Items();
                    ImmutableArray<JobFrameUseFacts> frames = ImmutableArray<JobFrameUseFacts>.Empty;
                    ImmutableArray<CleanupDuty> cleanup = ImmutableArray<CleanupDuty>.Empty;
                    long held = 4096 + InventoryReadMemoryCharge.Text(request.ScratchLocator) +
                        (request.Candidate == null ? 0 : InventoryReadMemoryCharge.Text(request.Candidate.ScratchLocator));
                    if (!ProjectionFits(read, held)) return ProgressOf(AcceptStatus.Unavailable, null, CandidateRejection.None, EvidenceRefusal.None, 0);
                    bool? next = null;
                    bool terminal = existing != null && (existing.Disposition == JobDisposition.Completed || existing.Disposition == JobDisposition.Irrecoverable);
                    if (!recordedOnly && existing != null && !terminal)
                    {
                        if (request.Kind == ProgressKind.Completed)
                        {
                            outcome = ProjectJobFrames(binding, read, existing.Windows, request.Cut, cancellation,
                                out items, out frames, out held, held);
                            if (outcome != Outcome.Done) return ProgressOf(AcceptStatusOf(outcome), null, CandidateRejection.None, EvidenceRefusal.None, 0);
                            outcome = JobNextItem(binding, read, request.Cut, cancellation, out next);
                            if (outcome != Outcome.Done) return ProgressOf(AcceptStatusOf(outcome), null, CandidateRejection.None, EvidenceRefusal.None, 0);
                        }
                        if (request.Kind == ProgressKind.Processing)
                        {
                            InventoryCensusRead duty = WriteKeyCensus(binding, WritePin(binding, read),
                                new InventoryWriteKey(InventoryLogRowKind.Cleanup,
                                    InventoryWriteKeys.EncoderScratchId(binding.ExecutionId, existing.Job.JobId)), request.Cut, cancellation);
                            try
                            {
                                outcome = WriteReadOutcome(duty.Status);
                                if (outcome != Outcome.Done) return ProgressOf(AcceptStatusOf(outcome), null, CandidateRejection.None, EvidenceRefusal.None, 0);
                                if (duty.Row != null)
                                {
                                    if (duty.Row.RetainedBytes > _readLimits.MaxStateBytesPerRead - held)
                                        return ProgressOf(AcceptStatus.Unavailable, null, CandidateRejection.None, EvidenceRefusal.None, 0);
                                    held += duty.Row.RetainedBytes;
                                    if (!ProjectionFits(read, held)) return ProgressOf(AcceptStatus.Unavailable, null, CandidateRejection.None, EvidenceRefusal.None, 0);
                                    cleanup = ImmutableArray.Create(duty.Row.Cleanup);
                                }
                            }
                            finally { CloseCensus(duty.Ticket); }
                        }
                    }
                    if (!ProjectionFits(read, held)) return ProgressOf(AcceptStatus.Unavailable, null, CandidateRejection.None, EvidenceRefusal.None, 0);
                    JobDecision decision = _jobs.Progress(JobRuleView(binding, read, items, Producers(), Gaps(), cleanup, frames, next), request, qualified);
                    if (recordedOnly && decision.Kind != JobDecisionKind.NoChange) return null;
                    if (decision.Kind == JobDecisionKind.Refused) return ProgressOf(AcceptStatus.Refused, null, decision.Rejection, decision.Refusal, 0);
                    JobSummary job = decision.Proposal.Job;
                    if (decision.Kind == JobDecisionKind.NoChange)
                    {
                        outcome = Late(request.Cut, cancellation);
                        return outcome == Outcome.Done ? ProgressOf(AcceptStatus.Existing, job.VerifiedOutput, CandidateRejection.None,
                            EvidenceRefusal.None, AttemptNumberOf(job, request)) : ProgressOf(AcceptStatusOf(outcome), null, CandidateRejection.None, EvidenceRefusal.None, 0);
                    }
                    ItemSummary output = decision.Proposal.Output;
                    if ((output == null) != (decision.Proposal.OutputUse == null)) return ProgressOf(AcceptStatus.Unavailable, null, CandidateRejection.None, EvidenceRefusal.None, 0);
                    ImmutableArray<ItemQualification> identities = output == null ? Qualifications() :
                        ImmutableArray.Create(new ItemQualification(output.Item.ItemId, CandidateKind.Mp4, qualified.RuleId));
                    ImmutableArray<CleanupDuty> duties = decision.Proposal.ScratchDuty == null ?
                        ImmutableArray<CleanupDuty>.Empty : ImmutableArray.Create(decision.Proposal.ScratchDuty);
                    var delta = new InventoryDelta(Producers(), output == null ? Items() : ImmutableArray.Create(output), identities,
                        decision.Proposal.NewGaps, 0, ImmutableArray.Create(job), null, null, duties, null,
                        output == null ? ImmutableArray<InventoryUseAppend>.Empty :
                            ImmutableArray.Create(new InventoryUseAppend(output.Item, 0, decision.Proposal.OutputUse)), null);
                    if (!DeltaFits(read, binding, delta, held)) return ProgressOf(AcceptStatus.Unavailable, null, CandidateRejection.None, EvidenceRefusal.None, 0);
                    if (output != null)
                    {
                        StoreOutcome adopted = _store.AdoptScratch(request.Grant, binding, output.Item.Generation,
                            request.Candidate.ScratchLocator, new ContentBinding(qualified.Length, qualified.Sha256), request.Cut, cancellation);
                        if (adopted.Status == StoreOutcomeStatus.BindingMismatch) return ProgressOf(AcceptStatus.Refused, null, CandidateRejection.BindingMismatch, EvidenceRefusal.QualificationRefused, 0);
                        if (adopted.Status != StoreOutcomeStatus.Committed) return ProgressOf(AcceptStatusOf(PayloadFailure(adopted.Status, request.Cut, cancellation)), null, CandidateRejection.None, EvidenceRefusal.None, 0);
                    }
                    outcome = CommitBoundedDelta(request.Grant, binding, read, delta, held, request.Cut, cancellation);
                    return outcome == Outcome.Done ? ProgressOf(AcceptStatus.Accepted, job.VerifiedOutput, CandidateRejection.None,
                        EvidenceRefusal.None, AttemptNumberOf(job, request)) : ProgressOf(AcceptStatusOf(outcome), null, CandidateRejection.None, EvidenceRefusal.None, 0);
                }
                finally { CloseCensus(read.Ticket); }
            }
            finally { _gate.Exit(binding); }
        }
    }
}
