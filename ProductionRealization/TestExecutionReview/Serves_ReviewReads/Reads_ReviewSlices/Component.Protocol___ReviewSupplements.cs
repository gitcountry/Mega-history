// ◆ Qualified original coverage, failure-item and same-parent use pages; no reconstructed growing arrays.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;

namespace Mega.TestExecutionReview.Serves_ReviewReads.Reads_ReviewSlices
{
    internal sealed partial class ReviewRetrieval
    {
        public ReviewCoveragePage ReadCoverage(ReadReviewCoverageRequest request, CancellationToken cancellation)
        {
            if (request == null || request.Binding == null || request.FromIndex < 0 || request.MaxItems < 1 ||
                request.MaxPayloadBytes < 1 || string.IsNullOrEmpty(request.SourceManifestDigest) || string.IsNullOrEmpty(request.FoundationDigest))
                return Coverage(ReviewCoverageStatus.Refused);
            if (_room == 0 || request.MaxItems > _limits.MaxPageItems || request.MaxPayloadBytes > _limits.MaxPagePayloadBytes || !_admission.TryEnter())
                return Coverage(ReviewCoverageStatus.Unavailable);
            try
            {
                FoundationAnswer answer = Foundation(request.Binding, request.Cut, cancellation);
                if (answer.Status != PublicationReadStatus.Found || answer.Header == null || answer.Header.Counts == null ||
                    answer.Header.Publication == null || answer.Header.Publication.FoundationFile == null)
                    return Coverage(answer.Status == PublicationReadStatus.Expired ? ReviewCoverageStatus.Expired :
                        answer.Status == PublicationReadStatus.Cancelled ? ReviewCoverageStatus.Cancelled :
                        answer.Status == PublicationReadStatus.Absent ? ReviewCoverageStatus.Absent : ReviewCoverageStatus.Unavailable);
                ReviewHeader header = answer.Header;
                if (!ReviewBindings.Text(header.Publication.ManifestDigest, request.SourceManifestDigest) ||
                    !ReviewBindings.Text(header.Publication.FoundationFile.Sha256, request.FoundationDigest)) return Coverage(ReviewCoverageStatus.Refused);
                PublicationPageAnswer rows = PublishedPage(request.Binding, header.Publication, null, null,
                    PublishedReviewList.CoverageLimits, request.FromIndex, request.MaxItems, request.MaxPayloadBytes, request.Cut, cancellation);
                if (rows.Status == PublicationPageStatus.Missing && !header.Counts.CoverageLimits.HasValue)
                    return new ReviewCoveragePage(ReviewCoverageStatus.Missing, header.Publication.ManifestDigest,
                        header.Publication.FoundationFile.Sha256, request.FromIndex, null, default(ImmutableArray<string>), null);
                if (rows.Status != PublicationPageStatus.Page) return Coverage(CoverageStatus(PageStatus(rows)));
                PublicationPage page = rows.Page;
                long? next;
                if (!PageMatches(page, header.Publication, PublishedReviewList.CoverageLimits, request.FromIndex) ||
                    page.CoverageLimits.IsDefault || page.CoverageLimits.Length > request.MaxItems ||
                    !PageEnd(request.FromIndex, page.CoverageLimits.Length, page.End, header.Counts.CoverageLimits, out next))
                    return Coverage(ReviewCoverageStatus.Unavailable);
                return new ReviewCoveragePage(ReviewCoverageStatus.Page, page.Publication.ManifestDigest,
                    page.Publication.FoundationFile.Sha256, page.FromIndex, header.Counts.CoverageLimits, page.CoverageLimits, next);
            }
            finally { _admission.Leave(); }
        }

        public ReviewFailureItemsPage ReadFailureItems(ReadReviewFailureItemsRequest request, CancellationToken cancellation)
        {
            if (request == null || request.Binding == null || request.Failure == null || request.FromIndex < 0 ||
                request.MaxItems < 1 || request.MaxPayloadBytes < 1) return FailureItems(ReviewFailureItemsStatus.Refused);
            if (_room == 0 || request.MaxItems > _limits.MaxPageItems || request.MaxPayloadBytes > _limits.MaxPagePayloadBytes || !_admission.TryEnter())
                return FailureItems(ReviewFailureItemsStatus.Unavailable);
            try
            {
                PublicationAnswer answer = Publication(request.Binding, request.Cut, cancellation);
                if (answer.Status != PublicationReadStatus.Failed || answer.Failure == null)
                    return FailureItems(answer.Status == PublicationReadStatus.Expired ? ReviewFailureItemsStatus.Expired :
                        answer.Status == PublicationReadStatus.Cancelled ? ReviewFailureItemsStatus.Cancelled :
                        answer.Status == PublicationReadStatus.Absent ? ReviewFailureItemsStatus.Absent : ReviewFailureItemsStatus.Unavailable);
                PublicationFailure stored = answer.Failure;
                if (!ReviewBindings.Failure(stored, request.Failure)) return FailureItems(ReviewFailureItemsStatus.Refused);
                PublicationPageAnswer rows = PublishedPage(request.Binding, null, stored, null,
                    PublishedReviewList.FailureItems, request.FromIndex, request.MaxItems, request.MaxPayloadBytes, request.Cut, cancellation);
                if (rows.Status == PublicationPageStatus.Missing && !stored.ItemCount.HasValue)
                    return new ReviewFailureItemsPage(ReviewFailureItemsStatus.Missing, stored, request.FromIndex,
                        null, default(ImmutableArray<EvidenceReference>), null);
                if (rows.Status != PublicationPageStatus.Page) return FailureItems(FailureStatus(PageStatus(rows)));
                PublicationPage page = rows.Page;
                long? next;
                if (page == null || page.List != PublishedReviewList.FailureItems || page.FromIndex != request.FromIndex ||
                    !ReviewBindings.Failure(page.Failure, stored) || page.Failure.ItemCount != stored.ItemCount ||
                    page.FailureItems.IsDefault || page.FailureItems.Length > request.MaxItems ||
                    !PageEnd(request.FromIndex, page.FailureItems.Length, page.End, stored.ItemCount, out next))
                    return FailureItems(ReviewFailureItemsStatus.Unavailable);
                return new ReviewFailureItemsPage(ReviewFailureItemsStatus.Page, page.Failure, page.FromIndex,
                    page.Failure.ItemCount, page.FailureItems, next);
            }
            finally { _admission.Leave(); }
        }

        public ReviewItemUsesPage ReadItemUses(ReadReviewItemUsesRequest request, CancellationToken cancellation)
        {
            if (request == null || request.Binding == null || request.Source == null || request.ParentItem == null ||
                request.FromIndex < 0 || request.MaxItems < 1 || request.MaxPayloadBytes < 1 || !OneSource(request.Source))
                return Uses(ReviewItemUsesStatus.Refused);
            if (_room == 0 || request.MaxItems > _limits.MaxPageItems || request.MaxPayloadBytes > _limits.MaxPagePayloadBytes || !_admission.TryEnter())
                return Uses(ReviewItemUsesStatus.Unavailable);
            try { return ItemUsesAdmitted(request, cancellation); }
            finally { _admission.Leave(); }
        }

        private ReviewItemUsesPage ItemUsesAdmitted(ReadReviewItemUsesRequest request, CancellationToken cancellation)
        {
            ItemUseSummary summary;
            EvidenceReference parent;
            ReviewItemSource source;
            if (request.Source.Kind == ReviewItemSourceKind.Publication)
            {
                FoundationAnswer qualified = Foundation(request.Binding, request.Cut, cancellation);
                if (qualified.Status != PublicationReadStatus.Found || qualified.Header == null)
                    return Uses(qualified.Status == PublicationReadStatus.Expired ? ReviewItemUsesStatus.Expired :
                        qualified.Status == PublicationReadStatus.Cancelled ? ReviewItemUsesStatus.Cancelled : ReviewItemUsesStatus.Unavailable);
                if (!ReviewBindings.Publication(qualified.Header.Publication, request.Source.Publication)) return Uses(ReviewItemUsesStatus.Refused);
                IndexEntry item;
                ReviewStatus status = PublishedItem(request.Binding, qualified.Header, request.ParentItem, request.Cut, cancellation, out item);
                if (status != ReviewStatus.Found) return Uses(UsesStatus(status));
                if (item == null) return Uses(ReviewItemUsesStatus.Absent);
                summary = item.UseSummary; parent = item.Item; source = new ReviewItemSource(qualified.Header.Publication);
            }
            else
            {
                if (!ReviewBindings.Binding(request.Source.Inventory.Binding, request.Binding)) return Uses(ReviewItemUsesStatus.Refused);
                EvidenceAnswer selected = InventoryPage(request.Binding, request.Source.Inventory,
                    EvidenceReadSelection.ForItem(request.ParentItem), 0, 1, request.MaxPayloadBytes, request.Cut, cancellation);
                if (selected.Status == EvidenceReadStatus.SelectionAbsent && selected.Conclusion != null &&
                    ReviewBindings.Inventory(selected.Conclusion.Pin, request.Source.Inventory) &&
                    selected.Conclusion.Selection != null && selected.Conclusion.Selection.Kind == EvidenceReadKind.Item &&
                    ReviewBindings.Item(selected.Conclusion.Selection.Item, request.ParentItem)) return Uses(ReviewItemUsesStatus.Absent);
                if (selected.Status != EvidenceReadStatus.Ready) return Uses(UsesStatus(InventoryStatus(selected)));
                EvidenceReadPage page = selected.Page;
                if (!InventoryMatches(page, request.Source.Inventory, EvidenceReadKind.Item, 0) ||
                    !ReviewBindings.Item(page.Selection.Item, request.ParentItem) || page.Items.IsDefault || page.Items.Length != 1 ||
                    page.Items[0] == null || !ReviewBindings.Item(page.Items[0].Item, request.ParentItem)) return Uses(ReviewItemUsesStatus.Unavailable);
                summary = page.Items[0].UseSummary; parent = page.Items[0].Item; source = new ReviewItemSource(page.Pin);
            }
            return KnownItemUsesPage(request, summary, parent, source, cancellation);
        }

        private ReviewItemUsesPage KnownItemUsesPage(ReadReviewItemUsesRequest request, ItemUseSummary summary,
            EvidenceReference parent, ReviewItemSource source, CancellationToken cancellation)
        {
            if (summary == null || !ReviewBindings.Item(summary.Item, parent) || summary.Count < 0) return Uses(ReviewItemUsesStatus.Unavailable);
            // [Constraint] preserve the original header's Unknown/null knowledge. A separately qualified exact
            //   use block may still establish actual rows; its enumeration never rewrites that original summary.
            if (summary.Standing != ItemUseSetStanding.Present && summary.Standing != ItemUseSetStanding.Missing &&
                summary.Standing != ItemUseSetStanding.Unknown) return Uses(ReviewItemUsesStatus.Unavailable);

            ImmutableArray<ItemUse> uses;
            bool more;
            if (source.Kind == ReviewItemSourceKind.Publication)
            {
                PublicationPageAnswer answer = PublishedPage(request.Binding, source.Publication, null, parent,
                    PublishedReviewList.ItemUses, request.FromIndex, request.MaxItems, request.MaxPayloadBytes, request.Cut, cancellation);
                if (answer.Status == PublicationPageStatus.Missing)
                    return new ReviewItemUsesPage(ReviewItemUsesStatus.Missing, source, parent, request.FromIndex,
                        null, default(ImmutableArray<ItemUse>), null);
                if (answer.Status != PublicationPageStatus.Page) return Uses(UsesStatus(PageStatus(answer)));
                PublicationPage page = answer.Page;
                if (!PageMatches(page, source.Publication, PublishedReviewList.ItemUses, request.FromIndex) ||
                    !ReviewBindings.Item(page.ParentItem, parent)) return Uses(ReviewItemUsesStatus.Unavailable);
                if (page.End != PublicationPageEnd.Complete && page.End != PublicationPageEnd.More) return Uses(ReviewItemUsesStatus.Unavailable);
                uses = page.ItemUses; more = page.End == PublicationPageEnd.More;
                if (more && page.Continuation == null) return Uses(ReviewItemUsesStatus.Unavailable);
                source = new ReviewItemSource(page.Publication); parent = page.ParentItem;
            }
            else
            {
                EvidenceAnswer answer = InventoryPage(request.Binding, source.Inventory, EvidenceReadSelection.ForItemUses(parent),
                    request.FromIndex, request.MaxItems, request.MaxPayloadBytes, request.Cut, cancellation);
                if (answer.Status != EvidenceReadStatus.Ready) return Uses(UsesStatus(InventoryStatus(answer)));
                EvidenceReadPage page = answer.Page;
                if (!InventoryMatches(page, source.Inventory, EvidenceReadKind.ItemUsesPage, request.FromIndex) ||
                    !ReviewBindings.Item(page.Selection.Item, parent)) return Uses(ReviewItemUsesStatus.Unavailable);
                if (page.End != SourcePageEnd.Complete && page.End != SourcePageEnd.More) return Uses(ReviewItemUsesStatus.Unavailable);
                uses = page.ItemUses; more = page.End == SourcePageEnd.More;
                if (more && page.Continuation == null) return Uses(ReviewItemUsesStatus.Unavailable);
                source = new ReviewItemSource(page.Pin); parent = page.Selection.Item;
            }
            long? next;
            if (uses.IsDefault && source.Kind == ReviewItemSourceKind.Inventory)
                return new ReviewItemUsesPage(ReviewItemUsesStatus.Missing, source, parent, request.FromIndex,
                    null, default(ImmutableArray<ItemUse>), null);
            if (uses.IsDefault || uses.Length > request.MaxItems ||
                !Next(request.FromIndex, uses.Length, more, out next) ||
                !TotalFits(request.FromIndex, uses.Length, more, summary.Count)) return Uses(ReviewItemUsesStatus.Unavailable);
            long? total = summary.Count;
            if (!total.HasValue && !more && (uses.Length != 0 || request.FromIndex == 0)) total = request.FromIndex + uses.Length;
            return new ReviewItemUsesPage(ReviewItemUsesStatus.Page, source, parent, request.FromIndex, total, uses, next);
        }

        private static bool OneSource(ReviewItemSource source)
        { return source.Kind == ReviewItemSourceKind.Publication ? source.Publication != null && source.Inventory == null :
            source.Kind == ReviewItemSourceKind.Inventory && source.Inventory != null && source.Publication == null; }
        private static bool PageEnd(long from, int count, PublicationPageEnd end, long? total, out long? next)
        {
            next = null;
            return (end == PublicationPageEnd.Complete || end == PublicationPageEnd.More) &&
                Next(from, count, end == PublicationPageEnd.More, out next) && TotalFits(from, count, end == PublicationPageEnd.More, total);
        }
        private static bool TotalFits(long from, int count, bool more, long? total)
        { return from <= long.MaxValue - count && (!total.HasValue || total.Value >= 0 &&
            (more ? from + count < total.Value : count == 0 ? from >= total.Value : from + count == total.Value)); }
        private static ReviewCoverageStatus CoverageStatus(ReviewStatus status)
        { return status == ReviewStatus.Expired ? ReviewCoverageStatus.Expired : status == ReviewStatus.Cancelled ? ReviewCoverageStatus.Cancelled :
            status == ReviewStatus.Absent ? ReviewCoverageStatus.Absent : ReviewCoverageStatus.Unavailable; }
        private static ReviewFailureItemsStatus FailureStatus(ReviewStatus status)
        { return status == ReviewStatus.Expired ? ReviewFailureItemsStatus.Expired : status == ReviewStatus.Cancelled ? ReviewFailureItemsStatus.Cancelled :
            status == ReviewStatus.Absent ? ReviewFailureItemsStatus.Absent : ReviewFailureItemsStatus.Unavailable; }
        private static ReviewItemUsesStatus UsesStatus(ReviewStatus status)
        { return status == ReviewStatus.Expired ? ReviewItemUsesStatus.Expired : status == ReviewStatus.Cancelled ? ReviewItemUsesStatus.Cancelled :
            status == ReviewStatus.Absent ? ReviewItemUsesStatus.Absent : ReviewItemUsesStatus.Unavailable; }
        private static ReviewCoveragePage Coverage(ReviewCoverageStatus status)
        { return new ReviewCoveragePage(status, null, null, 0, null, default(ImmutableArray<string>), null); }
        private static ReviewFailureItemsPage FailureItems(ReviewFailureItemsStatus status)
        { return new ReviewFailureItemsPage(status, null, 0, null, default(ImmutableArray<EvidenceReference>), null); }
        private static ReviewItemUsesPage Uses(ReviewItemUsesStatus status)
        { return new ReviewItemUsesPage(status, null, null, 0, null, default(ImmutableArray<ItemUse>), null); }
    }
}
