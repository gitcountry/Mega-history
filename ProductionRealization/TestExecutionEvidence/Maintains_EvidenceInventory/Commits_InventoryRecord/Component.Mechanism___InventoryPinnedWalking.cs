// ◆ Frame8 streams header replacements, individual uses and pinned manifest7 rows in their canonical order.
using System.Collections.Generic;
using Mega.TestExecution.Maintains_ExecutionRecord;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    internal sealed partial class InventoryStore
    {
        private sealed partial class RowScan
        {
            private IEnumerable<InventoryLogRow> PinnedDelta(long revision)
            {
                long producers, items, uses, qualifications, gaps, jobs, cleanup;
                long bytes;
                while (!WideCount(out producers)) yield return null;
                for (long i = 0; i < producers; i++)
                {
                    while (!Scalar(InventoryScalarKind.Producer, InventoryFormat.DecodeProducerScalar)) yield return null;
                    ProducerSummary value = _decoded.Producer; bytes = _decoded.Shape.RetainedBytes; _decoded = null;
                    yield return new InventoryLogRow(revision, i, value, bytes + InventoryLogRow.EnvelopeBytes);
                    value = null; yield return null;
                }
                while (!WideCount(out items)) yield return null;
                for (long i = 0; i < items; i++)
                {
                    while (!Scalar(InventoryScalarKind.ItemHeader, InventoryFormat.DecodeItemHeaderScalar)) yield return null;
                    ItemSummary value = _decoded.ItemHeader; bytes = _decoded.Shape.RetainedBytes; _decoded = null;
                    yield return new InventoryLogRow(revision, i, value, null, false,
                        bytes + InventoryLogRow.EnvelopeBytes, null, null, false);
                    value = null; yield return null;
                }
                while (!WideCount(out uses, 10)) yield return null;
                for (long i = 0; i < uses; i++)
                {
                    while (!Scalar(InventoryScalarKind.UseAppend, InventoryFormat.DecodeUseAppendScalar)) yield return null;
                    InventoryUseAppend value = _decoded.UseAppend; bytes = _decoded.Shape.RetainedBytes; _decoded = null;
                    yield return new InventoryLogRow(false, revision, -1, value.Ordinal, value.Parent, value.Use,
                        bytes + InventoryLogRow.EnvelopeBytes, false);
                    value = null; yield return null;
                }
                while (!WideCount(out qualifications)) yield return null;
                for (long i = 0; i < qualifications; i++)
                {
                    while (!Scalar(InventoryScalarKind.Qualification, InventoryFormat.DecodeQualificationScalar)) yield return null;
                    ItemQualification value = _decoded.Qualification; bytes = _decoded.Shape.RetainedBytes; _decoded = null;
                    yield return new InventoryLogRow(revision, i, value, bytes + InventoryLogRow.EnvelopeBytes);
                    value = null; yield return null;
                }
                while (!WideCount(out gaps)) yield return null;
                for (long i = 0; i < gaps; i++)
                {
                    while (!Scalar(InventoryScalarKind.Gap, InventoryFormat.DecodeGapScalar)) yield return null;
                    EvidenceGap value = _decoded.Gap; bytes = _decoded.Shape.RetainedBytes; _decoded = null;
                    yield return new InventoryLogRow(false, revision, i, value, bytes + InventoryLogRow.EnvelopeBytes);
                    value = null; yield return null;
                }
                int samples;
                while (!Integer(out samples)) yield return null;
                SeriesStep series = null;
                long seriesBytes = 0;
                if (samples > 0)
                {
                    while (!Scalar(InventoryScalarKind.SeriesStep, InventoryFormat.DecodeSeriesStepScalar)) yield return null;
                    series = _decoded.SeriesStep; seriesBytes = _decoded.Shape.RetainedBytes; _decoded = null;
                    _kept += seriesBytes;
                }
                while (!WideCount(out jobs)) yield return null;
                for (long i = 0; i < jobs; i++)
                {
                    while (!Scalar(InventoryScalarKind.Job, InventoryFormat.DecodeJobScalar)) yield return null;
                    JobSummary value = _decoded.Job; bytes = _decoded.Shape.RetainedBytes; _decoded = null;
                    yield return new InventoryLogRow(revision, i, value, bytes + InventoryLogRow.EnvelopeBytes);
                    value = null; yield return null;
                }
                while (!Scalar(InventoryScalarKind.HandoffBasis, InventoryFormat.DecodeHandoffBasisScalar)) yield return null;
                InventoryHandoffBasis handoff = _decoded.HandoffBasis; bytes = _decoded.Shape.RetainedBytes; _decoded = null;
                if (handoff != null)
                {
                    yield return new InventoryLogRow(revision, handoff, bytes + InventoryLogRow.EnvelopeBytes);
                    handoff = null; yield return null;
                }
                while (!Scalar(InventoryScalarKind.SealPrefix, InventoryFormat.DecodeSealPrefixScalar)) yield return null;
                InventorySealPrefix seal = _decoded.Seal; long sealBytes = _decoded.Shape.RetainedBytes; _decoded = null;
                if (seal != null)
                {
                    _kept += sealBytes;
                    foreach (InventoryLogRow row in PinnedSource(revision, seal, sealBytes)) yield return row;
                    seal = null; _kept -= sealBytes;
                }
                while (!WideCount(out cleanup)) yield return null;
                for (long i = 0; i < cleanup; i++)
                {
                    while (!Scalar(InventoryScalarKind.Cleanup, InventoryFormat.DecodeCleanupScalar)) yield return null;
                    CleanupDuty value = _decoded.Cleanup; bytes = _decoded.Shape.RetainedBytes; _decoded = null;
                    yield return new InventoryLogRow(revision, i, value, bytes + InventoryLogRow.EnvelopeBytes);
                    value = null; yield return null;
                }
                while (!Trailer()) yield return null;
                while (!Admit(1280)) yield return null;
                var layout = new InventoryDeltaLayout(producers, items, qualifications, gaps, jobs, cleanup, uses);
                yield return new InventoryLogRow(revision, _at, layout, samples, series);
                layout = null; series = null; _kept -= seriesBytes; yield return null;
            }

            private IEnumerable<InventoryLogRow> PinnedParent(long revision, long index)
            {
                while (!Scalar(InventoryScalarKind.PinnedEntryPrefix, InventoryFormat.DecodePinnedEntryPrefixScalar)) yield return null;
                InventoryParentPrefix parent = _decoded.Parent; long parentBytes = _decoded.Shape.RetainedBytes; _decoded = null;
                if (parent == null)
                {
                    yield return new InventoryLogRow(revision, index, (ManifestEntry)null, null, false,
                        parentBytes + InventoryLogRow.EnvelopeBytes);
                    yield return null; yield break;
                }
                _kept += parentBytes;
                while (!Admit(parentBytes + InventoryLogRow.EnvelopeBytes)) yield return null;
                yield return new InventoryLogRow(true, revision, index, parent, parentBytes + InventoryLogRow.EnvelopeBytes);
                yield return null;
                bool known = parent.UseCount >= 0;
                for (long i = 0; i < parent.UseCount; i++)
                {
                    long ordinal;
                    while (!Integer64(out ordinal)) yield return null;
                    if (ordinal != i) { Broken(); yield return null; yield break; }
                    while (!Scalar(InventoryScalarKind.Use, InventoryFormat.DecodeUseScalar, parentBytes)) yield return null;
                    ItemUse use = _decoded.Use; long bytes = _decoded.Shape.RetainedBytes; _decoded = null;
                    known &= use != null;
                    yield return new InventoryLogRow(true, revision, index, ordinal, parent.Item, use,
                        bytes + parentBytes + InventoryLogRow.EnvelopeBytes, false);
                    use = null; yield return null;
                }
                while (!Scalar(InventoryScalarKind.EntryEnd, InventoryFormat.DecodeEntryEndScalar, parentBytes + 256)) yield return null;
                InventoryEntryEnd end = _decoded.EntryEnd; long endBytes = _decoded.Shape.RetainedBytes; _decoded = null;
                var entry = new ManifestEntry(parent.Item, parent.Producer, parent.Occurrence, parent.OriginalSummary,
                    end.Payload, end.ReviewCopy);
                yield return new InventoryLogRow(revision, index, entry, parent.UseCount < 0 ? (long?)null : parent.UseCount,
                    known, parentBytes + endBytes + 768);
                entry = null; end = null; parent = null; _kept -= parentBytes; yield return null;
            }

            private IEnumerable<InventoryLogRow> PinnedSource(long revision, InventorySealPrefix prefix, long prefixBytes)
            {
                long entries, jobs, triggers, gaps, bytes;
                while (!WideCount(out entries)) yield return null;
                for (long i = 0; i < entries; i++)
                    foreach (InventoryLogRow row in PinnedParent(revision, i)) yield return row;
                while (!WideCount(out jobs)) yield return null;
                for (long i = 0; i < jobs; i++)
                {
                    while (!Scalar(InventoryScalarKind.SealedJob, InventoryFormat.DecodeSealedJobScalar)) yield return null;
                    SealedJob value = _decoded.SealedJob; bytes = _decoded.Shape.RetainedBytes; _decoded = null;
                    yield return new InventoryLogRow(revision, i, value, bytes + InventoryLogRow.EnvelopeBytes);
                    value = null; yield return null;
                }
                while (!WideCount(out triggers)) yield return null;
                for (long i = 0; i < triggers; i++)
                {
                    while (!Scalar(InventoryScalarKind.Trigger, InventoryFormat.DecodeTriggerScalar)) yield return null;
                    TriggerFact value = _decoded.Trigger; bytes = _decoded.Shape.RetainedBytes; _decoded = null;
                    yield return new InventoryLogRow(revision, i, value, bytes + InventoryLogRow.EnvelopeBytes);
                    value = null; yield return null;
                }
                while (!Scalar(InventoryScalarKind.Policy, InventoryFormat.DecodePolicyScalar)) yield return null;
                FrozenPolicyResolution policy = _decoded.Policy; long policyBytes = _decoded.Shape.RetainedBytes; _decoded = null;
                _kept += policyBytes;
                while (!Scalar(InventoryScalarKind.Series, InventoryFormat.DecodeSeriesScalar)) yield return null;
                SampleSeriesReference series = _decoded.Series; long seriesBytes = _decoded.Shape.RetainedBytes; _decoded = null;
                _kept += seriesBytes;
                int completeness;
                while (!Integer(out completeness)) yield return null;
                if (completeness < 0 || completeness > (int)Completeness.Unknown)
                { Broken(); yield return null; yield break; }
                while (!WideCount(out gaps)) yield return null;
                for (long i = 0; i < gaps; i++)
                {
                    while (!Scalar(InventoryScalarKind.Gap, InventoryFormat.DecodeGapScalar)) yield return null;
                    EvidenceGap value = _decoded.Gap; bytes = _decoded.Shape.RetainedBytes; _decoded = null;
                    yield return new InventoryLogRow(true, revision, i, value, bytes + InventoryLogRow.EnvelopeBytes);
                    value = null; yield return null;
                }
                while (!Scalar(InventoryScalarKind.PinnedExecution, InventoryFormat.DecodePinnedExecutionScalar)) yield return null;
                SealedExecution execution = _decoded.PinnedExecution; long executionBytes = _decoded.Shape.RetainedBytes; _decoded = null;
                _kept += executionBytes;
                if (!FinishManifest(prefix.ManifestDigest)) { yield return null; yield break; }
                long graph = prefixBytes + policyBytes + seriesBytes + executionBytes + 1024 +
                    InventoryReadMemoryCharge.Binding(_actualBinding);
                while (graph > _rowLimit || !Admit(graph))
                { if (graph > _rowLimit) _interrupted = InventoryRowScanStatus.Capacity; yield return null; }
                ExecutionSummary summary = execution == null ? null : execution.Summary;
                var counts = new InventorySourceLedgerCounts(summary == null || !summary.DistinctCommandCount.HasValue
                    ? -1 : summary.DistinctCommandCount.Value, summary == null ? -1 : summary.LifecycleCount,
                    entries, jobs, triggers, gaps);
                var header = new InventorySourceHeader(_actualBinding, prefix.ExecutionId, prefix.ManifestDigest,
                    prefix.InventoryRevision, SealedSourceEncoding.PinnedManifest, counts, policy, series,
                    (Completeness)completeness, execution);
                yield return new InventoryLogRow(revision, prefix.ExecutionId, header, graph);
                header = null; counts = null; summary = null; execution = null; policy = null; series = null;
                _kept -= policyBytes + seriesBytes + executionBytes; yield return null;
            }
        }
    }
}
