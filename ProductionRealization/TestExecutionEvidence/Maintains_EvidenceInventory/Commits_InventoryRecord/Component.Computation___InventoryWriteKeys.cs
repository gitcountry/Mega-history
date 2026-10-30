// ◆ Exact same-owner projection keys; semantic counts and absence still require the complete original prefix.
using System;
using System.Globalization;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Computes_ValueDigests;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    internal static class InventoryWriteKeys
    {
        internal static bool After(string name, string prior)
        { return prior == null || string.Compare(name, prior, StringComparison.Ordinal) > 0; }
        internal static string NextItemId(long? count)
        {
            return !count.HasValue || count.Value < 0 || count.Value == long.MaxValue ? null :
                "item-" + (count.Value + 1).ToString(CultureInfo.InvariantCulture);
        }
        internal static string EncoderScratchId(string executionId, string jobId)
        { return ValueDigest.Of(ImmutableArray.Create(InventoryFormat.ExecutionKey(executionId), "cleanup", "EncoderScratch", jobId)); }
        // [Constraint] the public EvidenceGap full-producer final-report key grammar, including original execution
        //   spelling; this selects raw inputs only. Coverage relevance/ranking remains solely in ObligationRules.
        internal static string FinalReportId(ProducerRef producer, int slot)
        {
            string source;
            switch (producer.Source)
            {
                case EvidenceSourceKind.BrowserFrames: source = "BrowserFrames"; break;
                case EvidenceSourceKind.ResourceSeries: source = "ResourceSeries"; break;
                case EvidenceSourceKind.BrowserDiagnostics: source = "BrowserDiagnostics"; break;
                case EvidenceSourceKind.LifecycleObservations: source = "LifecycleObservations"; break;
                case EvidenceSourceKind.VerificationStills: source = "VerificationStills"; break;
                case EvidenceSourceKind.FailureVideo: source = "FailureVideo"; break;
                default: source = ((int)producer.Source).ToString(CultureInfo.InvariantCulture); break;
            }
            return ValueDigest.Of(ImmutableArray.Create(producer.ExecutionId, producer.ProducerId, source,
                producer.Generation.ToString(CultureInfo.InvariantCulture), "frame-loss",
                slot == 0 ? "Provider" : slot == 3 ? "TemporaryStorage" : "Ingress", slot == 2 ? "Cutoff" : "Ordinary"));
        }
        internal static bool Matches(InventoryWriteKey key, InventoryLogRow row)
        {
            if (key == null || row == null || key.Kind != row.Kind) return false;
            switch (key.Kind)
            {
                case InventoryLogRowKind.Item:
                    return row.Item != null && (key.Producer == null ? row.Item.Item != null &&
                        string.Equals(key.Identity, row.Item.Item.ItemId) :
                        InventoryCensusRules.SameProducer(key.Producer, row.Item.Producer) && row.Item.Occurrence != null &&
                        string.Equals(key.Identity, row.Item.Occurrence.OccurrenceId));
                case InventoryLogRowKind.Qualification:
                    return row.Qualification != null && string.Equals(key.Identity, row.Qualification.ItemId);
                case InventoryLogRowKind.Gap: return row.Gap != null && string.Equals(key.Identity, row.Gap.GapId);
                case InventoryLogRowKind.Job: return row.Job != null && row.Job.Job != null && string.Equals(key.Identity, row.Job.Job.JobId);
                case InventoryLogRowKind.Cleanup: return row.Cleanup != null && string.Equals(key.Identity, row.Cleanup.DutyId);
                default: return false;
            }
        }
    }
}
