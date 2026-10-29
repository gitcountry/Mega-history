// ◆ Original-cut qualification loops for this review operation; all owner cursors leave in finally.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;

namespace Mega.TestExecutionReview.Serves_ReviewReads.Reads_ReviewSlices
{
    internal sealed partial class ReviewRetrieval
    {
        private ReviewStatus PublishedItem(ExecutionBinding binding, ReviewHeader header, EvidenceReference item,
            MonotonicCut cut, CancellationToken cancellation, out IndexEntry found)
        {
            found = null;
            ReviewTraversal traversal = BeginRows(new ReviewSource(binding, header, null, null), 1);
            try
            {
                while (!traversal.Complete)
                {
                    ReviewRow row;
                    ReviewStatus status = NextRow(ref traversal, cut, cancellation, out row);
                    if (status != ReviewStatus.Found) return status;
                    if (row != null && row.Index != null && ReviewBindings.Item(row.Index.Item, item))
                    { found = row.Index; return ReviewStatus.Found; }
                }
                return ReviewStatus.Found;
            }
            finally { CloseRows(traversal); }
        }
        private bool Ended(MonotonicCut cut, CancellationToken cancellation)
        { return cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested) != CutEnd.None; }
        private ReviewStatus EndStatus(MonotonicCut cut, CancellationToken cancellation)
        {
            CutEnd end = cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
            return end == CutEnd.Expired ? ReviewStatus.Expired : end == CutEnd.Withdrawn ? ReviewStatus.Cancelled : ReviewStatus.Unavailable;
        }
        private static bool Advances(long pass, long offset, long nextPass, long nextOffset)
        { return nextPass >= 0 && nextOffset >= 0 && (nextPass > pass || nextPass == pass && nextOffset > offset); }

        private PublicationAnswer Publication(ExecutionBinding binding, MonotonicCut cut, CancellationToken cancellation)
        {
            PublicationReadCursor cursor = null, held = null;
            long pass = -1, offset = -1;
            try
            {
                while (!Ended(cut, cancellation))
                {
                    PublicationAnswer answer = _publication.ReadPublication(new ReadPublicationRequest(binding,
                        new PublicationReadWorkBudget(_limits.SourceQuantumBytes), cursor, cut), cancellation);
                    if (answer == null) break;
                    if (answer.Progress != null && answer.Progress.Continuation != null) held = cursor = answer.Progress.Continuation;
                    if (Ended(cut, cancellation)) break;
                    if (answer.Status != PublicationReadStatus.Scanning) return answer;
                    if (answer.Progress == null || cursor == null || !Advances(pass, offset,
                        answer.Progress.CompletedPasses, answer.Progress.NextInputOffset)) break;
                    pass = answer.Progress.CompletedPasses; offset = answer.Progress.NextInputOffset;
                }
                ReviewStatus ended = EndStatus(cut, cancellation);
                return new PublicationAnswer(ended == ReviewStatus.Expired ? PublicationReadStatus.Expired :
                    ended == ReviewStatus.Cancelled ? PublicationReadStatus.Cancelled : PublicationReadStatus.Unavailable,
                    null, null, null, PublicationReadIssue.Storage);
            }
            finally { if (held != null) _publication.ReleasePublicationRead(held); }
        }

        private FoundationAnswer Foundation(ExecutionBinding binding, MonotonicCut cut, CancellationToken cancellation)
        {
            PublicationReadCursor cursor = null, held = null;
            long pass = -1, offset = -1;
            try
            {
                while (!Ended(cut, cancellation))
                {
                    FoundationAnswer answer = _publication.ReadFoundation(new ReadPublicationRequest(binding,
                        new PublicationReadWorkBudget(_limits.SourceQuantumBytes), cursor, cut), cancellation);
                    if (answer == null) break;
                    if (answer.Progress != null && answer.Progress.Continuation != null) held = cursor = answer.Progress.Continuation;
                    if (Ended(cut, cancellation)) break;
                    if (answer.Status != PublicationReadStatus.Scanning) return answer;
                    if (answer.Progress == null || cursor == null || !Advances(pass, offset,
                        answer.Progress.CompletedPasses, answer.Progress.NextInputOffset)) break;
                    pass = answer.Progress.CompletedPasses; offset = answer.Progress.NextInputOffset;
                }
                ReviewStatus ended = EndStatus(cut, cancellation);
                return new FoundationAnswer(ended == ReviewStatus.Expired ? PublicationReadStatus.Expired :
                    ended == ReviewStatus.Cancelled ? PublicationReadStatus.Cancelled : PublicationReadStatus.Unavailable,
                    null, null, PublicationReadIssue.Storage);
            }
            finally { if (held != null) _publication.ReleasePublicationRead(held); }
        }

        private PublicationPageAnswer PublishedPage(ExecutionBinding binding, PublicationRef publication,
            PublicationFailure failure, EvidenceReference parent, PublishedReviewList list, long from,
            int maxItems, long maxPayload, MonotonicCut cut, CancellationToken cancellation)
        {
            PublicationReadCursor cursor = null, held = null;
            long pass = -1, offset = -1;
            try
            {
                while (!Ended(cut, cancellation))
                {
                    var budget = new PublicationReadPageBudget(maxItems, maxPayload);
                    var work = new PublicationReadWorkBudget(_limits.SourceQuantumBytes);
                    ReadPublicationPageRequest request = list == PublishedReviewList.FailureItems ?
                        new ReadPublicationPageRequest(binding, failure, from, budget, work, cursor, cut) :
                        list == PublishedReviewList.ItemUses ?
                        new ReadPublicationPageRequest(binding, publication, parent, from, budget, work, cursor, cut) :
                        new ReadPublicationPageRequest(binding, publication, list, from, budget, work, cursor, cut);
                    PublicationPageAnswer answer = _publication.ReadPublicationPage(request, cancellation);
                    if (answer == null) break;
                    if (answer.Progress != null && answer.Progress.Continuation != null) held = cursor = answer.Progress.Continuation;
                    if (answer.Page != null && answer.Page.Continuation != null) held = answer.Page.Continuation;
                    if (Ended(cut, cancellation)) break;
                    if (answer.Status != PublicationPageStatus.Scanning) return answer;
                    if (answer.Progress == null || cursor == null || !Advances(pass, offset,
                        answer.Progress.CompletedPasses, answer.Progress.NextInputOffset)) break;
                    pass = answer.Progress.CompletedPasses; offset = answer.Progress.NextInputOffset;
                }
                ReviewStatus ended = EndStatus(cut, cancellation);
                return new PublicationPageAnswer(ended == ReviewStatus.Expired ? PublicationPageStatus.Expired :
                    ended == ReviewStatus.Cancelled ? PublicationPageStatus.Cancelled : PublicationPageStatus.Unavailable,
                    null, null, PublicationReadIssue.Storage);
            }
            finally { if (held != null) _publication.ReleasePublicationRead(held); }
        }

        private EvidenceAnswer InventoryPage(ExecutionBinding binding, InventoryReadPin pin, EvidenceReadSelection selection,
            long from, int maxItems, long maxPayload, MonotonicCut cut, CancellationToken cancellation)
        {
            EvidenceReadCursor cursor = null, held = null;
            long pass = -1, offset = -1;
            try
            {
                while (!Ended(cut, cancellation))
                {
                    EvidenceAnswer answer = _evidence.ReadEvidence(new ReadEvidenceRequest(binding,
                        pin == null ? null : new InventoryReadExpectation(pin, 0), selection, from,
                        new SourceReadPageBudget(maxItems, maxPayload), new SourceReadWorkBudget(_limits.SourceQuantumBytes),
                        cursor, cut), cancellation);
                    if (answer == null) break;
                    if (answer.Progress != null && answer.Progress.Continuation != null) held = cursor = answer.Progress.Continuation;
                    if (answer.Page != null && answer.Page.Continuation != null) held = answer.Page.Continuation;
                    if (Ended(cut, cancellation)) break;
                    if (answer.Status != EvidenceReadStatus.Scanning) return answer;
                    if (answer.Progress == null || cursor == null || !Advances(pass, offset,
                        answer.Progress.CompletedPasses, answer.Progress.NextInputOffset)) break;
                    pass = answer.Progress.CompletedPasses; offset = answer.Progress.NextInputOffset;
                }
                ReviewStatus ended = EndStatus(cut, cancellation);
                return new EvidenceAnswer(ended == ReviewStatus.Expired ? EvidenceReadStatus.Expired :
                    ended == ReviewStatus.Cancelled ? EvidenceReadStatus.Cancelled : EvidenceReadStatus.Unavailable,
                    null, null, null, SourceReadIssue.Storage);
            }
            finally { if (held != null) _evidence.ReleaseEvidenceRead(held); }
        }

        private static ReviewStatus PageStatus(PublicationPageAnswer answer)
        {
            if (answer == null) return ReviewStatus.Unavailable;
            return answer.Status == PublicationPageStatus.Expired ? ReviewStatus.Expired :
                answer.Status == PublicationPageStatus.Cancelled ? ReviewStatus.Cancelled :
                answer.Status == PublicationPageStatus.Absent ? ReviewStatus.Absent : ReviewStatus.Unavailable;
        }
        private static bool PageMatches(PublicationPage page, PublicationRef publication, PublishedReviewList list, long from)
        { return page != null && page.List == list && page.FromIndex == from && ReviewBindings.Publication(page.Publication, publication); }
        private static bool InventoryMatches(EvidenceReadPage page, InventoryReadPin pin, EvidenceReadKind kind, long from)
        { return page != null && ReviewBindings.Inventory(page.Pin, pin) && page.Selection != null &&
            page.Selection.Kind == kind && page.FromIndex == from; }
        private static bool Next(long from, int count, bool more, out long? next)
        {
            next = null;
            if (!more) return true;
            if (count <= 0 || from > long.MaxValue - count) return false;
            next = from + count; return true;
        }
    }
}
