// ◆ Original-order trigger sources and owner-reduced job relations/coverage at the same immutable two prefixes.
using System.Collections.Immutable;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Assesses_EvidenceCompleteness;

using System.Threading;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    internal sealed partial class InventoryCommitter
    {
        private Outcome SealTriggerSource(InventorySealBasis basis, CancellationToken cancellation, long ordinal, long held,
            out TriggerSourceView source, out long sourceBytes)
        {
            source = null; sourceBytes = 512;
            CommandFact command = null; LifecycleFact lifecycle = null; EvidenceGap gap = null; JobSummary job = null;
            TriggerSourceKind kind;
            bool known;
            if (ordinal < basis.CommandRows)
            {
                kind = TriggerSourceKind.Command;
                Outcome outcome = SealHistoryRow(basis, cancellation, true, ordinal, held, out command, out lifecycle, out known);
                if (outcome != Outcome.Done) return outcome;
                if (!known || command == null) return Outcome.Unavailable;
                sourceBytes = SealPlus(sourceBytes, _readLimits.MaxDecodedRowBytes);
            }
            else if ((ordinal -= basis.CommandRows) < basis.LifecycleRows)
            {
                kind = TriggerSourceKind.Lifecycle;
                Outcome outcome = SealHistoryRow(basis, cancellation, false, ordinal, held, out command, out lifecycle, out known);
                if (outcome != Outcome.Done) return outcome;
                if (!known || lifecycle == null) return Outcome.Unavailable;
                sourceBytes = SealPlus(sourceBytes, _readLimits.MaxDecodedRowBytes);
            }
            else
            {
                ordinal -= basis.LifecycleRows;
                bool isGap = ordinal < basis.Inventory.Census.Gaps.Value;
                if (!isGap) ordinal -= basis.Inventory.Census.Gaps.Value;
                kind = isGap ? TriggerSourceKind.EvidenceGap : TriggerSourceKind.VideoJob;
                InventoryCensusRead row;
                Outcome outcome = SealRow(basis, cancellation, isGap ? EvidenceReadSelection.ForGaps() : EvidenceReadSelection.ForJobs(),
                    ordinal, held, out row);
                try
                {
                    if (outcome != Outcome.Done) return outcome;
                    if (row.Row == null) return Outcome.Unavailable;
                    gap = row.Row.Gap; job = row.Row.Job;
                    sourceBytes = SealPlus(sourceBytes, row.Row.RetainedBytes);
                }
                finally { CloseCensus(row.Ticket); }
            }
            if (!SealFits(basis, SealPlus(held, sourceBytes))) return Outcome.Unavailable;
            source = new TriggerSourceView(WritePin(basis.Binding, basis.Inventory), basis.Execution.Pin,
                basis.Execution.Summary.Terminal, basis.Execution.Summary.Activation.Settings,
                kind, command, lifecycle, gap, job, true);
            return Outcome.Done;
        }

        private long SealSourceCount(InventorySealBasis basis)
        { return SealPlus(SealPlus(basis.CommandRows, basis.LifecycleRows),
            SealPlus(basis.Inventory.Census.Gaps.Value, basis.Inventory.Census.Jobs.Value)); }

        private Outcome SealTrigger(InventorySealBasis basis, CancellationToken cancellation, TriggerSourceView source, long sourceHeld,
            out TriggerDecision decision, out long held)
        {
            decision = null; held = sourceHeld;
            // [Constraint] count and charge the exact relation before either immutable-array extent is allocated. No
            //   sampled Jobs.Length becomes a census, and no default relation is passed to the pure owner as known
            //   empty.
            long count = 0, references = 0;
            for (long i = 0; i < basis.Inventory.Census.Jobs.Value; i++)
            {
                InventoryCensusRead read;
                Outcome outcome = SealRow(basis, cancellation, EvidenceReadSelection.ForJobs(), i, sourceHeld, out read);
                try
                {
                    if (outcome != Outcome.Done) return outcome;
                    JobSummary job = read.Row == null ? null : read.Row.Job;
                    if (job == null) return Outcome.Unavailable;
                    bool related;
                    outcome = SealRelatesJob(basis, cancellation, source, job, SealPlus(sourceHeld, read.HeldBytes), out related);
                    if (outcome != Outcome.Done) return outcome;
                    if (!related) continue;
                    if (count == int.MaxValue) return Outcome.Unavailable;
                    count++;
                    references = SealPlus(references, InventoryReadMemoryCharge.Job(job.Job));
                    if (!SealFits(basis, SealPlus(sourceHeld, SealPlus(references, 4096 + 32 * count)))) return Outcome.Unavailable;
                }
                finally { CloseCensus(read.Ticket); }
            }
            held = SealPlus(sourceHeld, SealPlus(references, 4096 + 32 * count));
            if (!SealFits(basis, held)) return Outcome.Unavailable;
            var jobs = new JobRef[(int)count];
            int at = 0;
            CoverageFold fold = null;
            long foldBytes = 0;
            for (long i = 0; i < basis.Inventory.Census.Jobs.Value; i++)
            {
                InventoryCensusRead read;
                Outcome outcome = SealRow(basis, cancellation, EvidenceReadSelection.ForJobs(), i, SealPlus(held, foldBytes), out read);
                try
                {
                    if (outcome != Outcome.Done) return outcome;
                    JobSummary job = read.Row == null ? null : read.Row.Job;
                    if (job == null) return Outcome.Unavailable;
                    bool related;
                    outcome = SealRelatesJob(basis, cancellation, source, job, SealPlus(held, SealPlus(foldBytes, read.HeldBytes)), out related);
                    if (outcome != Outcome.Done) return outcome;
                    if (!related) continue;
                    if (at >= jobs.Length) return Outcome.Unavailable;
                    jobs[at++] = job.Job;
                    CoverageJobAssessment coverage;
                    long coverageBytes;
                    outcome = SealJobCoverage(basis, cancellation, job, SealPlus(held, SealPlus(foldBytes, read.HeldBytes)),
                        out coverage, out coverageBytes);
                    if (outcome != Outcome.Done) return outcome;
                    if (!SealFits(basis, SealPlus(held, SealPlus(read.HeldBytes, SealPlus(foldBytes, coverageBytes)))))
                        return Outcome.Unavailable;
                    fold = _obligations.CombineCoverage(fold, coverage);
                    if (fold == null || !fold.Complete) return Outcome.Unavailable;
                    if (coverageBytes > foldBytes) foldBytes = coverageBytes;
                }
                finally { CloseCensus(read.Ticket); }
            }
            if (at != jobs.Length) return Outcome.Unavailable;
            held = SealPlus(held, SealPlus(8192, foldBytes));
            if (!SealFits(basis, held)) return Outcome.Unavailable;
            decision = _obligations.Trigger(source, new TriggerRelations(source.Inventory, source.History,
                ImmutableArray.Create(jobs), true, fold), basis.Execution.Summary.Activation.Policy);
            return decision != null && decision.Established ? Late(basis.Request.Cut, cancellation) : Outcome.Unavailable;
        }

        private Outcome SealRelatesJob(InventorySealBasis basis, CancellationToken cancellation, TriggerSourceView source, JobSummary job,
            long held, out bool related)
        {
            related = false;
            bool? direct = _obligations.RelatesJob(source, job, null);
            if (!direct.HasValue) return Outcome.Unavailable;
            if (direct.Value) { related = true; return Outcome.Done; }
            if (source.Source != TriggerSourceKind.Command) return Outcome.Done;
            for (long i = 0; i < basis.LifecycleRows; i++)
            {
                CommandFact unused; LifecycleFact context; bool known;
                Outcome outcome = SealHistoryRow(basis, cancellation, false, i, held, out unused, out context, out known);
                if (outcome != Outcome.Done) return outcome;
                if (!known || context == null) return Outcome.Unavailable;
                bool? match = _obligations.RelatesJob(source, job, context);
                if (!match.HasValue) return Outcome.Unavailable;
                if (match.Value) { related = true; return Outcome.Done; }
            }
            return Outcome.Done;
        }

        private Outcome SealJobCoverage(InventorySealBasis basis, CancellationToken cancellation, JobSummary job, long held,
            out CoverageJobAssessment coverage, out long coverageBytes)
        {
            coverage = null; coverageBytes = 0;
            if (!SealFits(basis, SealPlus(held, SealPlus(4096, InventoryReadMemoryCharge.Producer(job.Producer) * 8))))
                return Outcome.Unavailable;
            ProducerSummary producer = null;
            if (job.Producer != null)
            {
                InventoryCensusRead read = WriteCensus(basis.Binding, WritePin(basis.Binding, basis.Inventory),
                    EvidenceReadSelection.ForProducers(), 0, job.Producer, basis.Request.Cut, cancellation);
                try
                {
                    Outcome outcome = WriteReadOutcome(read.Status);
                    if (outcome != Outcome.Done) return outcome;
                    if (!SealFits(basis, SealPlus(held, read.HeldBytes))) return Outcome.Unavailable;
                    if (read.Row != null) { producer = read.Row.Producer; held = SealPlus(held, read.Row.RetainedBytes); }
                }
                finally { CloseCensus(read.Ticket); }
            }
            var reports = new EvidenceGap[4];
            long reportBytes = 0;
            if (job.Producer != null)
                for (int slot = 0; slot < 4; slot++)
                {
                    string id = InventoryWriteKeys.FinalReportId(job.Producer, slot);
                    InventoryCensusRead read = WriteKeyCensus(basis.Binding, WritePin(basis.Binding, basis.Inventory),
                        new InventoryWriteKey(InventoryLogRowKind.Gap, id), basis.Request.Cut, cancellation);
                    try
                    {
                        Outcome outcome = WriteReadOutcome(read.Status);
                        if (outcome != Outcome.Done) return outcome;
                        if (!SealFits(basis, SealPlus(held, read.HeldBytes))) return Outcome.Unavailable;
                        if (read.Row != null)
                        {
                            reports[slot] = read.Row.Gap; held = SealPlus(held, read.Row.RetainedBytes);
                            if (read.Row.RetainedBytes > reportBytes) reportBytes = read.Row.RetainedBytes;
                            if (!SealFits(basis, held)) return Outcome.Unavailable;
                        }
                    }
                    finally { CloseCensus(read.Ticket); }
                }
            coverage = _obligations.AssessJobCoverage(new JobCoverageView(WritePin(basis.Binding, basis.Inventory),
                job, producer, producer != null, ImmutableArray.Create(reports), true));
            // [Constraint] the opaque result owns at most one cause: its job/window identities and either that
            //   window's times or one report's times/id. No caller-chosen ranking or internal-field inspection is
            //   needed to charge that retained graph. The input Job plus the largest report conservatively contains
            //   that subset.
            coverageBytes = SealPlus(1024, SealPlus(InventoryDeltaMemory.Job(job), reportBytes));
            return coverage != null && coverage.Complete ? Late(basis.Request.Cut, cancellation) : Outcome.Unavailable;
        }

        private Outcome FirstSealTrigger(InventorySealBasis basis, CancellationToken cancellation, long ordinal, TriggerDecision candidate,
            long held, out bool first)
        {
            first = true;
            for (long i = 0; i < ordinal; i++)
            {
                TriggerSourceView source; long bytes;
                Outcome outcome = SealTriggerSource(basis, cancellation, i, held, out source, out bytes);
                if (outcome != Outcome.Done) return outcome;
                TriggerDecision earlier; long earlierHeld;
                outcome = SealTrigger(basis, cancellation, source, SealPlus(held, bytes), out earlier, out earlierHeld);
                if (outcome != Outcome.Done) return outcome;
                if (earlier.Trigger != null && string.Equals(earlier.Trigger.TriggerId, candidate.Trigger.TriggerId))
                { first = false; return Outcome.Done; }
            }
            return Outcome.Done;
        }
    }
}
