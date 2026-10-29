// ◆ Original frame section order, streaming legacy parent children and source rows without rebuilding ledgers.
using System;
using System.Collections.Generic;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    internal sealed partial class InventoryStore
    {
        private sealed partial class RowScan
        {
            private IEnumerable<InventoryLogRow> Walk()
            {
                while (_at.EndOffset < _head.EndOffset)
                {
                    if (_head.EndOffset - _at.EndOffset < 12)
                    { Broken(); yield return null; yield break; }
                    while (!Header()) yield return null;
                    if (_unsupported || _badChain)
                    {
                        while (!SkipBody()) yield return null;
                        while (!Trailer()) yield return null;
                        yield break;
                    }
                    ExecutionBinding binding;
                    long bytes;
                    while (!Scalar(InventoryScalarKind.Binding, InventoryFormat.DecodeBindingScalar)) yield return null;
                    binding = _decoded.Binding; bytes = _decoded.Shape.RetainedBytes; _decoded = null;
                    if (!InventoryFormat.SameBinding(binding, _binding))
                    {
                        binding = null; _foreign = true;
                        while (!SkipBody()) yield return null;
                        while (!Trailer()) yield return null;
                        yield break;
                    }
                    if (_actualBinding == null) { _actualBinding = binding; _kept += bytes; }
                    binding = null;
                    long revision = _metadata.Revision;
                    if (_metadata.Version == SealedSourceEncoding.PinnedInventoryFrame)
                    {
                        foreach (InventoryLogRow row in PinnedDelta(revision)) yield return row;
                        continue;
                    }
                    int producers, items, qualifications, gaps, samples, jobs, cleanup;
                    while (!Count(out producers)) yield return null;
                    for (int i = 0; i < producers; i++)
                    {
                        ProducerSummary value;
                        while (!Scalar(InventoryScalarKind.Producer, InventoryFormat.DecodeProducerScalar)) yield return null;
                        value = _decoded.Producer; bytes = _decoded.Shape.RetainedBytes; _decoded = null;
                        yield return new InventoryLogRow(revision, i, value, bytes + InventoryLogRow.EnvelopeBytes);
                        value = null; yield return null;
                    }
                    while (!Count(out items)) yield return null;
                    for (int i = 0; i < items; i++)
                    {
                        foreach (InventoryLogRow row in Parent(false, revision, i)) yield return row;
                    }
                    while (!Count(out qualifications)) yield return null;
                    for (int i = 0; i < qualifications; i++)
                    {
                        ItemQualification value;
                        while (!Scalar(InventoryScalarKind.Qualification, InventoryFormat.DecodeQualificationScalar)) yield return null;
                        value = _decoded.Qualification; bytes = _decoded.Shape.RetainedBytes; _decoded = null;
                        yield return new InventoryLogRow(revision, i, value, bytes + InventoryLogRow.EnvelopeBytes);
                        value = null; yield return null;
                    }
                    while (!Count(out gaps)) yield return null;
                    for (int i = 0; i < gaps; i++)
                    {
                        EvidenceGap value;
                        while (!Scalar(InventoryScalarKind.Gap, InventoryFormat.DecodeGapScalar)) yield return null;
                        value = _decoded.Gap; bytes = _decoded.Shape.RetainedBytes; _decoded = null;
                        yield return new InventoryLogRow(false, revision, i, value, bytes + InventoryLogRow.EnvelopeBytes);
                        value = null; yield return null;
                    }
                    while (!Integer(out samples)) yield return null;
                    SeriesStep series = null;
                    long seriesBytes = 0;
                    if (samples > 0)
                    {
                        while (!Scalar(InventoryScalarKind.SeriesStep, InventoryFormat.DecodeSeriesStepScalar)) yield return null;
                        series = _decoded.SeriesStep; seriesBytes = _decoded.Shape.RetainedBytes; _decoded = null;
                        _kept += seriesBytes;
                    }
                    while (!Count(out jobs)) yield return null;
                    for (int i = 0; i < jobs; i++)
                    {
                        JobSummary value;
                        while (!Scalar(InventoryScalarKind.Job, InventoryFormat.DecodeJobScalar)) yield return null;
                        value = _decoded.Job; bytes = _decoded.Shape.RetainedBytes; _decoded = null;
                        yield return new InventoryLogRow(revision, i, value, bytes + InventoryLogRow.EnvelopeBytes);
                        value = null; yield return null;
                    }
                    InventoryHandoffPrefix handoff;
                    long handoffBytes;
                    while (!Scalar(InventoryScalarKind.HandoffPrefix, InventoryFormat.DecodeHandoffPrefixScalar)) yield return null;
                    handoff = _decoded.Handoff; handoffBytes = _decoded.Shape.RetainedBytes; _decoded = null;
                    if (handoff != null)
                    {
                        _kept += handoffBytes;
                        for (int i = 0; i < handoff.WorkCount; i++)
                        {
                            InventoryWorkPrefix work;
                            while (!Scalar(InventoryScalarKind.WorkPrefix, InventoryFormat.DecodeWorkPrefixScalar)) yield return null;
                            work = _decoded.Work; bytes = _decoded.Shape.RetainedBytes; _decoded = null;
                            int pins = work == null ? -1 : work.PinCount;
                            yield return new InventoryLogRow(revision, i, work, bytes + InventoryLogRow.EnvelopeBytes);
                            work = null; yield return null;
                            for (int p = 0; p < pins; p++)
                            {
                                EvidenceReference pin;
                                while (!Scalar(InventoryScalarKind.Reference, InventoryFormat.DecodeReferenceScalar)) yield return null;
                                pin = _decoded.Reference; bytes = _decoded.Shape.RetainedBytes; _decoded = null;
                                yield return new InventoryLogRow(revision, i, p, pin, bytes + InventoryLogRow.EnvelopeBytes);
                                pin = null; yield return null;
                            }
                        }
                        InventoryHandoffEnd end;
                        while (!Scalar(InventoryScalarKind.HandoffEnd, InventoryFormat.DecodeHandoffEndScalar,
                            handoffBytes + 64)) yield return null;
                        end = _decoded.HandoffEnd; bytes = _decoded.Shape.RetainedBytes; _decoded = null;
                        var header = new Handoff(handoff.TerminalIdentity, handoff.FrozenJobCount, end.Revision, end.BoundEpoch);
                        yield return new InventoryLogRow(revision, header, handoff.WorkCount, handoffBytes + bytes + 576);
                        header = null; end = null; handoff = null; _kept -= handoffBytes; yield return null;
                    }
                    InventorySealPrefix seal;
                    long sealBytes;
                    while (!Scalar(InventoryScalarKind.SealPrefix, InventoryFormat.DecodeSealPrefixScalar)) yield return null;
                    seal = _decoded.Seal; sealBytes = _decoded.Shape.RetainedBytes; _decoded = null;
                    if (seal != null)
                    {
                        _kept += sealBytes;
                        foreach (InventoryLogRow row in Source(revision, seal, sealBytes)) yield return row;
                        seal = null; _kept -= sealBytes;
                    }
                    while (!Count(out cleanup)) yield return null;
                    for (int i = 0; i < cleanup; i++)
                    {
                        CleanupDuty value;
                        while (!Scalar(InventoryScalarKind.Cleanup, InventoryFormat.DecodeCleanupScalar)) yield return null;
                        value = _decoded.Cleanup; bytes = _decoded.Shape.RetainedBytes; _decoded = null;
                        yield return new InventoryLogRow(revision, i, value, bytes + InventoryLogRow.EnvelopeBytes);
                        value = null; yield return null;
                    }
                    while (!Trailer()) yield return null;
                    while (!Admit(1280)) yield return null;
                    var layout = new InventoryDeltaLayout(producers, items, qualifications, gaps, jobs, cleanup);
                    yield return new InventoryLogRow(revision, _at, layout, samples, series);
                    layout = null; series = null; _kept -= seriesBytes; yield return null;
                }
            }

            private IEnumerable<InventoryLogRow> Parent(bool source, long revision, long index)
            {
                InventoryParentPrefix parent;
                long parentBytes;
                while (!Scalar(source ? InventoryScalarKind.EntryPrefix : InventoryScalarKind.ItemPrefix, InventoryFormat.DecodeParentPrefixScalar)) yield return null;
                parent = _decoded.Parent; parentBytes = _decoded.Shape.RetainedBytes; _decoded = null;
                if (parent == null)
                {
                    if (source) yield return new InventoryLogRow(revision, index, (ManifestEntry)null, null, false, parentBytes + InventoryLogRow.EnvelopeBytes);
                    else yield return new InventoryLogRow(revision, index, (ItemSummary)null, null, false, parentBytes + InventoryLogRow.EnvelopeBytes);
                    yield return null; yield break;
                }
                _kept += parentBytes;
                while (!Admit(parentBytes + InventoryLogRow.EnvelopeBytes)) yield return null;
                yield return new InventoryLogRow(source, revision, index, parent,
                    parentBytes + InventoryLogRow.EnvelopeBytes);
                yield return null;
                bool unknown = false, admitted = false, nonInput = false, frame = false;
                for (long i = 0; i < parent.UseCount; i++)
                {
                    ItemUse use;
                    long bytes;
                    while (!Scalar(InventoryScalarKind.Use, InventoryFormat.DecodeUseScalar, parentBytes)) yield return null;
                    use = _decoded.Use; bytes = _decoded.Shape.RetainedBytes; _decoded = null;
                    if (use == null) unknown = true;
                    else
                    {
                        admitted |= use.Role == ItemRole.AdmittedStill;
                        nonInput |= use.Role != ItemRole.VideoInput;
                        frame |= use.Role == ItemRole.VideoInput || use.Role == ItemRole.AdmittedStill;
                    }
                    yield return new InventoryLogRow(source, revision, index, i, parent.Item, use, bytes + parentBytes + InventoryLogRow.EnvelopeBytes);
                    use = null; yield return null;
                }
                ItemUseSummary summary = InventoryFormat.LegacyUseSummary(parent.Item, parent.UseCount, unknown, admitted, nonInput);
                long? count = parent.UseCount < 0 ? (long?)null : parent.UseCount;
                if (source)
                {
                    InventoryEntryEnd end;
                    long bytes;
                    while (!Scalar(InventoryScalarKind.EntryEnd, InventoryFormat.DecodeEntryEndScalar,
                        parentBytes + 256)) yield return null;
                    end = _decoded.EntryEnd; bytes = _decoded.Shape.RetainedBytes; _decoded = null;
                    var entry = new ManifestEntry(parent.Item, parent.Producer, parent.Occurrence, summary, end.Payload, end.ReviewCopy);
                    yield return new InventoryLogRow(revision, index, entry, count, parent.UseCount >= 0 && !unknown,
                        parentBytes + bytes + 768);
                    end = null; entry = null;
                }
                else
                {
                    InventoryItemEnd end;
                    long bytes;
                    while (!Scalar(InventoryScalarKind.ItemEnd, InventoryFormat.DecodeItemEndScalar,
                        parentBytes + 256)) yield return null;
                    end = _decoded.ItemEnd; bytes = _decoded.Shape.RetainedBytes; _decoded = null;
                    var item = new ItemSummary(parent.Item, parent.Producer, parent.Occurrence, summary,
                        end.RetirementMarked, end.DeletionEstablished);
                    yield return new InventoryLogRow(revision, index, item, count, parent.UseCount >= 0 && !unknown,
                        parentBytes + bytes + 768,
                        frame ? true : parent.UseCount < 0 || unknown ? (bool?)null : false,
                        parent.UseCount < 0 ? 0 : parent.UseCount);
                    end = null; item = null;
                }
                summary = null; parent = null; _kept -= parentBytes; yield return null;
            }

            private IEnumerable<InventoryLogRow> Source(long revision, InventorySealPrefix prefix, long prefixBytes)
            {
                int entries, jobs, triggers, gaps, commands = -1, lifecycle = -1, completeness;
                long bytes;
                while (!Count(out entries)) yield return null;
                for (int i = 0; i < entries; i++)
                    foreach (InventoryLogRow row in Parent(true, revision, i)) yield return row;
                while (!Count(out jobs)) yield return null;
                for (int i = 0; i < jobs; i++)
                {
                    SealedJob value;
                    while (!Scalar(InventoryScalarKind.SealedJob, InventoryFormat.DecodeSealedJobScalar)) yield return null;
                    value = _decoded.SealedJob; bytes = _decoded.Shape.RetainedBytes; _decoded = null;
                    yield return new InventoryLogRow(revision, i, value, bytes + InventoryLogRow.EnvelopeBytes);
                    value = null; yield return null;
                }
                while (!Count(out triggers)) yield return null;
                for (int i = 0; i < triggers; i++)
                {
                    TriggerFact value;
                    while (!Scalar(InventoryScalarKind.Trigger, InventoryFormat.DecodeTriggerScalar)) yield return null;
                    value = _decoded.Trigger; bytes = _decoded.Shape.RetainedBytes; _decoded = null;
                    yield return new InventoryLogRow(revision, i, value, bytes + InventoryLogRow.EnvelopeBytes);
                    value = null; yield return null;
                }
                FrozenPolicyResolution policy;
                long policyBytes;
                while (!Scalar(InventoryScalarKind.Policy, InventoryFormat.DecodePolicyScalar)) yield return null;
                policy = _decoded.Policy; policyBytes = _decoded.Shape.RetainedBytes; _decoded = null;
                _kept += policyBytes;
                SampleSeriesReference series;
                long seriesBytes;
                while (!Scalar(InventoryScalarKind.Series, InventoryFormat.DecodeSeriesScalar)) yield return null;
                series = _decoded.Series; seriesBytes = _decoded.Shape.RetainedBytes; _decoded = null;
                _kept += seriesBytes;
                while (!Integer(out completeness)) yield return null;
                if (completeness < 0 || completeness > (int)Completeness.Unknown)
                { Broken(); yield return null; yield break; }
                while (!Count(out gaps)) yield return null;
                for (int i = 0; i < gaps; i++)
                {
                    EvidenceGap value;
                    while (!Scalar(InventoryScalarKind.Gap, InventoryFormat.DecodeGapScalar)) yield return null;
                    value = _decoded.Gap; bytes = _decoded.Shape.RetainedBytes; _decoded = null;
                    yield return new InventoryLogRow(true, revision, i, value, bytes + InventoryLogRow.EnvelopeBytes);
                    value = null; yield return null;
                }
                LegacySealedExecutionHeader execution;
                long executionBytes;
                while (!Scalar(InventoryScalarKind.LegacyExecutionHeader, InventoryFormat.DecodeLegacyExecutionHeaderScalar)) yield return null;
                execution = _decoded.Execution; executionBytes = _decoded.Shape.RetainedBytes; _decoded = null;
                _kept += executionBytes;
                if (execution != null)
                {
                    while (!Count(out commands)) yield return null;
                    for (int i = 0; i < commands; i++)
                    {
                        CommandFact value;
                        while (!Scalar(InventoryScalarKind.CommandFact, InventoryFormat.DecodeCommandScalar)) yield return null;
                        value = _decoded.Command; bytes = _decoded.Shape.RetainedBytes; _decoded = null;
                        yield return new InventoryLogRow(revision, i, value, bytes + InventoryLogRow.EnvelopeBytes);
                        value = null; yield return null;
                    }
                    while (!Count(out lifecycle)) yield return null;
                    for (int i = 0; i < lifecycle; i++)
                    {
                        LifecycleFact value;
                        while (!Scalar(InventoryScalarKind.Lifecycle, InventoryFormat.DecodeLifecycleScalar)) yield return null;
                        value = _decoded.Lifecycle; bytes = _decoded.Shape.RetainedBytes; _decoded = null;
                        yield return new InventoryLogRow(revision, i, value, bytes + InventoryLogRow.EnvelopeBytes);
                        value = null; yield return null;
                    }
                }
                if (!FinishManifest(prefix.ManifestDigest)) { yield return null; yield break; }
                long graph = prefixBytes + policyBytes + seriesBytes + executionBytes + 1024 +
                    FrozenPolicyMemory.Charge(_actualBinding, policy) + InventoryReadMemoryCharge.Binding(_actualBinding);
                while (graph > _rowLimit || !Admit(graph))
                { if (graph > _rowLimit) _interrupted = InventoryRowScanStatus.Capacity; yield return null; }
                var counts = new InventorySourceLedgerCounts(commands, lifecycle, entries, jobs, triggers, gaps);
                var header = new InventorySourceHeader(_actualBinding, prefix.ExecutionId, prefix.ManifestDigest,
                    prefix.InventoryRevision, InventoryFormat.ManifestEncodingOf(_metadata.Version), counts, policy,
                    series, (Completeness)completeness, execution == null ? null : new SealedExecution(execution));
                yield return new InventoryLogRow(revision, prefix.ExecutionId, header, graph);
                header = null; counts = null; execution = null; policy = null; series = null;
                _kept -= policyBytes + seriesBytes + executionBytes; yield return null;
            }
        }
    }
}
