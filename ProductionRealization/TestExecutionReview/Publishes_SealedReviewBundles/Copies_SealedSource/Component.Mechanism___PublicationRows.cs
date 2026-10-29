// ◆ Fixed row operations over one bounded source page; sizing and staging use the same scalar codec.
using System;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles.Derives_ReviewFoundation;

namespace Mega.TestExecutionReview.Publishes_SealedReviewBundles.Copies_SealedSource
{
    internal sealed partial class PublicationStore
    {
        private sealed partial class PublicationStage
        {
            public PublicationStatus? TimelineRun(ImmutableArray<TimelineEntry> rows, ImmutableArray<TimelineOrderKey> keys, ImmutableArray<int> order)
            {
                return Guard(() =>
                {
                    RequireList(PublishedReviewList.Timeline); if (!Continue()) return;
                    if (rows.IsDefault || keys.IsDefault || order.IsDefault || rows.Length > _runRows
                        || keys.Length != rows.Length || order.Length != rows.Length) { StopStage(); return; }
                    var seen = new bool[rows.Length];
                    for (int at = 0; at < rows.Length; at++)
                    {
                        TimelineEntry row = rows[at]; TimelineOrderKey key = keys[at];
                        if (row == null || key == null || key.Kind != row.Kind) { StopStage(); return; }
                        if (row.Kind == TimelineEntryKind.Command)
                        {
                            if (row.Command == null || row.Lifecycle != null || row.Command.Admission == null
                                || key.Revision != row.Command.Admission.Revision || key.SourceOrdinal != _commands) { StopStage(); return; }
                            _commands = checked(_commands + 1);
                        }
                        else if (row.Kind == TimelineEntryKind.Lifecycle)
                        {
                            if (row.Lifecycle == null || row.Command != null || key.Revision != row.Lifecycle.Revision
                                || key.SourceOrdinal != _lifecycle) { StopStage(); return; }
                            _lifecycle = checked(_lifecycle + 1);
                        }
                        else { StopStage(); return; }
                        int selected = order[at];
                        if (selected < 0 || selected >= rows.Length || seen[selected]) { StopStage(); return; }
                        seen[selected] = true;
                        if (at > 0 && _owner._projection.CompareTimelineOrder(keys[order[at - 1]], keys[selected]) > 0) { StopStage(); return; }
                        _sectionBytes[0] = checked(_sectionBytes[0] + 8 + Measure(w => w.Timeline(row)));
                    }
                    _counts[0] = checked(_counts[0] + rows.Length);
                    if (_writing && rows.Length > 0) { WriteTimelineRun(rows, keys, order); if (!Continue()) return; }
                });
            }
            public PublicationStatus? Index(IndexEntry header)
            {
                return Guard(() =>
                {
                    RequireList(PublishedReviewList.Index); if (!Continue()) return;
                    if (_indexOpen || header == null || header.Item == null) { StopStage(); return; }
                    _indexOpen = true; _usesBegun = false; _useCount = null; _usesWritten = 0;
                    AddRow(PublishedReviewList.Index, w => w.FramedIndex(header)); if (!Continue()) return;
                });
            }
            public PublicationStatus? BeginUses(long? count)
            {
                return Guard(() =>
                {
                    if (!_indexOpen || _usesBegun || count < 0) { StopStage(); return; }
                    _usesBegun = true; _useCount = count; _usesWritten = 0;
                    AddSection(PublishedReviewList.Index, w => w.NullableCount(count)); if (!Continue()) return;
                });
            }
            public PublicationStatus? Use(ItemUse value)
            {
                return Guard(() =>
                {
                    if (!_indexOpen || !_usesBegun || !_useCount.HasValue || _usesWritten >= _useCount.Value) { StopStage(); return; }
                    AddSection(PublishedReviewList.Index, w => w.FramedUse(value)); if (!Continue()) return; _usesWritten++;
                });
            }
            public PublicationStatus? EndIndex()
            {
                return Guard(() =>
                {
                    if (!_indexOpen || !_usesBegun || _usesWritten != (_useCount ?? 0)) { StopStage(); return; }
                    _indexOpen = false; _usesBegun = false; _useCount = null; _usesWritten = 0;
                });
            }
            public PublicationStatus? Job(SealedJob value) { return Guard(() => AddRow(PublishedReviewList.Jobs, w => w.FramedJob(value))); }
            public PublicationStatus? Trigger(TriggerFact value) { return Guard(() => AddRow(PublishedReviewList.Triggers, w => w.FramedTrigger(value))); }
            public PublicationStatus? Gap(EvidenceGap value) { return Guard(() => AddRow(PublishedReviewList.Gaps, w => w.FramedGap(value))); }
            public PublicationStatus? Coverage(string value) { return Guard(() => AddRow(PublishedReviewList.CoverageLimits, w => w.FramedCoverage(value))); }

            public PublicationStatus? BeginSeries(SampleSeriesReference series)
            {
                return Guard(() =>
                {
                    if (!_headerSeen || _seriesSeen || series == null || series.Count < 0 || !LowerHex(series.Sha256)) { StopStage(); return; }
                    _seriesSeen = true; _series = series; _samples = 0; _seriesComplete = false;
                    _seriesBytes = Measure(w => { w.Header(ReviewBundleFormat.SeriesKind); w.NullableCount(series.Count); });
                    if (_writing) { CreateSeriesFile(); if (!Continue()) return; }
                });
            }
            public PublicationStatus? Sample(MachineSample value)
            {
                return Guard(() =>
                {
                    if (!_seriesSeen || _series == null || _samples >= _series.Count) { StopStage(); return; }
                    _seriesBytes = checked(_seriesBytes + Measure(w => w.FramedSample(value))); _samples++;
                    if (_writing && !_loss.HasValue) { AppendValue(ReviewBundleFormat.SeriesPath, w => w.FramedSample(value), _seriesDigest); if (!Continue()) return; }
                });
            }
            public PublicationStatus? EndSeries(bool sourceComplete)
            {
                return Guard(() =>
                {
                    if (!_seriesSeen || _series == null || sourceComplete && _samples != _series.Count) { StopStage(); return; }
                    _seriesComplete = sourceComplete;
                    if (_writing && sourceComplete && !_loss.HasValue) { FinishSeriesFile(); if (!Continue()) return; }
                    if (_seriesDigest != null) { _seriesDigest.Dispose(); _seriesDigest = null; }
                    _series = null;
                });
            }
            public PublicationStatus? BeginPayload(EvidenceReference item)
            {
                return Guard(() =>
                {
                    if (!_headerSeen || _payload != null || item == null || item.Length < 0 || !LowerHex(item.Sha256)
                        || !string.Equals(Key(item.ExecutionId), _key, StringComparison.Ordinal)) { StopStage(); return; }
                    _payload = item; _payloadWritten = 0; _payloadLost = false;
                    _payloadPath = ReviewBundleFormat.PayloadPath(item);
                    _payloadBytes = checked(_payloadBytes + item.Length); _copiedFiles = checked(_copiedFiles + 1);
                    _fileTableBytes = checked(_fileTableBytes + FileLineLength(_payloadPath, item.Length));
                    if (_writing) { _payloadDigest = new SHA256Managed(); CreatePayloadFile(); if (!Continue()) return; }
                });
            }
            public PublicationStatus? Payload(ImmutableArray<byte> bytes)
            {
                return Guard(() =>
                {
                    if (!_writing || _payload == null || _payloadLost || bytes.IsDefault || bytes.Length > _bytePageBytes
                        || bytes.Length > _payload.Length - _payloadWritten) { StopStage(); return; }
                    if (_buffer == null) _buffer = new byte[ChunkBytes];
                    for (int from = 0; from < bytes.Length;)
                    {
                        if (!Continue()) return; int count = Math.Min(_buffer.Length, bytes.Length - from);
                        bytes.CopyTo(from, _buffer, 0, count); _payloadDigest.TransformBlock(_buffer, 0, count, null, 0);
                        AppendBytes(_payloadPath, _buffer, count, _payloadWritten); if (!Continue()) return;
                        from += count; _payloadWritten += count;
                    }
                });
            }
            public PublicationStatus? EndPayload(bool sourceComplete)
            {
                return Guard(() =>
                {
                    if (_payload == null) { StopStage(); return; }
                    if (_writing)
                    {
                        if (sourceComplete && !_payloadLost)
                        {
                            if (_payloadWritten != _payload.Length) { StopStage(); return; }
                            string digest = FinishDigest(_payloadDigest);
                            if (!string.Equals(digest, _payload.Sha256, StringComparison.Ordinal))
                            {
                                LostPayload(_payload, PublicationFailureReason.SourcePayloadMismatch); if (!Continue()) return;
                            }
                            else { FinishPayloadFile(); if (!Continue()) return; }
                        }
                        if (!sourceComplete || _payloadLost) { RemoveStageFile(_payloadPath); if (!Continue()) return; }
                        _payloadDigest.Dispose(); _payloadDigest = null;
                    }
                    _payload = null; _payloadPath = null; _payloadWritten = 0; _payloadLost = false;
                });
            }
            public PublicationStatus? LostPayload(EvidenceReference item, PublicationFailureReason reason)
            {
                return Guard(() =>
                {
                    if (!_writing || _payload == null || !SameItem(item, _payload) || _payloadLost
                        || reason != PublicationFailureReason.SourcePayloadLost && reason != PublicationFailureReason.SourcePayloadMismatch) { StopStage(); return; }
                    if (!_loss.HasValue) _loss = reason;
                    _payloadLost = true; _lostItems = checked(_lostItems + 1);
                    _lostEncodedBytes = checked(_lostEncodedBytes + Measure(w => w.FramedReference(item)));
                    if (_lostDigest == null) _lostDigest = new SHA256Managed();
                    AppendValue(".lost", w => w.FramedReference(item), _lostDigest); if (!Continue()) return;
                });
            }
            public PublicationStatus? LostSeries(PublicationFailureReason reason)
            {
                return Guard(() =>
                {
                    if (!_writing || !_seriesSeen || reason != PublicationFailureReason.SeriesUnreadable
                        && reason != PublicationFailureReason.SeriesMismatch) { StopStage(); return; }
                    if (!_loss.HasValue) _loss = reason;
                });
            }

            private void RequireList(PublishedReviewList list)
            {
                if (!Continue()) return;
                int slot = (int)list;
                if (!_headerSeen || slot < 0 || slot >= _ended.Length || _ended[slot]) { StopStage(); return; }
            }
            private void AddRow(PublishedReviewList list, Action<BundleValueWriter> encode)
            {
                if (!Continue()) return; RequireList(list); if (!Continue()) return; AddSection(list, encode); if (!Continue()) return; _counts[(int)list] = checked(_counts[(int)list] + 1); }
            private void AddSection(PublishedReviewList list, Action<BundleValueWriter> encode)
            {
                if (!Continue()) return;
                int slot = (int)list; _sectionBytes[slot] = checked(_sectionBytes[slot] + Measure(encode));
                if (_writing) { AppendValue(SectionPath(list), encode, _sectionDigests[slot]); if (!Continue()) return; }
            }
            private long Measure(Action<BundleValueWriter> encode)
            {
                if (!Continue()) return 0;
                using (var counter = new BundleSizingStream())
                using (var binary = new BinaryWriter(counter))
                {
                    var writer = new BundleValueWriter(binary, _owner._time, _cut, _cancellation, 0, Continue);
                    encode(writer); writer.Flush(); return counter.Length;
                }
            }
            private static long FileLineLength(string path, long length)
            { return checked(64 + 1 + length.ToString(CultureInfo.InvariantCulture).Length + 1 + path.Length + 1); }
            private static string SectionPath(PublishedReviewList list)
            {
                switch (list)
                {
                    case PublishedReviewList.Index: return ".index"; case PublishedReviewList.Jobs: return ".jobs";
                    case PublishedReviewList.Triggers: return ".triggers"; case PublishedReviewList.Gaps: return ".gaps";
                    case PublishedReviewList.CoverageLimits: return ".coverage";
                    default: throw new ArgumentException("Another staged section.");
                }
            }
        }
    }
}
