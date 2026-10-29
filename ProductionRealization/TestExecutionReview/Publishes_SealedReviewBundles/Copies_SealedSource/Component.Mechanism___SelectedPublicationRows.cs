// ◆ Bounded selected rows, kept privately until full source qualification and copied into one returned page.
using System;
using System.Collections.Immutable;
using System.IO;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;

namespace Mega.TestExecutionReview.Publishes_SealedReviewBundles.Copies_SealedSource
{
    internal sealed partial class PublicationStore
    {
        private sealed class PublicationSelectedRows
        {
            private readonly ReadPublicationPageRequest _request;
            private readonly TimelineEntry[] _timeline;
            private readonly IndexEntry[] _index;
            private readonly SealedJob[] _jobs;
            private readonly TriggerFact[] _triggers;
            private readonly EvidenceGap[] _gaps;
            private readonly string[] _coverage;
            private readonly EvidenceReference[] _failureItems;
            private readonly ItemUse[] _uses;
            private long _payloadBytes;
            private long _decodedBytes;
            private int _count;
            private bool _closed;
            private PublicationReadIssue _firstRowIssue;
            private bool _parentFound;
            private EvidenceReference _actualParent;
            private long? _parentUseCount;
            private bool _parentUseSetKnown;

            internal PublicationSelectedRows(ReadPublicationPageRequest request)
            {
                _request = request;
                int count = request.PageBudget.MaxItems;
                switch (request.List)
                {
                    case PublishedReviewList.Timeline: _timeline = new TimelineEntry[count]; break;
                    case PublishedReviewList.Index: _index = new IndexEntry[count]; break;
                    case PublishedReviewList.Jobs: _jobs = new SealedJob[count]; break;
                    case PublishedReviewList.Triggers: _triggers = new TriggerFact[count]; break;
                    case PublishedReviewList.Gaps: _gaps = new EvidenceGap[count]; break;
                    case PublishedReviewList.CoverageLimits: _coverage = new string[count]; break;
                    case PublishedReviewList.FailureItems: _failureItems = new EvidenceReference[count]; break;
                    case PublishedReviewList.ItemUses: _uses = new ItemUse[count]; break;
                    default: throw new ArgumentException("Unknown publication list.");
                }
            }
            // [Constraint] includes the temporary maximum-size slot array and its eventual immutable copy before
            //   either allocation; promoted decoded values are added conservatively, never inferred from wire size.
            internal static long SlotReservation(int maxItems) { return checked((long)maxItems * 16 + 128); }
            internal long Reserved { get { return checked(SlotReservation(_request.PageBudget.MaxItems) + _decodedBytes); } }
            internal int Count { get { return _count; } }
            internal PublicationReadIssue FirstRowIssue { get { return _firstRowIssue; } }
            internal bool ParentFound { get { return _parentFound; } }
            internal long? ParentUseCount { get { return _parentUseCount; } }
            internal bool ParentUseSetKnown { get { return _parentUseSetKnown; } }

            internal void ObserveParent(FoundationScan scan, long available)
            {
                if (_request.List != PublishedReviewList.ItemUses || scan.CurrentList != PublishedReviewList.Index
                    || scan.CurrentIndex == null || !SameItem(_request.ParentItem, scan.CurrentIndex.Item)) return;
                if (_parentFound) throw new InvalidDataException("Ambiguous original parent item.");
                ItemUseSummary original = scan.CurrentIndex.UseSummary;
                EvidenceReference actualItem = scan.CurrentIndex.Item;
                if (original != null && !SameItem(original.Item, actualItem))
                    throw new InvalidDataException("Another complete-parent use summary.");
                long retain = checked(512 + StringDecoded(actualItem.ExecutionId)
                    + StringDecoded(actualItem.ItemId) + StringDecoded(actualItem.Generation) + StringDecoded(actualItem.Sha256));
                if (retain > available) throw new BundleReadPressure(false);
                _parentFound = true;
                _decodedBytes += retain; _actualParent = actualItem;
                _parentUseCount = scan.CurrentUseCount; _parentUseSetKnown = scan.CurrentUseSetKnown;
                // [Constraint] exact complete-parent match was checked against the original row first. Retain only
                //   the ORIGINAL parent (including spelling), not the discarded index row or a rewritten summary.
            }

            internal bool Wants(FoundationScan scan)
            {
                return !_closed && scan.CurrentList == _request.List && scan.CurrentOrdinal >= _request.FromIndex
                    && (_request.List != PublishedReviewList.ItemUses || SameItem(_request.ParentItem, scan.CurrentParent));
            }
            internal bool WantsFailure(long ordinal)
            { return !_closed && _request.List == PublishedReviewList.FailureItems && ordinal >= _request.FromIndex; }

            internal void Keep(FoundationScan scan, long payloadBytes, long decodedBytes, long availableForSelection)
            {
                if (!Admit(payloadBytes, decodedBytes, availableForSelection)) return;
                switch (_request.List)
                {
                    case PublishedReviewList.Timeline: _timeline[_count] = scan.CurrentTimeline; break;
                    case PublishedReviewList.Index: _index[_count] = scan.CurrentIndex; break;
                    case PublishedReviewList.Jobs: _jobs[_count] = scan.CurrentJob; break;
                    case PublishedReviewList.Triggers: _triggers[_count] = scan.CurrentTrigger; break;
                    case PublishedReviewList.Gaps: _gaps[_count] = scan.CurrentGap; break;
                    case PublishedReviewList.CoverageLimits: _coverage[_count] = scan.CurrentCoverage; break;
                    case PublishedReviewList.ItemUses: _uses[_count] = scan.CurrentUse; break;
                    default: throw new InvalidOperationException("Another selected publication arm.");
                }
                Added(payloadBytes, decodedBytes);
            }
            internal void KeepFailure(EvidenceReference value, long payloadBytes, long decodedBytes, long availableForSelection)
            {
                if (!Admit(payloadBytes, decodedBytes, availableForSelection)) return;
                _failureItems[_count] = value; Added(payloadBytes, decodedBytes);
            }
            private bool Admit(long payloadBytes, long decodedBytes, long available)
            {
                if (_closed) return false;
                PublicationReadIssue issue = payloadBytes > _request.PageBudget.MaxPayloadBytes - _payloadBytes
                    ? PublicationReadIssue.PageBudget : decodedBytes > available ? PublicationReadIssue.ReaderCapacity
                    : PublicationReadIssue.None;
                if (issue == PublicationReadIssue.None) return true;
                _closed = true;
                if (_count == 0) _firstRowIssue = issue;
                return false;
            }
            private void Added(long payloadBytes, long decodedBytes)
            {
                _payloadBytes += payloadBytes; _decodedBytes += decodedBytes; _count++;
                if (_count == _request.PageBudget.MaxItems) _closed = true;
            }

            internal PublicationPage Page(PublicationRef publication, PublicationFailure failure, long? total,
                PublicationReadCursor continuation)
            {
                bool more = total.HasValue && _request.FromIndex < total.Value - _count;
                if (more && _count == 0) throw new InvalidOperationException("An empty page cannot advance.");
                PublicationPageEnd end = more ? PublicationPageEnd.More : PublicationPageEnd.Complete;
                PublicationReadCursor next = more ? continuation : null;
                switch (_request.List)
                {
                    case PublishedReviewList.Timeline: return new PublicationPage(publication, _request.FromIndex, ImmutableArray.Create(_timeline, 0, _count), end, next);
                    case PublishedReviewList.Index: return new PublicationPage(publication, _request.FromIndex, ImmutableArray.Create(_index, 0, _count), end, next);
                    case PublishedReviewList.Jobs: return new PublicationPage(publication, _request.FromIndex, ImmutableArray.Create(_jobs, 0, _count), end, next);
                    case PublishedReviewList.Triggers: return new PublicationPage(publication, _request.FromIndex, ImmutableArray.Create(_triggers, 0, _count), end, next);
                    case PublishedReviewList.Gaps: return new PublicationPage(publication, _request.FromIndex, ImmutableArray.Create(_gaps, 0, _count), end, next);
                    case PublishedReviewList.CoverageLimits: return new PublicationPage(publication, _request.FromIndex, ImmutableArray.Create(_coverage, 0, _count), end, next);
                    case PublishedReviewList.FailureItems: return new PublicationPage(failure, _request.FromIndex, ImmutableArray.Create(_failureItems, 0, _count), end, next);
                    case PublishedReviewList.ItemUses: return new PublicationPage(publication, _actualParent, _request.FromIndex, ImmutableArray.Create(_uses, 0, _count), end, next);
                    default: throw new InvalidOperationException("Another selected publication arm.");
                }
            }
        }

        // [Constraint] size the exact bounded returned binary row arm, including only its header rather than a
        //   parent's growing uses. Entry/JSON has its separate output-encoding budget; this is SRB's row encoding.
        private long SelectedEncodedBytes(FoundationScan scan, MonotonicCut cut, CancellationToken cancellation)
        {
            using (var counter = new BundleSizingStream())
            using (var binary = new BinaryWriter(counter))
            {
                var writer = new BundleValueWriter(binary, _time, cut, cancellation, 0);
                switch (scan.CurrentList)
                {
                    case PublishedReviewList.Timeline: writer.Timeline(scan.CurrentTimeline); break;
                    case PublishedReviewList.Index: writer.IndexHeader(scan.CurrentIndex); break;
                    case PublishedReviewList.Jobs: writer.Job(scan.CurrentJob); break;
                    case PublishedReviewList.Triggers: writer.Trigger(scan.CurrentTrigger); break;
                    case PublishedReviewList.Gaps: writer.Gap(scan.CurrentGap); break;
                    case PublishedReviewList.CoverageLimits: writer.Text(scan.CurrentCoverage); break;
                    case PublishedReviewList.ItemUses: writer.ItemUse(scan.CurrentUse); break;
                    default: throw new InvalidOperationException("Another selected foundation arm.");
                }
                writer.Flush(); return counter.Length;
            }
        }
        private long SelectedEncodedBytes(EvidenceReference item, MonotonicCut cut, CancellationToken cancellation)
        {
            using (var counter = new BundleSizingStream())
            using (var binary = new BinaryWriter(counter))
            {
                var writer = new BundleValueWriter(binary, _time, cut, cancellation, 0);
                writer.Reference(item); writer.Flush(); return counter.Length;
            }
        }
    }
}
