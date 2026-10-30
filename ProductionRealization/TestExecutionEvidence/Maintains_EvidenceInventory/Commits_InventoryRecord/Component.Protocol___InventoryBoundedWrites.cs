// ◆ Request-bounded producer and handoff writes from a completely qualified original inventory prefix.
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Assesses_EvidenceCompleteness;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Decides_EvidenceIntake;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    internal sealed partial class InventoryCommitter
    {
        private InventoryCensusRead WriteCensus(ExecutionBinding binding, InventoryReadPin pin,
            EvidenceReadSelection selection, long from, ProducerRef producer, MonotonicCut cut,
            CancellationToken cancellation)
        {
            return ReadCensus(new InventoryCursorQuery(InventoryReadOperation.Evidence, binding, Genesis,
                pin == null ? null : new InventoryReadExpectation(pin, 0), selection, null,
                default(SealedSourceList), null, null, from, new SourceReadPageBudget(1, long.MaxValue),
                null, producer, true), cut, cancellation);
        }

        private static InventoryReadPin WritePin(ExecutionBinding binding, InventoryCensusRead read)
        { return new InventoryReadPin(binding, read.Head.Revision, read.Head.EndOffset, read.Head.TailDigest); }

        private InventoryCensusRead WriteKeyCensus(ExecutionBinding binding, InventoryReadPin pin,
            InventoryWriteKey key, MonotonicCut cut, CancellationToken cancellation)
        {
            return ReadCensus(new InventoryCursorQuery(InventoryReadOperation.Writer, binding, Genesis,
                pin == null ? null : new InventoryReadExpectation(pin, 0), EvidenceReadSelection.ForSummary(), null,
                default(SealedSourceList), null, null, 0, new SourceReadPageBudget(1, long.MaxValue),
                null, null, true, key), cut, cancellation);
        }

        private static Outcome WriteReadOutcome(InventoryCursorRunStatus status)
        {
            return status == InventoryCursorRunStatus.Complete ? Outcome.Done :
                status == InventoryCursorRunStatus.Expired ? Outcome.Expired :
                status == InventoryCursorRunStatus.Cancelled ? Outcome.Cancelled :
                status == InventoryCursorRunStatus.Refused ? Outcome.Refused : Outcome.Unavailable;
        }

        private ProducerAnswer RegisterProducerBounded(RegisterProducerRequest request, CancellationToken cancellation)
        {
            if (request == null || !ValidGrant(request.Grant))
                return new ProducerAnswer(ProducerStatus.Refused, 0, EvidenceRefusal.Invalid);
            ExecutionBinding binding = request.Grant.Binding;
            if (!_gate.Enter(binding, request.Cut, cancellation))
                return new ProducerAnswer(ProducerStatusOf(Lapse(request.Cut, cancellation)), 0, EvidenceRefusal.None);
            try
            {
                InventoryCensusRead read = WriteCensus(binding, null, EvidenceReadSelection.ForProducers(),
                    0, request.Producer, request.Cut, cancellation);
                try
                {
                    Outcome outcome = WriteReadOutcome(read.Status);
                    if (outcome != Outcome.Done) return new ProducerAnswer(ProducerStatusOf(outcome), 0,
                        outcome == Outcome.Refused ? EvidenceRefusal.Foreign : EvidenceRefusal.None);
                    ProducerSummary producer = read.Row == null ? null : read.Row.Producer;
                    InventoryCensus census = read.Census;
                    if (producer == null && !census.Producers.HasValue)
                        return new ProducerAnswer(ProducerStatus.Unavailable, 0, EvidenceRefusal.None);
                    var view = new IntakeView(binding.ExecutionId, census.Revision,
                        producer == null ? Producers() : ImmutableArray.Create(producer), Items(),
                        census.AcceptedBytes, census.AcceptedFrames, census.Handoff != null, Gaps(),
                        census.Items, null, null);
                    IntakeDecision decision = _intake.Register(view, request.Producer);
                    if (decision.Kind == IntakeDecisionKind.Refused)
                        return new ProducerAnswer(ProducerStatus.Refused, 0, decision.Refusal);
                    if (decision.Kind == IntakeDecisionKind.NoChange)
                    {
                        outcome = Late(request.Cut, cancellation);
                        return new ProducerAnswer(outcome == Outcome.Done ? ProducerStatus.Existing :
                            ProducerStatusOf(outcome), 0, EvidenceRefusal.None);
                    }
                    InventoryDelta delta = Delta(ImmutableArray.Create(decision.Proposal.Producer), Items(), Qualifications(), Gaps());
                    outcome = CommitBoundedDelta(request.Grant, binding, read, delta, 0, request.Cut, cancellation);
                    return new ProducerAnswer(outcome == Outcome.Done ? ProducerStatus.Registered :
                        ProducerStatusOf(outcome), 0, EvidenceRefusal.None);
                }
                finally { CloseCensus(read.Ticket); }
            }
            finally { _gate.Exit(binding); }
        }

        // [Constraint] pure decisions and exact requested-key qualification have already established the delta's
        //   append/replacement laws. No complete InventoryRecord is rebuilt to validate or memoize this write.
        private Outcome CommitBoundedDelta(WriterGrant grant, ExecutionBinding binding, InventoryCensusRead read,
            InventoryDelta delta, long otherHeld, MonotonicCut cut, CancellationToken cancellation)
        {
            if (read.Status != InventoryCursorRunStatus.Complete || read.Head == null ||
                read.Head.Revision == long.MaxValue || delta == null || _readLimits == null) return Outcome.Unavailable;
            if (!DeltaFits(read, binding, delta, otherHeld)) return Outcome.Unavailable;
            Outcome ended = Late(cut, cancellation);
            if (ended != Outcome.Done) return ended;
            byte[] frame = InventoryFormat.EncodeFrame(binding, read.Head.Revision + 1, delta, read.Head.TailDigest);
            _gate.MarkActing(binding, true);
            InventoryCommit committed;
            try { committed = _store.Commit(grant, binding, read.Head, frame, cut, cancellation); }
            finally { _gate.MarkActing(binding, false); }
            if (committed.Status == InventoryCommitStatus.Committed)
                return Late(cut, cancellation) == Outcome.Done ? Outcome.Done : Outcome.Uncertain;
            if (committed.Status == InventoryCommitStatus.Stale || committed.Status == InventoryCommitStatus.Closed)
                return Outcome.Stale;
            if (committed.Status == InventoryCommitStatus.EndedUnestablished || committed.Status == InventoryCommitStatus.Conflict)
                return Outcome.Uncertain;
            ended = Late(cut, cancellation);
            return committed.Status == InventoryCommitStatus.NotPublished && ended != Outcome.Done ? ended : Outcome.Unavailable;
        }

        private bool DeltaFits(InventoryCensusRead read, ExecutionBinding binding, InventoryDelta delta, long otherHeld)
        {
            if (_readLimits == null || delta == null) return false;
            long peak = InventoryDeltaMemory.EncodingPeak(delta, InventoryReadMemoryCharge.Binding(binding));
            long native = InventoryReadMemoryCharge.NativeContext(binding);
            if (otherHeld < 0 || read.HeldBytes > _readLimits.MaxStateBytesPerRead ||
                otherHeld > _readLimits.MaxStateBytesPerRead - read.HeldBytes ||
                native > _readLimits.MaxStateBytesPerRead - read.HeldBytes - otherHeld ||
                peak > _readLimits.MaxStateBytesPerRead - read.HeldBytes - otherHeld - native) return false;
            return true;
        }
    }
}
