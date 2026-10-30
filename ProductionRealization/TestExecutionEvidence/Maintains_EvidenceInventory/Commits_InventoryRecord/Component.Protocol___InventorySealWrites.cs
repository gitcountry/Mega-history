// ◆ Current bounded seal: qualified two-prefix decisions, original ordered row streaming, atomic native publication.
using System.Collections.Immutable;
using System.Threading;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Assesses_EvidenceCompleteness;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    internal sealed partial class InventoryCommitter
    {
        private SealAnswer SealEvidenceSourceBounded(SealRequest request, CancellationToken cancellation)
        {
            if (request == null || !ValidGrant(request.Grant)) return SealOf(SealStatus.Refused, null, EvidenceRefusal.Invalid);
            ExecutionBinding binding = request.Grant.Binding;
            Outcome outcome = Late(request.Cut, cancellation);
            if (outcome != Outcome.Done) return SealOf(SealStatusOf(outcome), null, EvidenceRefusal.None);
            SealAnswer existing = EstablishedSealBounded(request, cancellation);
            if (existing != null) return existing;
            InventoryReadAdmission operation = _terms.BeginOperation(binding);
            if (operation == null) return SealOf(SealStatus.Unavailable, null, EvidenceRefusal.None);
            InventoryCensusRead inventory = null;
            try
            {
                ReadExecutionResult history = ReadHistorySummary(binding, new ExecutionReadExpectation(null, 0, null),
                    request.Cut, cancellation, out outcome, true, 2048 + InventoryDeltaMemory.GrantInput(request.Grant));
                if (outcome != Outcome.Done) return SealOf(SealStatusOf(outcome), null,
                    outcome == Outcome.Refused ? EvidenceRefusal.Conflict : EvidenceRefusal.None);
                ExecutionSummary summary = history != null && history.Status == ReadExecutionStatus.Ready && history.Page != null ? history.Page.Summary : null;
                if (summary == null || summary.Activation == null || summary.Terminal == null || summary.RecordingClosure == null)
                    return EstablishedSealBounded(request, cancellation) ?? NotReady(SealNotReadyReason.SourceUnread);
                if (!InventoryFormat.SameBinding(binding, summary.Activation.Binding)) return SealOf(SealStatus.Refused, null, EvidenceRefusal.Conflict);
                // Re-read CURRENT inventory after history. No ER call is made while the own gate is held.
                if (!_gate.Enter(binding, request.Cut, cancellation)) return SealOf(SealStatusOf(Lapse(request.Cut, cancellation)), null, EvidenceRefusal.None);
                try
                {
                    inventory = WriteCensus(binding, null, EvidenceReadSelection.ForSummary(), 0, null, request.Cut, cancellation);
                    outcome = WriteReadOutcome(inventory.Status);
                    if (outcome != Outcome.Done) return SealOf(SealStatusOf(outcome), null,
                        outcome == Outcome.Refused ? EvidenceRefusal.Foreign : EvidenceRefusal.None);
                    if (inventory.Census.Source != null) return ExistingSealAnswer(request, inventory.Census, cancellation);
                    if (inventory.Census.Handoff != null && !string.Equals(inventory.Census.Handoff.TerminalIdentity, summary.Terminal.Identity))
                        return SealOf(SealStatus.Refused, null, EvidenceRefusal.Conflict);
                    if (summary.Activation.Settings == null || summary.Activation.Policy == null ||
                        !inventory.Census.Items.HasValue || !inventory.Census.Jobs.HasValue ||
                        !inventory.Census.Producers.HasValue || !inventory.Census.Gaps.HasValue || inventory.Head.Revision == long.MaxValue)
                        return NotReady(SealNotReadyReason.SourceUnread);
                }
                finally { _gate.Exit(binding); }
                // The ER pin carries the caller's spelling (HistoryCommitter builds it from the request); the sealed pin
                // names the record's own, like the manifest prefix and reference (CommitSeal).
                ExecutionHistoryPin read = history.Page.Pin;
                var execution = new SealedExecution(new ExecutionHistoryPin(summary.Activation.Binding, read.Revision,
                    read.CommittedEndOffset, read.TailDigest), summary);
                long held = SealPlus(8192 + InventoryDeltaMemory.GrantInput(request.Grant),
                    SealPlus(inventory.HeldBytes, SealPlus(InventoryHistoryMemory.Summary(execution.Pin, summary), InventorySealMemory.Control(binding))));
                // [Constraint] the seal holds its own operation and at most one row read. Every retained census or
                //   row graph is charged in held/otherHeld against this operation's one allowance (SealFits), so its
                //   cursor custody is returned before the next read starts; a later CloseCensus of it is a no-op.
                CloseCensus(inventory.Ticket);
                if (held > _readLimits.MaxStateBytesPerRead) return SealOf(SealStatus.Unavailable, null, EvidenceRefusal.None);
                bool? retired;
                outcome = AllProducersRetired(binding, WritePin(binding, inventory), inventory.Census.Producers, held,
                    request.Cut, cancellation, out retired);
                if (outcome != Outcome.Done) return SealOf(SealStatusOf(outcome), null, EvidenceRefusal.None);
                bool? terminal = inventory.Census.PendingJobs.HasValue ? inventory.Census.PendingJobs.Value == 0 : (bool?)null;
                var initial = new InventorySealBasis(request, inventory, execution, held, 0, 0);
                SealDecision prerequisites = _obligations.SealReadiness(SealCensusOf(initial, null, null,
                    SeriesAssessment.Present, retired, terminal, null, null, null), execution);
                if (retired != true || terminal != true || inventory.Census.Handoff == null)
                    return new SealAnswer(SealStatus.NotReady, null, prerequisites.NotReady, EvidenceRefusal.None);
                long commands, lifecycle;
                outcome = SealHistoryCount(initial, cancellation, true, out commands);
                if (outcome != Outcome.Done) return SealOf(SealStatusOf(outcome), null, EvidenceRefusal.None);
                outcome = SealHistoryCount(initial, cancellation, false, out lifecycle);
                if (outcome != Outcome.Done) return SealOf(SealStatusOf(outcome), null, EvidenceRefusal.None);
                if (summary.DistinctCommandCount.HasValue && summary.DistinctCommandCount.Value != commands || summary.LifecycleCount != lifecycle)
                    return NotReady(SealNotReadyReason.SourceUnread);
                var basis = new InventorySealBasis(request, inventory, execution, held, commands, lifecycle);
                SeriesAssessment series;
                outcome = SealSeriesCheck(basis, cancellation, out series);
                if (outcome != Outcome.Done) return SealOf(SealStatusOf(outcome), null, EvidenceRefusal.None);
                bool required = false;
                long retirements = 0;
                for (long i = 0; i < inventory.Census.Items.Value; i++)
                {
                    InventoryCensusRead row; SealEntryDecision entry;
                    outcome = SealEntry(basis, cancellation, i, 0, out row, out entry);
                    try
                    {
                        if (outcome != Outcome.Done) return SealOf(SealStatusOf(outcome), null, EvidenceRefusal.None);
                        if (entry == null || entry.Entry == null) return new SealAnswer(SealStatus.NotReady, null,
                            entry == null ? ImmutableArray.Create(SealNotReadyReason.PayloadUnverified) : entry.NotReady, EvidenceRefusal.None);
                        if (!row.Row.Item.DeletionEstablished && entry.Entry.Payload == SealedPayload.Retired) retirements++;
                        required |= entry.DefectGap != null && entry.DefectGap.Requirement == EvidenceRequirement.Required;
                    }
                    finally { CloseCensus(row.Ticket); }
                }
                for (long i = 0; i < inventory.Census.Gaps.Value; i++)
                {
                    InventoryCensusRead row;
                    outcome = SealRow(basis, cancellation, EvidenceReadSelection.ForGaps(), i, 0, out row);
                    try
                    {
                        if (outcome != Outcome.Done) return SealOf(SealStatusOf(outcome), null, EvidenceRefusal.None);
                        if (row.Row == null || row.Row.Gap == null) return NotReady(SealNotReadyReason.SourceUnread);
                        required |= row.Row.Gap.Requirement == EvidenceRequirement.Required;
                    }
                    finally { CloseCensus(row.Ticket); }
                }
                bool assessedRequired;
                outcome = SealAssessedRequired(basis, cancellation, out assessedRequired);
                if (outcome != Outcome.Done) return SealOf(SealStatusOf(outcome), null, EvidenceRefusal.None);
                required |= assessedRequired;
                long triggers;
                outcome = SealTriggerCount(basis, cancellation, null, out triggers);
                if (outcome != Outcome.Done) return SealOf(SealStatusOf(outcome), null, EvidenceRefusal.None);
                SealDecision decision = _obligations.SealReadiness(SealCensusOf(basis, triggers, null, series,
                    retired, terminal, true, required, true), execution);
                if (decision == null || !decision.Completeness.HasValue) return new SealAnswer(SealStatus.NotReady, null,
                    decision == null ? ImmutableArray.Create(SealNotReadyReason.SourceUnread) : decision.NotReady, EvidenceRefusal.None);
                long gaps;
                outcome = SealGapCount(basis, cancellation, decision.SeriesDefectGap, null, out gaps);
                if (outcome != Outcome.Done) return SealOf(SealStatusOf(outcome), null, EvidenceRefusal.None);
                outcome = SealSweep(basis, cancellation);
                if (outcome != Outcome.Done) return SealOf(SealStatusOf(outcome), null, EvidenceRefusal.None);
                return CommitSeal(basis, cancellation, decision, triggers, gaps, retirements);
            }
            finally { if (inventory != null) CloseCensus(inventory.Ticket); _terms.EndOperation(operation); }
        }

        private SealAnswer EstablishedSealBounded(SealRequest request, CancellationToken cancellation)
        {
            ExecutionBinding binding = request.Grant.Binding;
            if (!_gate.Enter(binding, request.Cut, cancellation)) return SealOf(SealStatusOf(Lapse(request.Cut, cancellation)), null, EvidenceRefusal.None);
            try
            {
                InventoryCensusRead read = WriteCensus(binding, null, EvidenceReadSelection.ForSummary(), 0, null, request.Cut, cancellation);
                try
                {
                    Outcome outcome = WriteReadOutcome(read.Status);
                    if (outcome != Outcome.Done) return SealOf(SealStatusOf(outcome), null,
                        outcome == Outcome.Refused ? EvidenceRefusal.Foreign : EvidenceRefusal.None);
                    return read.Census.Source == null ? null : ExistingSealAnswer(request, read.Census, cancellation);
                }
                finally { CloseCensus(read.Ticket); }
            }
            finally { _gate.Exit(binding); }
        }

        private SealAnswer ExistingSealAnswer(SealRequest request, InventoryCensus census, CancellationToken cancellation)
        {
            SourceManifest descriptor = SourceDescriptor(census);
            Outcome outcome = Late(request.Cut, cancellation);
            return outcome == Outcome.Done ? SealOf(SealStatus.Existing, descriptor, EvidenceRefusal.None) :
                SealOf(SealStatusOf(outcome), null, EvidenceRefusal.None);
        }

        private Outcome SealHistoryCount(InventorySealBasis basis, CancellationToken cancellation, bool commands, out long count)
        {
            count = 0;
            while (true)
            {
                CommandFact command; LifecycleFact lifecycle; bool known;
                Outcome outcome = SealHistoryRow(basis, cancellation, commands, count, 0, out command, out lifecycle, out known);
                if (outcome != Outcome.Done) return outcome;
                if (!known) return Outcome.Unavailable;
                if (command == null && lifecycle == null) return Late(basis.Request.Cut, cancellation);
                if (count == long.MaxValue) return Outcome.Unavailable;
                count++;
            }
        }

        private static SealCensus SealCensusOf(InventorySealBasis basis, long? triggers, long? gaps,
            SeriesAssessment series, bool? retired, bool? terminal, bool? payloads, bool? required, bool? instances)
        {
            InventoryCensus census = basis.Inventory.Census;
            var counts = new SealedSourceCounts(basis.Execution.Summary.DistinctCommandCount,
                basis.Execution.Summary.LifecycleCount, census.Items, census.Jobs, triggers, gaps);
            SampleSeriesReference reference = census.Series == null ? null :
                new SampleSeriesReference(census.Samples, census.Series.Digest, census.Series.Revision);
            return new SealCensus(WritePin(basis.Binding, basis.Inventory), basis.Execution.Pin, census.Handoff,
                counts, reference, series, true, retired, terminal, payloads, required, instances);
        }

        private Outcome SealSeriesCheck(InventorySealBasis basis, CancellationToken cancellation, out SeriesAssessment assessment)
        {
            assessment = SeriesAssessment.Present;
            InventoryCensus census = basis.Inventory.Census;
            if (census.Series == null) return Outcome.Done;
            StoredSeriesPage read = _store.ReadSeriesPage(basis.Binding, census.Series.End,
                new SampleSeriesReference(census.Samples, census.Series.Digest, census.Series.Revision), true, 0, 0,
                _readLimits.MaxStateBytesPerRead - basis.HeldBytes, _readLimits.MaxDecodedRowBytes, basis.Request.Cut, cancellation);
            Outcome outcome = Late(basis.Request.Cut, cancellation);
            if (outcome != Outcome.Done) return outcome;
            assessment = read.Status == StoredSeriesPageStatus.Found ? SeriesAssessment.Present :
                read.Status == StoredSeriesPageStatus.Absent ? SeriesAssessment.ConfirmedAbsent :
                read.Status == StoredSeriesPageStatus.Corrupt ? SeriesAssessment.ConfirmedMismatch : SeriesAssessment.Unreadable;
            return Outcome.Done;
        }

        private Outcome SealTriggerCount(InventorySealBasis basis, CancellationToken cancellation,
            IInventorySealWrite writer, out long count)
        {
            count = 0;
            for (long i = 0; i < SealSourceCount(basis); i++)
            {
                TriggerSourceView source; long bytes;
                Outcome outcome = SealTriggerSource(basis, cancellation, i, 0, out source, out bytes);
                if (outcome != Outcome.Done) return outcome;
                TriggerDecision trigger; long held;
                outcome = SealTrigger(basis, cancellation, source, bytes, out trigger, out held);
                if (outcome != Outcome.Done) return outcome;
                if (trigger.Trigger == null) continue;
                bool first;
                outcome = FirstSealTrigger(basis, cancellation, i, trigger, held, out first);
                if (outcome != Outcome.Done) return outcome;
                if (!first) continue;
                if (count == long.MaxValue) return Outcome.Unavailable;
                count++;
                if (writer != null)
                {
                    if (!SealEncodingFits(basis, held, held)) return Outcome.Unavailable;
                    outcome = SealAppend(basis, cancellation, writer, InventoryFormat.EncodeTrigger(trigger.Trigger));
                    if (outcome != Outcome.Done) return outcome;
                }
            }
            return Outcome.Done;
        }
    }
}
