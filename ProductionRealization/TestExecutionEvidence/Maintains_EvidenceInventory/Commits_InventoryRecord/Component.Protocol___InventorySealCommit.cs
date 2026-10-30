// ◆ Row-by-row canonical source emission and final serialized head recheck; the descriptor has real digest/revision.
using System.Threading;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Assesses_EvidenceCompleteness;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    internal sealed partial class InventoryCommitter
    {
        private SealAnswer CommitSeal(InventorySealBasis basis, CancellationToken cancellation, SealDecision decision,
            long triggers, long gaps, long retirements)
        {
            var policy = basis.Execution.Summary.Activation.Policy;
            InventoryCensus census = basis.Inventory.Census;
            SampleSeriesReference series = census.Series == null ? null :
                new SampleSeriesReference(census.Samples, census.Series.Digest, census.Series.Revision);
            // Reopened source headers contain both the separately frozen policy and the original ER Summary's
            // policy. Admit that full returned graph too, rather than writing a source this composition cannot read.
            long descriptor = SealPlus(2048, SealPlus(InventoryHistoryMemory.Summary(basis.Execution.Pin, basis.Execution.Summary),
                SealPlus(FrozenPolicyMemory.Charge(basis.Binding, policy), InventoryReadMemoryCharge.Binding(basis.Binding))));
            if (descriptor > _readLimits.MaxDecodedRowBytes || !SealFits(basis, descriptor))
                return SealOf(SealStatus.Unavailable, null, EvidenceRefusal.None);
            InventoryCommitStatus? failed;
            // The sealed manifest prefix, its digest and the answered reference keep the execution record's own
            // spelling; an execution-id alias caller never respells the source.
            ExecutionBinding recorded = basis.Execution.Summary.Activation.Binding;
            IInventorySealWrite writer = _store.BeginSeal(basis.Request.Grant, recorded, basis.Inventory.Head,
                retirements, InventorySealMemory.Control(basis.Binding), basis.Request.Cut, cancellation, out failed);
            if (writer == null) return SealOf(SealStatusOf(SealStageOutcome(failed ?? InventoryCommitStatus.Unavailable,
                basis, cancellation)), null, EvidenceRefusal.None);
            try
            {
                long emittedRetirements = 0;
                for (long i = 0; i < census.Items.Value; i++)
                {
                    InventoryCensusRead read; SealEntryDecision entry;
                    Outcome outcome = SealEntry(basis, cancellation, i, 0, out read, out entry);
                    try
                    {
                        if (outcome != Outcome.Done) return SealOf(SealStatusOf(outcome), null, EvidenceRefusal.None);
                        if (entry == null || entry.Entry == null) return NotReady(SealNotReadyReason.PayloadUnverified);
                        ItemSummary item = read.Row.Item;
                        if (item.DeletionEstablished || entry.Entry.Payload != SealedPayload.Retired) continue;
                        if (!SealEncodingFits(basis, read.HeldBytes, read.Row.RetainedBytes + 1024))
                            return SealOf(SealStatus.Unavailable, null, EvidenceRefusal.None);
                        outcome = SealAppend(basis, cancellation, writer, InventoryFormat.EncodeSealItemHeader(RetentionHeader(item, true)));
                        if (outcome != Outcome.Done) return SealOf(SealStatusOf(outcome), null, EvidenceRefusal.None);
                        emittedRetirements++;
                    }
                    finally { CloseCensus(read.Ticket); }
                }
                if (emittedRetirements != retirements) return SealOf(SealStatus.Unavailable, null, EvidenceRefusal.None);
                if (!SealEncodingFits(basis, 0, 256)) return SealOf(SealStatus.Unavailable, null, EvidenceRefusal.None);
                Outcome end = SealAppend(basis, cancellation, writer, InventoryFormat.EncodeSealDeltaBeforeSource());
                if (end != Outcome.Done) return SealOf(SealStatusOf(end), null, EvidenceRefusal.None);
                end = SealStageOutcome(writer.BeginSource(), basis, cancellation);
                if (end != Outcome.Done) return SealOf(SealStatusOf(end), null, EvidenceRefusal.None);
                end = SealAppend(basis, cancellation, writer, InventoryFormat.EncodeSourceCount(census.Items));
                if (end != Outcome.Done) return SealOf(SealStatusOf(end), null, EvidenceRefusal.None);
                for (long i = 0; i < census.Items.Value; i++)
                {
                    InventoryCensusRead read; SealEntryDecision entry;
                    end = SealEntry(basis, cancellation, i, 0, out read, out entry);
                    try
                    {
                        if (end != Outcome.Done) return SealOf(SealStatusOf(end), null, EvidenceRefusal.None);
                        if (entry == null || entry.Entry == null) return NotReady(SealNotReadyReason.PayloadUnverified);
                        end = WriteSealEntry(basis, cancellation, read, entry.Entry, writer);
                        if (end != Outcome.Done) return SealOf(SealStatusOf(end), null, EvidenceRefusal.None);
                    }
                    finally { CloseCensus(read.Ticket); }
                }
                end = SealAppend(basis, cancellation, writer, InventoryFormat.EncodeSourceCount(census.Jobs));
                if (end != Outcome.Done) return SealOf(SealStatusOf(end), null, EvidenceRefusal.None);
                for (long i = 0; i < census.Jobs.Value; i++)
                {
                    InventoryCensusRead read;
                    end = SealRow(basis, cancellation, EvidenceReadSelection.ForJobs(), i, 0, out read);
                    try
                    {
                        if (end != Outcome.Done) return SealOf(SealStatusOf(end), null, EvidenceRefusal.None);
                        JobSummary job = read.Row == null ? null : read.Row.Job;
                        if (job == null || !SealEncodingFits(basis, read.HeldBytes, read.Row.RetainedBytes + 1024))
                            return SealOf(SealStatus.Unavailable, null, EvidenceRefusal.None);
                        // Exact original attempt summary, including unavailable null. No attempt is reconstructed
                        // from current worker state, a count, another job or a newly opened process.
                        var sealedJob = new SealedJob(job.Job, job.Producer, job.TriggerClass, job.Disposition,
                            job.VerifiedOutput, job.Failure, job.Windows, job.Attempts);
                        end = SealAppend(basis, cancellation, writer, InventoryFormat.EncodeSealedJob(sealedJob));
                        if (end != Outcome.Done) return SealOf(SealStatusOf(end), null, EvidenceRefusal.None);
                    }
                    finally { CloseCensus(read.Ticket); }
                }
                end = SealAppend(basis, cancellation, writer, InventoryFormat.EncodeSourceCount(triggers));
                if (end != Outcome.Done) return SealOf(SealStatusOf(end), null, EvidenceRefusal.None);
                long emitted;
                end = SealTriggerCount(basis, cancellation, writer, out emitted);
                if (end != Outcome.Done || emitted != triggers) return SealOf(SealStatusOf(end == Outcome.Done ? Outcome.Unavailable : end), null, EvidenceRefusal.None);
                long policyGraph = FrozenPolicyMemory.Charge(basis.Binding, policy);
                if (!SealEncodingFits(basis, 0, SealPlus(policyGraph, 512))) return SealOf(SealStatus.Unavailable, null, EvidenceRefusal.None);
                end = SealAppend(basis, cancellation, writer, InventoryFormat.EncodeSourcePolicy(policy, series, decision.Completeness.Value));
                if (end != Outcome.Done) return SealOf(SealStatusOf(end), null, EvidenceRefusal.None);
                end = SealAppend(basis, cancellation, writer, InventoryFormat.EncodeSourceCount(gaps));
                if (end != Outcome.Done) return SealOf(SealStatusOf(end), null, EvidenceRefusal.None);
                end = SealGapCount(basis, cancellation, decision.SeriesDefectGap, writer, out emitted);
                if (end != Outcome.Done || emitted != gaps) return SealOf(SealStatusOf(end == Outcome.Done ? Outcome.Unavailable : end), null, EvidenceRefusal.None);
                long historyGraph = InventoryHistoryMemory.Summary(basis.Execution.Pin, basis.Execution.Summary);
                if (!SealEncodingFits(basis, 0, historyGraph)) return SealOf(SealStatus.Unavailable, null, EvidenceRefusal.None);
                end = SealAppend(basis, cancellation, writer, InventoryFormat.EncodePinnedExecution(basis.Execution));
                if (end != Outcome.Done) return SealOf(SealStatusOf(end), null, EvidenceRefusal.None);
                end = SealStageOutcome(writer.EndSource(), basis, cancellation);
                if (end != Outcome.Done) return SealOf(SealStatusOf(end), null, EvidenceRefusal.None);
                string digest = writer.ManifestDigest;
                if (!InventoryFormat.ValidDigest(digest)) return SealOf(SealStatus.Unavailable, null, EvidenceRefusal.None);
                if (!_gate.Enter(basis.Binding, basis.Request.Cut, cancellation))
                    return SealOf(SealStatusOf(Lapse(basis.Request.Cut, cancellation)), null, EvidenceRefusal.None);
                InventoryCommit committed;
                try
                {
                    // The retained tail is an admitted native-operation lifetime, not a held authority ledger
                    // gate. Complete rechecks the authoritative expected head immediately before accepted writes.
                    _gate.MarkActing(basis.Binding, true);
                    try { committed = writer.Complete(); }
                    finally { _gate.MarkActing(basis.Binding, false); }
                }
                finally { _gate.Exit(basis.Binding); }
                if (committed == null) return SealOf(SealStatus.Uncertain, null, EvidenceRefusal.None);
                if (committed.Status != InventoryCommitStatus.Committed)
                    return SealOf(SealStatusOf(SealStageOutcome(committed.Status, basis, cancellation)), null, EvidenceRefusal.None);
                if (Late(basis.Request.Cut, cancellation) != Outcome.Done) return SealOf(SealStatus.Uncertain, null, EvidenceRefusal.None);
                if (committed.Head == null || committed.Head.Revision != basis.Inventory.Head.Revision + 1)
                    return SealOf(SealStatus.Uncertain, null, EvidenceRefusal.None);
                var counts = new SealedSourceCounts(basis.Execution.Summary.DistinctCommandCount,
                    basis.Execution.Summary.LifecycleCount, census.Items, census.Jobs, triggers, gaps);
                var reference = new SealedSourceReference(recorded, digest, committed.Head.Revision, SealedSourceEncoding.PinnedManifest);
                return SealOf(SealStatus.Sealed, new SourceManifest(reference, counts, policy, series,
                    decision.Completeness.Value, basis.Execution), EvidenceRefusal.None);
            }
            finally { writer.Close(); }
        }

        private Outcome SealStageOutcome(InventoryCommitStatus status, InventorySealBasis basis, CancellationToken cancellation)
        {
            if (status == InventoryCommitStatus.Stale || status == InventoryCommitStatus.Closed) return Outcome.Stale;
            if (status == InventoryCommitStatus.EndedUnestablished || status == InventoryCommitStatus.Conflict) return Outcome.Uncertain;
            Outcome ended = Late(basis.Request.Cut, cancellation);
            return ended != Outcome.Done ? ended : status == InventoryCommitStatus.Committed ? Outcome.Done : Outcome.Unavailable;
        }
    }
}
