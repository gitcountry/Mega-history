// ◆ Original-pin handoff census, without copying the original outstanding jobs and frame pins into the handoff.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Assesses_EvidenceCompleteness;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    internal sealed partial class InventoryCommitter
    {
        private HandoffAnswer BindHandoffBounded(HandoffRequest request, CancellationToken cancellation)
        {
            if (request == null || !ValidGrant(request.Grant) || string.IsNullOrEmpty(request.TerminalIdentity))
                return HandoffOf(HandoffStatus.Refused, null, HandoffOwedReason.None, EvidenceRefusal.Invalid);
            ExecutionBinding binding = request.Grant.Binding;
            Outcome late = Late(request.Cut, cancellation);
            if (late != Outcome.Done) return HandoffOf(HandoffStatusOf(late), null, HandoffOwedReason.None, EvidenceRefusal.None);
            HandoffAnswer existing = ReadExistingHandoff(request, binding, cancellation);
            if (existing != null) return existing;
            InventoryReadAdmission historyHold = _terms.BeginOperation(binding);
            if (historyHold == null) return HandoffOf(HandoffStatus.Unavailable, null, HandoffOwedReason.None, EvidenceRefusal.None);
            try
            {
                Outcome failed;
                ReadExecutionResult history = ReadHistorySummary(binding, new ExecutionReadExpectation(null, 0, null),
                    request.Cut, cancellation, out failed, true, 1024 + InventoryDeltaMemory.GrantInput(request.Grant) +
                        InventoryReadMemoryCharge.Text(request.TerminalIdentity));
                if (failed != Outcome.Done) return HandoffOf(HandoffStatusOf(failed), null, HandoffOwedReason.None,
                    failed == Outcome.Refused ? EvidenceRefusal.Conflict : EvidenceRefusal.None);
                HandoffAnswer durability = Durability(history, binding, request.TerminalIdentity);
                if (durability != null) return durability;
                long historyBytes = InventoryHistoryMemory.Summary(history.Page.Pin, history.Page.Summary);
                if (!_gate.Enter(binding, request.Cut, cancellation))
                    return HandoffOf(HandoffStatusOf(Lapse(request.Cut, cancellation)), null, HandoffOwedReason.None, EvidenceRefusal.None);
                try
                {
                    InventoryCensusRead read = WriteCensus(binding, null, EvidenceReadSelection.ForSummary(),
                        0, null, request.Cut, cancellation);
                    try
                    {
                        Outcome outcome = WriteReadOutcome(read.Status);
                        if (outcome != Outcome.Done) return HandoffOf(HandoffStatusOf(outcome), null,
                            HandoffOwedReason.None, outcome == Outcome.Refused ? EvidenceRefusal.Foreign : EvidenceRefusal.None);
                        InventoryCensus census = read.Census;
                        if (census.Handoff != null) return BoundAlready(census.Handoff, request.TerminalIdentity);
                        InventoryReadPin pin = WritePin(binding, read);
                        bool? retired;
                        outcome = AllProducersRetired(binding, pin, census.Producers, historyBytes + read.HeldBytes,
                            request.Cut, cancellation, out retired);
                        if (outcome != Outcome.Done) return HandoffOf(HandoffStatusOf(outcome), null, HandoffOwedReason.None, EvidenceRefusal.None);
                        var view = new HandoffCensus(pin, history.Page.Pin, census.Jobs, retired, true);
                        HandoffDecision decision = _obligations.HandoffWork(view, request.TerminalIdentity, request.TemporaryFramesRemoved);
                        if (!decision.Established)
                            return HandoffOf(HandoffStatus.Unavailable, null, HandoffOwedReason.None, EvidenceRefusal.None);
                        if (decision.Owed != HandoffOwedReason.None || decision.Proposal == null)
                            return HandoffOf(HandoffStatus.Owed, null, decision.Owed, EvidenceRefusal.None);
                        Handoff proposal = decision.Proposal;
                        var handoff = new Handoff(proposal.TerminalIdentity, proposal.FrozenJobCount,
                            read.Head.Revision + 1, request.Grant.Epoch);
                        ImmutableArray<CleanupDuty> duties = decision.TemporaryFrames == null ?
                            ImmutableArray<CleanupDuty>.Empty : ImmutableArray.Create(decision.TemporaryFrames);
                        var delta = new InventoryDelta(Producers(), Items(), Qualifications(), Gaps(), 0,
                            ImmutableArray<JobSummary>.Empty, handoff, null, duties, null,
                            ImmutableArray<InventoryUseAppend>.Empty,
                            new InventoryHandoffBasis(handoff, read.Head, request.TemporaryFramesRemoved));
                        outcome = CommitBoundedDelta(request.Grant, binding, read, delta, 0, request.Cut, cancellation);
                        return outcome == Outcome.Done ? HandoffOf(HandoffStatus.Bound, handoff, HandoffOwedReason.None, EvidenceRefusal.None) :
                            HandoffOf(HandoffStatusOf(outcome), null, HandoffOwedReason.None, EvidenceRefusal.None);
                    }
                    finally { CloseCensus(read.Ticket); }
                }
                finally { _gate.Exit(binding); }
            }
            finally { _terms.EndOperation(historyHold); }
        }

        // [Constraint] unknown/partial producer enumeration never establishes all retired. Each row is selected at
        //   the same original pin and full-prefix qualified; a positive live producer may disprove retirement early.
        private Outcome AllProducersRetired(ExecutionBinding binding, InventoryReadPin pin, long? count,
            long otherHeld, MonotonicCut cut, CancellationToken cancellation, out bool? retired)
        {
            retired = null;
            if (!count.HasValue) return Outcome.Done;
            if (count.Value < 0) return Outcome.Unavailable;
            long index = 0;
            while (index < count.Value)
            {
                InventoryCensusRead read = WriteCensus(binding, pin, EvidenceReadSelection.ForProducers(), index, null, cut, cancellation);
                try
                {
                    Outcome outcome = WriteReadOutcome(read.Status);
                    if (outcome != Outcome.Done) return outcome;
                    if (read.HeldBytes > _readLimits.MaxStateBytesPerRead || otherHeld < 0 ||
                        otherHeld > _readLimits.MaxStateBytesPerRead - read.HeldBytes) return Outcome.Unavailable;
                    ProducerSummary producer = read.Row == null ? null : read.Row.Producer;
                    if (producer == null || read.Census.Producers != count) return Outcome.Unavailable;
                    if (producer.Standing != ProducerStanding.Retired) { retired = false; return Outcome.Done; }
                    index++;
                }
                finally { CloseCensus(read.Ticket); }
            }
            retired = true;
            return Late(cut, cancellation);
        }

        private HandoffAnswer ReadExistingHandoff(HandoffRequest request, ExecutionBinding binding,
            CancellationToken cancellation)
        {
            if (!_gate.Enter(binding, request.Cut, cancellation))
                return HandoffOf(HandoffStatusOf(Lapse(request.Cut, cancellation)), null, HandoffOwedReason.None, EvidenceRefusal.None);
            try
            {
                InventoryCensusRead read = WriteCensus(binding, null, EvidenceReadSelection.ForSummary(), 0, null, request.Cut, cancellation);
                try
                {
                    Outcome outcome = WriteReadOutcome(read.Status);
                    if (outcome != Outcome.Done) return HandoffOf(HandoffStatusOf(outcome), null,
                        HandoffOwedReason.None, outcome == Outcome.Refused ? EvidenceRefusal.Foreign : EvidenceRefusal.None);
                    return read.Census.Handoff == null ? null : BoundAlready(read.Census.Handoff, request.TerminalIdentity);
                }
                finally { CloseCensus(read.Ticket); }
            }
            finally { _gate.Exit(binding); }
        }
    }
}
