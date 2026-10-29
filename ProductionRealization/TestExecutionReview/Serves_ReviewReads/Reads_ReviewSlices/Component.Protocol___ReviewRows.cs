// ◆ Bounded same-source row traversal; source order is retained and legacy timeline keys are never assumed sorted.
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
        private ReadExecutionResult HistorySummary(ExecutionBinding binding, ExecutionHistoryPin pin,
            MonotonicCut cut, CancellationToken cancellation)
        {
            ExecutionReadCursor cursor = null, held = null;
            long pass = -1, offset = -1;
            try
            {
                while (!Ended(cut, cancellation))
                {
                    ReadExecutionResult answer = _history.ReadExecution(new ReadExecutionRequest(binding,
                        pin == null ? null : new ExecutionReadExpectation(pin, 0, ""), ExecutionReadSelection.ForSummary(),
                        new ExecutionReadPageBudget(1, _limits.MaxPagePayloadBytes),
                        new ExecutionReadWorkBudget(_limits.SourceQuantumBytes, _limits.SourceQuantumRevisions), cursor, cut), cancellation);
                    if (answer == null) break;
                    if (answer.Page != null)
                    {
                        ExecutionReadCursor returned = answer.Page.Commands != null ? answer.Page.Commands.Continuation :
                            answer.Page.Lifecycle == null ? null : answer.Page.Lifecycle.Continuation;
                        if (returned != null) held = returned;
                    }
                    if (answer.Progress != null && answer.Progress.Continuation != null) held = cursor = answer.Progress.Continuation;
                    if (Ended(cut, cancellation)) break;
                    if (answer.Status != ReadExecutionStatus.Scanning) return answer;
                    if (answer.Progress == null || cursor == null || !Advances(pass, offset,
                        answer.Progress.CompletedPasses, answer.Progress.NextOffset)) break;
                    pass = answer.Progress.CompletedPasses; offset = answer.Progress.NextOffset;
                }
                ReviewStatus ended = EndStatus(cut, cancellation);
                return new ReadExecutionResult(ended == ReviewStatus.Expired ? ReadExecutionStatus.Expired :
                    ended == ReviewStatus.Cancelled ? ReadExecutionStatus.Cancelled : ReadExecutionStatus.Unavailable,
                    ReadUnavailableReason.Storage, default(RefusalExplanation));
            }
            finally { if (held != null) _history.ReleaseRead(held); }
        }

        private static ReviewTraversal BeginRows(ReviewSource source, int list)
        { return new ReviewTraversal(source, list, false, 0, null, null, false); }
        private void CloseRows(ReviewTraversal traversal)
        { if (traversal != null && traversal.Held != null) _history.ReleaseRead(traversal.Held); }

        // [Constraint] one immutable local position is advanced by this Protocol. No delegate, generic iterator,
        //   retained selector or new capability owns traversal. Its caller closes the latest held ER cursor in finally.
        private ReviewStatus NextRow(ref ReviewTraversal traversal, MonotonicCut cut,
            CancellationToken cancellation, out ReviewRow row)
        {
            row = null;
            if (Ended(cut, cancellation)) return EndStatus(cut, cancellation);
            if (traversal.Complete) return ReviewStatus.Found;
            ReviewSource source = traversal.Source;
            int list = traversal.List;
            long from = traversal.Ordinal;
            if (source.Final)
            {
                PublishedReviewList kind = list == 0 ? PublishedReviewList.Timeline : list == 1 ? PublishedReviewList.Index :
                    list == 2 ? PublishedReviewList.Triggers : list == 3 ? PublishedReviewList.Jobs : PublishedReviewList.Gaps;
                PublicationPageAnswer answer = PublishedPage(source.Binding, source.Header.Publication, null, null,
                    kind, from, 1, _limits.MaxPagePayloadBytes, cut, cancellation);
                if (answer.Status != PublicationPageStatus.Page) return PageStatus(answer);
                PublicationPage page = answer.Page;
                if (!PageMatches(page, source.Header.Publication, kind, from)) return ReviewStatus.Unavailable;
                int count = list == 0 ? (page.Timeline.IsDefault ? -1 : page.Timeline.Length) :
                    list == 1 ? (page.Index.IsDefault ? -1 : page.Index.Length) :
                    list == 2 ? (page.Triggers.IsDefault ? -1 : page.Triggers.Length) :
                    list == 3 ? (page.Jobs.IsDefault ? -1 : page.Jobs.Length) : (page.Gaps.IsDefault ? -1 : page.Gaps.Length);
                if (count < 0 || count > 1 || from > long.MaxValue - count ||
                    page.End != PublicationPageEnd.Complete && (page.End != PublicationPageEnd.More || count == 0 || page.Continuation == null))
                    return ReviewStatus.Unavailable;
                traversal = new ReviewTraversal(source, list, false, from + count, null, null, page.End == PublicationPageEnd.Complete);
                if (count == 1) row = new ReviewRow(new ReviewPosition(list, 0, 0, from),
                    list == 0 ? page.Timeline[0] : null, list == 1 ? page.Index[0] : null,
                    list == 2 ? page.Triggers[0] : null, list == 3 ? page.Jobs[0] : null, list == 4 ? page.Gaps[0] : null);
                return ReviewStatus.Found;
            }
            if (list == 0) return NextHistoryRow(ref traversal, cut, cancellation, out row);
            if (list == 2)
            { traversal = new ReviewTraversal(source, list, false, 0, null, null, true); return ReviewStatus.Found; }
            EvidenceReadSelection selection = list == 1 ? EvidenceReadSelection.ForItems() :
                list == 3 ? EvidenceReadSelection.ForJobs() : EvidenceReadSelection.ForGaps();
            EvidenceAnswer selected = InventoryPage(source.Binding, source.Inventory.Pin, selection, from,
                1, _limits.MaxPagePayloadBytes, cut, cancellation);
            if (selected.Status != EvidenceReadStatus.Ready) return InventoryStatus(selected);
            EvidenceReadPage found = selected.Page;
            if (!InventoryMatches(found, source.Inventory.Pin, selection.Kind, from)) return ReviewStatus.Unavailable;
            int length = list == 1 ? (found.Items.IsDefault ? -1 : found.Items.Length) :
                list == 3 ? (found.Jobs.IsDefault ? -1 : found.Jobs.Length) : (found.Gaps.IsDefault ? -1 : found.Gaps.Length);
            if (length < 0 || length > 1 || from > long.MaxValue - length ||
                found.End != SourcePageEnd.Complete && (found.End != SourcePageEnd.More || length == 0 || found.Continuation == null))
                return ReviewStatus.Unavailable;
            traversal = new ReviewTraversal(source, list, false, from + length, null, null, found.End == SourcePageEnd.Complete);
            if (length == 0) return ReviewStatus.Found;
            IndexEntry index = null;
            SealedJob job = null;
            if (list == 1 && found.Items[0] != null)
            {
                ItemSummary item = found.Items[0];
                index = new IndexEntry(item.Item, item.Producer, item.Occurrence, item.UseSummary,
                    item.DeletionEstablished ? SealedPayload.Retired : SealedPayload.Present, false);
            }
            if (list == 3 && found.Jobs[0] != null)
            {
                JobSummary item = found.Jobs[0];
                job = new SealedJob(item.Job, item.Producer, item.TriggerClass, item.Disposition,
                    item.VerifiedOutput, item.Failure, item.Windows, item.Attempts);
            }
            row = new ReviewRow(new ReviewPosition(list, 0, 0, from), null, index, null, job, list == 4 ? found.Gaps[0] : null);
            return ReviewStatus.Found;
        }

        private ReviewStatus NextHistoryRow(ref ReviewTraversal traversal, MonotonicCut cut,
            CancellationToken cancellation, out ReviewRow row)
        {
            row = null;
            long pass = -1, offset = -1;
            while (!Ended(cut, cancellation))
            {
                ReviewSource source = traversal.Source;
                bool commands = !traversal.Events;
                ExecutionReadSelection selection = commands ? ExecutionReadSelection.ForCommands() : ExecutionReadSelection.ForLifecycle(null);
                ReadExecutionResult answer = _history.ReadExecution(new ReadExecutionRequest(source.Binding,
                    new ExecutionReadExpectation(source.History.Pin, 0, ""), selection,
                    new ExecutionReadPageBudget(1, _limits.MaxPagePayloadBytes),
                    new ExecutionReadWorkBudget(_limits.SourceQuantumBytes, _limits.SourceQuantumRevisions), traversal.Cursor, cut), cancellation);
                if (answer == null) return ReviewStatus.Unavailable;
                // [Constraint] retain the returned page's cleanup token even if this very call outlasted Cut.
                ExecutionReadCursor returned = answer.Page == null ? null : answer.Page.Commands != null ?
                    answer.Page.Commands.Continuation : answer.Page.Lifecycle == null ? null : answer.Page.Lifecycle.Continuation;
                if (returned != null) traversal = new ReviewTraversal(source, 0, traversal.Events, traversal.Ordinal,
                    returned, returned, false);
                if (answer.Progress != null && answer.Progress.Continuation != null)
                    traversal = new ReviewTraversal(source, 0, traversal.Events, traversal.Ordinal,
                        answer.Progress.Continuation, answer.Progress.Continuation, false);
                if (Ended(cut, cancellation)) return EndStatus(cut, cancellation);
                if (answer.Status == ReadExecutionStatus.Scanning)
                {
                    if (answer.Progress == null || traversal.Cursor == null || !Advances(pass, offset,
                        answer.Progress.CompletedPasses, answer.Progress.NextOffset)) return ReviewStatus.Unavailable;
                    pass = answer.Progress.CompletedPasses; offset = answer.Progress.NextOffset; continue;
                }
                if (answer.Status != ReadExecutionStatus.Ready) return HistoryStatus(answer);
                ExecutionReadPage page = answer.Page;
                if (page == null || !ReviewBindings.History(page.Pin, source.History.Pin) ||
                    page.Selection == null || page.Selection.Kind != selection.Kind ||
                    (commands ? page.Commands == null || page.Commands.Items.IsDefault : page.Lifecycle == null || page.Lifecycle.Items.IsDefault))
                    return ReviewStatus.Unavailable;
                int count = commands ? page.Commands.Items.Length : page.Lifecycle.Items.Length;
                ExecutionPageEnd end = commands ? page.Commands.End : page.Lifecycle.End;
                ExecutionReadCursor cursor = commands ? page.Commands.Continuation : page.Lifecycle.Continuation;
                ExecutionReadCursor held = cursor ?? traversal.Held;
                traversal = new ReviewTraversal(source, 0, traversal.Events, traversal.Ordinal, cursor, held, false);
                if (count > 1 || end != ExecutionPageEnd.Complete && (end != ExecutionPageEnd.More || count == 0 || cursor == null))
                    return ReviewStatus.Unavailable;
                if (count == 1)
                {
                    CommandFact command = commands ? page.Commands.Items[0] : null;
                    LifecycleFact fact = commands ? null : page.Lifecycle.Items[0];
                    if (commands ? command == null || command.Admission == null : fact == null) return ReviewStatus.Unavailable;
                    if (traversal.Ordinal == long.MaxValue) return ReviewStatus.Unavailable;
                    row = new ReviewRow(new ReviewPosition(0, commands ? command.Admission.Revision : fact.Revision,
                        commands ? 0 : 1, traversal.Ordinal), new TimelineEntry(commands ? TimelineEntryKind.Command : TimelineEntryKind.Lifecycle,
                        command, fact), null, null, null, null);
                    traversal = new ReviewTraversal(source, 0, traversal.Events, traversal.Ordinal + 1, cursor, held, false);
                }
                if (end == ExecutionPageEnd.Complete)
                {
                    CloseRows(traversal);
                    traversal = new ReviewTraversal(source, 0, true, 0, null, null, !commands);
                }
                if (row != null || traversal.Complete) return ReviewStatus.Found;
                pass = offset = -1;
            }
            return EndStatus(cut, cancellation);
        }
        private static ReviewStatus HistoryStatus(ReadExecutionResult answer)
        {
            return answer == null ? ReviewStatus.Unavailable : answer.Status == ReadExecutionStatus.ExecutionAbsent ? ReviewStatus.Absent :
                answer.Status == ReadExecutionStatus.Expired ? ReviewStatus.Expired :
                answer.Status == ReadExecutionStatus.Cancelled ? ReviewStatus.Cancelled : ReviewStatus.Unavailable;
        }
        private static ReviewStatus InventoryStatus(EvidenceAnswer answer)
        {
            return answer == null ? ReviewStatus.Unavailable : answer.Status == EvidenceReadStatus.Absent ? ReviewStatus.Absent :
                answer.Status == EvidenceReadStatus.Expired ? ReviewStatus.Expired :
                answer.Status == EvidenceReadStatus.Cancelled ? ReviewStatus.Cancelled : ReviewStatus.Unavailable;
        }
    }
}
