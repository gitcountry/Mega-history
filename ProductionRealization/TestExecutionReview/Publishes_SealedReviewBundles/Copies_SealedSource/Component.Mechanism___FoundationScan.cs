// ◆ Complete original foundation grammar through bounded values; no timeline, index or item-use ledger in memory.
using System;
using System.IO;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using static Mega.TestExecutionReview.Publishes_SealedReviewBundles.Copies_SealedSource.ReviewBundleFormat;

namespace Mega.TestExecutionReview.Publishes_SealedReviewBundles.Copies_SealedSource
{
    internal sealed partial class PublicationStore
    {
        private enum FoundationPart
        {
            Header, CoverageCount, Coverage, TimelineCount, Timeline, IndexCount, IndexPrefix, IndexUseCount,
            IndexUses, IndexTail, JobsCount, Jobs, TriggersCount, Triggers, GapsCount, Gaps, Manifest, Complete
        }

        // [Constraint] private scan state retains a compact header, one pending item header and positions/counts.
        //   Current rows are consumed by the owner then cleared; no native stream/reader or whole ledger survives a
        //   call. Neither this header nor a selected row is usable until the SAME original bytes have completely
        //   passed grammar/digest/source qualification. New v5 frames permit a work-bound pause before a whole value;
        //   original1–4 values require a sufficient caller quantum and decoded profile, never partial row success.
        private sealed class FoundationScan
        {
            private FoundationPart _part;
            private int _version;
            private long _remaining;
            private long _ordinal;
            private long _usesRemaining;
            private long _useOrdinal;
            private long? _usesCount;
            private long? _frameLength;
            private bool? _hasStill;
            private bool? _allVideo;
            private IndexEntry _pendingIndex;
            private ContentKind _content;
            private ExecutionSpine _spine;
            private SourceManifest _source;
            private string _manifestDigest;
            private PublishedReviewCounts _declaredCounts;
            private long? _coverageCount;
            private long? _timelineCount;
            private long? _indexCount;
            private long? _jobCount;
            private long? _triggerCount;
            private long? _gapCount;

            internal FoundationScan() { }
            private FoundationScan(FoundationScan source)
            {
                _part = source._part; _version = source._version; _remaining = source._remaining;
                _ordinal = source._ordinal; _usesRemaining = source._usesRemaining; _useOrdinal = source._useOrdinal;
                _usesCount = source._usesCount; _frameLength = source._frameLength; _hasStill = source._hasStill;
                _allVideo = source._allVideo; _pendingIndex = source._pendingIndex; _content = source._content;
                _spine = source._spine; _source = source._source; _manifestDigest = source._manifestDigest;
                _declaredCounts = source._declaredCounts; _coverageCount = source._coverageCount;
                _timelineCount = source._timelineCount; _indexCount = source._indexCount; _jobCount = source._jobCount;
                _triggerCount = source._triggerCount; _gapCount = source._gapCount;
            }
            internal FoundationScan Trial() { return new FoundationScan(this); }

            internal int Version { get { return _version; } }
            internal ContentKind Content { get { return _content; } }
            internal ExecutionSpine Spine { get { return _spine; } }
            internal SourceManifest Source { get { return _source; } }
            internal string ManifestDigest { get { return _manifestDigest; } }
            internal bool Complete { get { return _part == FoundationPart.Complete; } }
            internal bool HasPendingIndex { get { return _pendingIndex != null; } }
            internal PublishedReviewCounts Counts
            {
                get { return new PublishedReviewCounts(_timelineCount, _indexCount, _jobCount, _triggerCount,
                    _gapCount, _coverageCount); }
            }

            internal PublishedReviewList? CurrentList { get; private set; }
            internal long CurrentOrdinal { get; private set; }
            internal long CurrentEncodedBytes { get; private set; }
            internal EvidenceReference CurrentParent { get; private set; }
            internal string CurrentCoverage { get; private set; }
            internal TimelineEntry CurrentTimeline { get; private set; }
            internal IndexEntry CurrentIndex { get; private set; }
            internal long? CurrentUseCount { get; private set; }
            internal bool CurrentUseSetKnown { get; private set; }
            internal ItemUse CurrentUse { get; private set; }
            internal SealedJob CurrentJob { get; private set; }
            internal TriggerFact CurrentTrigger { get; private set; }
            internal EvidenceGap CurrentGap { get; private set; }

            internal void ClearCurrent()
            {
                CurrentList = null; CurrentParent = null; CurrentCoverage = null; CurrentTimeline = null;
                CurrentIndex = null; CurrentUse = null; CurrentJob = null; CurrentTrigger = null; CurrentGap = null;
                CurrentUseCount = null; CurrentUseSetKnown = false;
                CurrentEncodedBytes = 0;
            }

            // [Constraint] one header/count/whole-value atom. The outer quantum must consume input before reporting
            //   Scanning; a v5 index's already-read header may be yielded after its last use without more input here.
            //   The owner advances a fixed trial copy over a bounded raw window; only a whole successful atom
            //   replaces the retained scan. Interruption therefore changes no retained grammar or digest state.
            internal void Advance(BundleValueReader reader)
            {
                ClearCurrent(); reader.CheckCut();
                while (true)
                {
                    long from = reader.Position;
                    switch (_part)
                    {
                        case FoundationPart.Header:
                            _version = reader.ReadHeader(FoundationKind);
                            if (!reader.Present()) throw new InvalidDataException("Missing foundation.");
                            _content = (ContentKind)reader.Enum(ContentKindMembers);
                            if (_version < 5)
                            {
                                _spine = reader.LegacySpinePrefix();
                                _part = _spine == null ? FoundationPart.TimelineCount : FoundationPart.CoverageCount;
                            }
                            else
                            {
                                _spine = reader.Spine(); _source = reader.Source(); _declaredCounts = reader.Counts();
                                if (_spine == null || _source == null || _declaredCounts == null)
                                    throw new InvalidDataException("Missing paged foundation header.");
                                _part = FoundationPart.CoverageCount;
                            }
                            return;
                        case FoundationPart.CoverageCount:
                            _coverageCount = ReadCount(reader); BeginList(_coverageCount);
                            if (_version >= 5) SameCount(_coverageCount, _declaredCounts.CoverageLimits);
                            _part = FoundationPart.Coverage; return;
                        case FoundationPart.Coverage:
                            if (_remaining <= 0) { _part = FoundationPart.TimelineCount; continue; }
                            if (BeginFrame(reader)) return;
                            CurrentCoverage = reader.Text(); EndFrame(reader, from);
                            Yield(PublishedReviewList.CoverageLimits, from, reader.Position); return;
                        case FoundationPart.TimelineCount:
                            _timelineCount = ReadCount(reader); BeginList(_timelineCount);
                            if (_version >= 5) SameCount(_timelineCount, _declaredCounts.Timeline);
                            _part = FoundationPart.Timeline; return;
                        case FoundationPart.Timeline:
                            if (_remaining <= 0) { _part = FoundationPart.IndexCount; continue; }
                            if (BeginFrame(reader)) return;
                            CurrentTimeline = reader.Timeline(_version); EndFrame(reader, from);
                            Yield(PublishedReviewList.Timeline, from, reader.Position); return;
                        case FoundationPart.IndexCount:
                            _indexCount = ReadCount(reader); BeginList(_indexCount);
                            if (_version >= 5) SameCount(_indexCount, _declaredCounts.Index);
                            _part = FoundationPart.IndexPrefix; return;
                        case FoundationPart.IndexPrefix:
                            if (_remaining <= 0) { _part = FoundationPart.JobsCount; continue; }
                            if (_version >= 5)
                            {
                                if (BeginFrame(reader)) return;
                                _pendingIndex = reader.IndexHeader(); EndFrame(reader, from);
                                _part = FoundationPart.IndexUseCount; return;
                            }
                            if (!reader.Present())
                            { CurrentIndex = null; Yield(PublishedReviewList.Index, from, reader.Position); return; }
                            reader.ReserveDecoded(512);
                            _pendingIndex = new IndexEntry(reader.Reference(), reader.Producer(), reader.Occurrence(),
                                null, default(SealedPayload), false);
                            _part = FoundationPart.IndexUseCount; return;
                        case FoundationPart.IndexUseCount:
                            _usesCount = ReadCount(reader); _usesRemaining = _usesCount ?? 0; _useOrdinal = 0;
                            _hasStill = _usesCount.HasValue ? (bool?)false : null;
                            _allVideo = _usesCount.HasValue ? (bool?)(_usesCount.Value != 0) : null;
                            _part = FoundationPart.IndexUses; return;
                        case FoundationPart.IndexUses:
                            if (_usesRemaining <= 0) { _part = FoundationPart.IndexTail; continue; }
                            if (BeginFrame(reader)) return;
                            CurrentUse = reader.ItemUse(); EndFrame(reader, from);
                            if (CurrentUse == null)
                            {
                                if (_hasStill != true) _hasStill = null;
                                if (_allVideo != false) _allVideo = null;
                            }
                            else
                            {
                                if (CurrentUse.Role == ItemRole.AdmittedStill) _hasStill = true;
                                if (CurrentUse.Role != ItemRole.VideoInput) _allVideo = false;
                            }
                            CurrentParent = _pendingIndex == null ? null : _pendingIndex.Item;
                            CurrentList = PublishedReviewList.ItemUses; CurrentOrdinal = _useOrdinal++;
                            CurrentEncodedBytes = reader.Position - from; _usesRemaining--; return;
                        case FoundationPart.IndexTail:
                            if (_version < 5)
                            {
                                SealedPayload payload = (SealedPayload)reader.Enum(SealedPayloadMembers);
                                bool reviewCopy = reader.Bool(); reader.ReserveDecoded(1024);
                                ItemUseSummary uses = new ItemUseSummary(_pendingIndex.Item,
                                    _usesCount.HasValue ? ItemUseSetStanding.Present : ItemUseSetStanding.Missing,
                                    _usesCount, _hasStill, _allVideo);
                                _pendingIndex = new IndexEntry(_pendingIndex.Item, _pendingIndex.Producer,
                                    _pendingIndex.Occurrence, uses, payload, reviewCopy);
                            }
                            else if (_pendingIndex != null && _pendingIndex.UseSummary != null)
                            {
                                ItemUseSummary original = _pendingIndex.UseSummary;
                                if (original.Standing == ItemUseSetStanding.Missing && _usesCount.HasValue
                                    || original.Standing == ItemUseSetStanding.Present && original.Count.HasValue
                                        && original.Count != _usesCount)
                                    throw new InvalidDataException("Another qualified complete-parent use set.");
                            }
                            CurrentUseCount = _usesCount; CurrentUseSetKnown = true;
                            CurrentIndex = _pendingIndex; _pendingIndex = null;
                            Yield(PublishedReviewList.Index, from, reader.Position); return;
                        case FoundationPart.JobsCount:
                            _jobCount = ReadCount(reader); BeginList(_jobCount);
                            if (_version >= 5) SameCount(_jobCount, _declaredCounts.Jobs);
                            _part = FoundationPart.Jobs; return;
                        case FoundationPart.Jobs:
                            if (_remaining <= 0) { _part = FoundationPart.TriggersCount; continue; }
                            if (BeginFrame(reader)) return;
                            CurrentJob = reader.Job(_version); EndFrame(reader, from);
                            Yield(PublishedReviewList.Jobs, from, reader.Position); return;
                        case FoundationPart.TriggersCount:
                            _triggerCount = ReadCount(reader); BeginList(_triggerCount);
                            if (_version >= 5) SameCount(_triggerCount, _declaredCounts.Triggers);
                            _part = FoundationPart.Triggers; return;
                        case FoundationPart.Triggers:
                            if (_remaining <= 0) { _part = FoundationPart.GapsCount; continue; }
                            if (BeginFrame(reader)) return;
                            CurrentTrigger = reader.Trigger(); EndFrame(reader, from);
                            Yield(PublishedReviewList.Triggers, from, reader.Position); return;
                        case FoundationPart.GapsCount:
                            _gapCount = ReadCount(reader); BeginList(_gapCount);
                            if (_version >= 5) SameCount(_gapCount, _declaredCounts.Gaps);
                            _part = FoundationPart.Gaps; return;
                        case FoundationPart.Gaps:
                            if (_remaining <= 0) { _part = FoundationPart.Manifest; continue; }
                            if (BeginFrame(reader)) return;
                            CurrentGap = reader.Gap(); EndFrame(reader, from);
                            Yield(PublishedReviewList.Gaps, from, reader.Position); return;
                        case FoundationPart.Manifest:
                            _manifestDigest = reader.Text(); reader.End();
                            if (_version >= 5 && (_source.Reference == null ||
                                !string.Equals(_manifestDigest, _source.Reference.ManifestDigest, StringComparison.Ordinal)))
                                throw new InvalidDataException("Another original source digest.");
                            _part = FoundationPart.Complete; return;
                        default:
                            throw new InvalidOperationException("The foundation scan is complete.");
                    }
                }
            }

            private long? ReadCount(BundleValueReader reader)
            { return _version < 5 ? LegacyCount(reader.ArrayCount()) : reader.NullableCount(); }
            private static long? LegacyCount(int count) { return count < 0 ? (long?)null : count; }
            private static void SameCount(long? actual, long? declared)
            { if (actual != declared) throw new InvalidDataException("Another paged foundation section count."); }
            private void BeginList(long? count) { _remaining = count ?? 0; _ordinal = 0; }
            private void Yield(PublishedReviewList list, long from, long to)
            {
                CurrentList = list; CurrentOrdinal = _ordinal++; CurrentEncodedBytes = to - from; _remaining--;
                if (list == PublishedReviewList.Index) _part = FoundationPart.IndexPrefix;
            }
            private bool BeginFrame(BundleValueReader reader)
            {
                if (_version < 5) return false;
                if (!_frameLength.HasValue) { _frameLength = reader.FrameLength(); return true; }
                reader.AdmitFrame(_frameLength.Value); return false;
            }
            private void EndFrame(BundleValueReader reader, long from)
            {
                if (_version < 5) return;
                reader.FrameEnd(from, _frameLength.Value); _frameLength = null;
            }
        }
    }
}
