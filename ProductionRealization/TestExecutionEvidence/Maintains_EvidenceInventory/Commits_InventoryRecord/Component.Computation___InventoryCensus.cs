// ◆ The inventory's fold laws and row identities, without retaining the inventory ledgers.
using Mega.TestExecution.Maintains_ExecutionRecord;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    internal static class InventoryCensusRules
    {
        internal static bool SameCommand(CommandReference a, CommandReference b)
        { return a == null || b == null ? a == null && b == null :
            InventoryFormat.SameExecution(a.ExecutionId, b.ExecutionId) && a.Sequence == b.Sequence &&
            string.Equals(a.AdmissionId, b.AdmissionId); }
        internal static InventoryCensus Empty()
        { return new InventoryCensus(0, 0, null, null, null, 0, 0, 0, 0, 0, 0, 0, 0, 0,
            0, new InventoryHead(0, 0, InventoryFormat.GenesisDigest)); }

        internal static bool IsAppendIdentity(InventoryLogRow row)
        { return row.Kind == InventoryLogRowKind.Qualification || row.Kind == InventoryLogRowKind.Gap ||
            row.Kind == InventoryLogRowKind.ItemUse && !row.LegacyUses; }

        internal static bool NeedsProbe(InventoryLogRow row)
        {
            return IsAppendIdentity(row) || KnownReplacementKey(row);
        }

        internal static bool IdentityRow(InventoryLogRow row)
        {
            return row.Kind == InventoryLogRowKind.Producer || row.Kind == InventoryLogRowKind.Item ||
                row.Kind == InventoryLogRowKind.Qualification || row.Kind == InventoryLogRowKind.Gap ||
                row.Kind == InventoryLogRowKind.Job || row.Kind == InventoryLogRowKind.Cleanup ||
                row.Kind == InventoryLogRowKind.Command || row.Kind == InventoryLogRowKind.ItemUse && !row.LegacyUses;
        }

        internal static bool KnownReplacementKey(InventoryLogRow row)
        {
            switch (row.Kind)
            {
                case InventoryLogRowKind.Producer:
                    return row.Producer != null && row.Producer.Producer != null &&
                        !string.IsNullOrEmpty(row.Producer.Producer.ProducerId);
                case InventoryLogRowKind.Item:
                    return row.Item != null && row.Item.Item != null && !string.IsNullOrEmpty(row.Item.Item.ItemId);
                case InventoryLogRowKind.Job:
                    return row.Job != null && row.Job.Job != null && !string.IsNullOrEmpty(row.Job.Job.JobId);
                case InventoryLogRowKind.Cleanup:
                    return row.Cleanup != null && !string.IsNullOrEmpty(row.Cleanup.DutyId);
                case InventoryLogRowKind.Command:
                    return row.Command != null && row.Command.Admission != null &&
                        row.Command.Admission.Reference != null && row.Command.Admission.Reference.Sequence > 0;
                default: return false;
            }
        }

        internal static bool SameKey(InventoryLogRow a, InventoryLogRow b)
        {
            if (a == null || b == null || a.Kind != b.Kind) return false;
            switch (a.Kind)
            {
                case InventoryLogRowKind.Producer:
                    return SameProducer(a.Producer == null ? null : a.Producer.Producer,
                        b.Producer == null ? null : b.Producer.Producer);
                case InventoryLogRowKind.Item:
                    return a.Item != null && a.Item.Item != null && b.Item != null && b.Item.Item != null &&
                        string.Equals(a.Item.Item.ItemId, b.Item.Item.ItemId);
                case InventoryLogRowKind.Job:
                    return a.Job != null && a.Job.Job != null && b.Job != null && b.Job.Job != null &&
                        string.Equals(a.Job.Job.JobId, b.Job.Job.JobId);
                case InventoryLogRowKind.Cleanup:
                    return a.Cleanup != null && b.Cleanup != null && string.Equals(a.Cleanup.DutyId, b.Cleanup.DutyId);
                case InventoryLogRowKind.Qualification:
                    return a.Qualification != null && b.Qualification != null &&
                        string.Equals(a.Qualification.ItemId, b.Qualification.ItemId);
                case InventoryLogRowKind.Gap:
                    return a.Gap != null && b.Gap != null && string.Equals(a.Gap.GapId, b.Gap.GapId);
                case InventoryLogRowKind.Command:
                    return KnownReplacementKey(a) && KnownReplacementKey(b) &&
                        a.Command.Admission.Reference.Sequence == b.Command.Admission.Reference.Sequence;
                case InventoryLogRowKind.ItemUse:
                    return !a.LegacyUses && !b.LegacyUses && a.Index == b.Index && SameItem(a.Parent, b.Parent);
                default: return false;
            }
        }

        internal static bool SameProducer(ProducerRef a, ProducerRef b)
        {
            return a != null && b != null && InventoryFormat.SameExecution(a.ExecutionId, b.ExecutionId) &&
                string.Equals(a.ProducerId, b.ProducerId) && a.Source == b.Source && a.Generation == b.Generation;
        }

        internal static bool SameItem(EvidenceReference a, EvidenceReference b)
        {
            return a != null && b != null && InventoryFormat.SameExecution(a.ExecutionId, b.ExecutionId) &&
                string.Equals(a.ItemId, b.ItemId) && a.InventoryRevision == b.InventoryRevision &&
                string.Equals(a.Generation, b.Generation) && a.Length == b.Length && string.Equals(a.Sha256, b.Sha256);
        }

        internal static bool SameJob(JobRef a, JobRef b)
        {
            return a != null && b != null && InventoryFormat.SameExecution(a.ExecutionId, b.ExecutionId) &&
                string.Equals(a.JobId, b.JobId) && string.Equals(a.TriggerId, b.TriggerId) &&
                a.AcceptedRevision == b.AcceptedRevision;
        }

        internal static InventoryCensus ObservePhysical(InventoryCensus before, InventoryLogRow row)
        {
            if (before == null || row == null || before.Revision == long.MaxValue ||
                row.Revision != before.Revision + 1) return null;
            Handoff handoff = before.Handoff;
            InventorySourceHeader source = before.Source;
            long headerBytes = before.HeaderBytes;
            InventoryHandoffBasis handoffBasis = before.HandoffBasis;
            switch (row.Kind)
            {
                case InventoryLogRowKind.Producer:
                    if (row.Producer == null || row.Producer.Producer == null) return null;
                    break;
                case InventoryLogRowKind.Item:
                    if (row.Item == null || row.Item.Item == null) return null;
                    break;
                case InventoryLogRowKind.Job:
                    if (row.Job == null || row.Job.Job == null) return null;
                    break;
                case InventoryLogRowKind.Qualification: if (row.Qualification == null) return null; break;
                case InventoryLogRowKind.Gap: if (row.Gap == null) return null; break;
                case InventoryLogRowKind.Cleanup: if (row.Cleanup == null) return null; break;
                case InventoryLogRowKind.ItemUse:
                    if (!row.LegacyUses && (row.Parent == null || row.Use == null || row.Index < 0)) return null;
                    break;
                case InventoryLogRowKind.Handoff:
                    if (handoff != null || row.Handoff == null) return null;
                    if (row.HandoffBasis != null && (!InventoryFormat.SameHead(row.HandoffBasis.Before, before.Head) ||
                        row.Handoff.Revision != row.Revision)) return null;
                    handoffBasis = row.HandoffBasis;
                    handoff = row.Handoff; headerBytes += row.RetainedBytes; break;
                case InventoryLogRowKind.Source:
                    if (source != null || handoff == null || row.Source == null) return null;
                    source = row.Source; headerBytes += row.RetainedBytes; break;
                case InventoryLogRowKind.FrameEnd:
                    InventoryDeltaLayout layout = row.Layout;
                    if (layout == null || layout.Producers < 0 || layout.Items < 0 || layout.Qualifications < 0 ||
                        layout.Gaps < 0 || layout.Jobs < 0 || layout.Cleanup < 0 || layout.UseAppends < 0 || row.Samples < 0 ||
                        row.Samples > int.MaxValue - before.Samples ||
                        (row.Samples > 0) != (row.Series != null)) return null;
                    SeriesTail series = before.Series;
                    if (row.Series != null)
                    {
                        long end = series == null ? 0 : series.End;
                        long batches = series == null ? 0 : series.Batches;
                        if (row.Series.End <= end || batches == long.MaxValue ||
                            !InventoryFormat.ValidDigest(row.Series.Digest)) return null;
                        series = new SeriesTail(row.Series.End, batches + 1, row.Series.Digest, row.Revision);
                    }
                    return new InventoryCensus(row.Revision, before.Samples + row.Samples, series, handoff, source,
                        before.Producers, before.Items, before.Gaps, before.Jobs, before.PendingJobs,
                        before.OpenCleanup, before.Commands, before.AcceptedBytes, before.AcceptedFrames,
                        headerBytes, row.Head, handoffBasis);
            }
            return new InventoryCensus(before.Revision, before.Samples, before.Series, handoff, source,
                before.Producers, before.Items, before.Gaps, before.Jobs, before.PendingJobs,
                before.OpenCleanup, before.Commands, before.AcceptedBytes, before.AcceptedFrames,
                headerBytes, before.Head, handoffBasis);
        }

        // [Constraint] the caller presents only the first encounter and its fully probed latest replacement.
        //   Keyless legacy rows remain visible, but cannot establish complete identity counts or absence.
        internal static InventoryCensus ObserveLogical(InventoryCensus before, InventoryLogRow row)
        {
            long? producers = before.Producers, items = before.Items, gaps = before.Gaps, jobs = before.Jobs;
            long? pending = before.PendingJobs, cleanup = before.OpenCleanup, commands = before.Commands;
            long? bytes = before.AcceptedBytes;
            int? frames = before.AcceptedFrames;
            bool key = KnownReplacementKey(row);
            switch (row.Kind)
            {
                case InventoryLogRowKind.Producer: producers = key ? Next(producers) : null; break;
                case InventoryLogRowKind.Item:
                    items = key ? Next(items) : null;
                    if (!row.HasFrameUse.HasValue) { bytes = null; frames = null; }
                    else if (row.HasFrameUse.Value)
                    {
                        long length = row.Item.Item.Length;
                        if (length < 0 || bytes.HasValue && length > long.MaxValue - bytes.Value ||
                            frames == int.MaxValue) return null;
                        if (bytes.HasValue) bytes += length;
                        if (frames.HasValue) frames = frames.Value + 1;
                    }
                    break;
                case InventoryLogRowKind.Gap: gaps = Next(gaps); break;
                case InventoryLogRowKind.Job:
                    jobs = key ? Next(jobs) : null;
                    if (!key) pending = null;
                    else if (row.Job.Disposition == JobDisposition.Pending || row.Job.Disposition == JobDisposition.Processing)
                        pending = Next(pending);
                    break;
                case InventoryLogRowKind.Cleanup:
                    if (!key) cleanup = null;
                    else if (!row.Cleanup.Done) cleanup = Next(cleanup);
                    break;
                case InventoryLogRowKind.Command: commands = Next(commands); break;
            }
            return new InventoryCensus(before.Revision, before.Samples, before.Series, before.Handoff, before.Source,
                producers, items, gaps, jobs, pending, cleanup, commands, bytes, frames,
                before.HeaderBytes, before.Head, before.HandoffBasis);
        }

        private static long? Next(long? value)
        { return !value.HasValue || value.Value == long.MaxValue ? (long?)null : value.Value + 1; }
    }
}
