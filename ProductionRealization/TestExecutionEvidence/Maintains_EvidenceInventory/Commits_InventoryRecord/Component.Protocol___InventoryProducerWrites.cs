// ◆ Bounded exact-producer and requested-gap projections for retirement and gap retries.
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Decides_EvidenceIntake;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    internal sealed partial class InventoryCommitter
    {
        private Outcome RequestedGaps(ExecutionBinding binding, InventoryCensusRead master,
            ImmutableArray<EvidenceGap> requested, MonotonicCut cut, CancellationToken cancellation,
            out ImmutableArray<EvidenceGap> recorded, out long held, long otherHeld = 0)
        {
            recorded = ImmutableArray<EvidenceGap>.Empty;
            held = InventoryDeltaMemory.GapRequest(requested);
            if (otherHeld < 0 || otherHeld > long.MaxValue - held) return Outcome.Unavailable;
            held += otherHeld;
            if (!ProjectionFits(master, held)) return Outcome.Unavailable;
            if (requested.IsDefault) return Outcome.Done;
            var matches = new EvidenceGap[requested.Length];
            int count = 0;
            InventoryReadPin pin = WritePin(binding, master);
            for (int i = 0; i < requested.Length; i++)
            {
                EvidenceGap gap = requested[i];
                if (gap == null) continue;
                InventoryCensusRead read = WriteKeyCensus(binding, pin,
                    new InventoryWriteKey(InventoryLogRowKind.Gap, gap.GapId), cut, cancellation);
                try
                {
                    Outcome outcome = WriteReadOutcome(read.Status);
                    if (outcome != Outcome.Done) return outcome;
                    if (read.Row != null)
                    {
                        if (read.Row.RetainedBytes > _readLimits.MaxStateBytesPerRead - held) return Outcome.Unavailable;
                        held += read.Row.RetainedBytes;
                        if (!ProjectionFits(master, held)) return Outcome.Unavailable;
                        matches[count++] = read.Row.Gap;
                    }
                }
                finally { CloseCensus(read.Ticket); }
            }
            var exact = new EvidenceGap[count];
            for (int i = 0; i < count; i++) exact[i] = matches[i];
            recorded = ImmutableArray.Create(exact);
            return Late(cut, cancellation);
        }

        private ProducerAnswer RetireProducerBounded(RetireProducerRequest request, CancellationToken cancellation)
        {
            if (request == null || !ValidGrant(request.Grant) || request.Producer == null)
                return new ProducerAnswer(ProducerStatus.Refused, 0, EvidenceRefusal.Invalid);
            ExecutionBinding binding = request.Grant.Binding;
            if (!_gate.Enter(binding, request.Cut, cancellation))
                return new ProducerAnswer(ProducerStatusOf(Lapse(request.Cut, cancellation)), 0, EvidenceRefusal.None);
            try
            {
                InventoryCensusRead read = WriteCensus(binding, null, EvidenceReadSelection.ForProducers(), 0,
                    request.Producer, request.Cut, cancellation);
                try
                {
                    Outcome outcome = WriteReadOutcome(read.Status);
                    if (outcome != Outcome.Done) return new ProducerAnswer(ProducerStatusOf(outcome), 0,
                        outcome == Outcome.Refused ? EvidenceRefusal.Foreign : EvidenceRefusal.None);
                    ProducerSummary producer = read.Row == null ? null : read.Row.Producer;
                    if (producer == null && !read.Census.Producers.HasValue)
                        return new ProducerAnswer(ProducerStatus.Unavailable, 0, EvidenceRefusal.None);
                    ImmutableArray<EvidenceGap> gaps;
                    long held;
                    outcome = RequestedGaps(binding, read, request.FinalGaps, request.Cut, cancellation, out gaps, out held);
                    if (outcome != Outcome.Done) return new ProducerAnswer(ProducerStatusOf(outcome), 0, EvidenceRefusal.None);
                    var view = new ProducerRetirementView(binding.ExecutionId, read.Census.Revision, producer,
                        gaps, request.Grant.Purpose);
                    RetirementDecision decision = _intake.Retire(view, request.Producer, request.FinalGaps);
                    if (decision.Kind == RetirementDecisionKind.Refused)
                        return new ProducerAnswer(ProducerStatus.Refused, 0, decision.Refusal);
                    if (decision.Kind == RetirementDecisionKind.Existing)
                    {
                        outcome = Late(request.Cut, cancellation);
                        return new ProducerAnswer(outcome == Outcome.Done ? ProducerStatus.Existing : ProducerStatusOf(outcome), 0, EvidenceRefusal.None);
                    }
                    ProducerRetirementProposal proposal = decision.Proposal;
                    var retired = new ProducerSummary(producer == null ? proposal.Producer : producer.Producer,
                        ProducerStanding.Retired, proposal.RetiredBy);
                    InventoryDelta delta = Delta(ImmutableArray.Create(retired), Items(), Qualifications(), proposal.NewGaps);
                    outcome = CommitBoundedDelta(request.Grant, binding, read, delta, held, request.Cut, cancellation);
                    return new ProducerAnswer(outcome == Outcome.Done ? ProducerStatus.Retired : ProducerStatusOf(outcome),
                        outcome == Outcome.Done ? proposal.NewGaps.Length : 0, EvidenceRefusal.None);
                }
                finally { CloseCensus(read.Ticket); }
            }
            finally { _gate.Exit(binding); }
        }

        private GapAnswer RecordGapBounded(GapRequest request, CancellationToken cancellation)
        {
            if (request == null || !ValidGrant(request.Grant)) return new GapAnswer(AcceptStatus.Refused, EvidenceRefusal.Invalid);
            ExecutionBinding binding = request.Grant.Binding;
            if (!_gate.Enter(binding, request.Cut, cancellation))
                return new GapAnswer(AcceptStatusOf(Lapse(request.Cut, cancellation)), EvidenceRefusal.None);
            try
            {
                InventoryCensusRead read = WriteCensus(binding, null, EvidenceReadSelection.ForProducers(), 0,
                    request.Producer, request.Cut, cancellation);
                try
                {
                    Outcome outcome = WriteReadOutcome(read.Status);
                    if (outcome != Outcome.Done) return new GapAnswer(AcceptStatusOf(outcome),
                        outcome == Outcome.Refused ? EvidenceRefusal.Foreign : EvidenceRefusal.None);
                    ProducerSummary producer = read.Row == null ? null : read.Row.Producer;
                    if (producer == null && !read.Census.Producers.HasValue)
                        return new GapAnswer(AcceptStatus.Unavailable, EvidenceRefusal.None);
                    ImmutableArray<EvidenceGap> gaps;
                    long held;
                    outcome = RequestedGaps(binding, read, ImmutableArray.Create(request.Gap), request.Cut, cancellation, out gaps, out held);
                    if (outcome != Outcome.Done) return new GapAnswer(AcceptStatusOf(outcome), EvidenceRefusal.None);
                    var view = new IntakeView(binding.ExecutionId, read.Census.Revision,
                        producer == null ? Producers() : ImmutableArray.Create(producer), Items(), read.Census.AcceptedBytes,
                        read.Census.AcceptedFrames, read.Census.Handoff != null, gaps, read.Census.Items, null, null);
                    IntakeDecision decision = _intake.Gap(view, request.Producer, request.Gap);
                    if (decision.Kind == IntakeDecisionKind.Refused) return new GapAnswer(AcceptStatus.Refused, decision.Refusal);
                    if (decision.Kind == IntakeDecisionKind.NoChange)
                    {
                        outcome = Late(request.Cut, cancellation);
                        return new GapAnswer(outcome == Outcome.Done ? AcceptStatus.Existing : AcceptStatusOf(outcome), EvidenceRefusal.None);
                    }
                    InventoryDelta delta = Delta(Producers(), Items(), Qualifications(), ImmutableArray.Create(decision.Proposal.Gap));
                    outcome = CommitBoundedDelta(request.Grant, binding, read, delta, held, request.Cut, cancellation);
                    return new GapAnswer(outcome == Outcome.Done ? AcceptStatus.Accepted : AcceptStatusOf(outcome), EvidenceRefusal.None);
                }
                finally { CloseCensus(read.Ticket); }
            }
            finally { _gate.Exit(binding); }
        }
    }
}
