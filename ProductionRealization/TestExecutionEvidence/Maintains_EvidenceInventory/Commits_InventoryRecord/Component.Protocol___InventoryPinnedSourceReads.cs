// ◆ Public pinned source command/lifecycle pages: fresh source qualification, one charged ER quantum, exact pin.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Maintains_ExecutionRecord;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    internal sealed partial class InventoryCommitter
    {
        private InventorySourceReadResult ReadPinnedSourceRows(long id, InventoryCursorQuery query,
            InventoryCursorState state, string token, long remainingWork, MonotonicCut cut, CancellationToken cancellation)
        {
            SourceManifest source = SourceDescriptor(state.Census);
            if (source == null || !InventoryReadQueries.SameSource(query.Source, source.Reference))
                return SourceStopped(InventoryCursorRunStatus.Refused, SourceReadIssue.DigestMismatch, null);
            SealedExecution execution = source.Execution;
            if (execution == null || execution.Pin == null || execution.Summary == null ||
                !InventoryFormat.SameBinding(query.Binding, execution.Pin.Binding) || execution.Summary.Activation == null ||
                !InventoryFormat.SameBinding(query.Binding, execution.Summary.Activation.Binding))
                return SourceStopped(InventoryCursorRunStatus.Unavailable, SourceReadIssue.Corrupt, null);
            if (_history == null) return SourceStopped(InventoryCursorRunStatus.Unavailable, SourceReadIssue.Storage, null);
            InventoryHistoryPageState previous = _terms.CursorHistory(id);
            long ordinal = previous == null ? 0 : previous.Ordinal;
            long wanted = state.PageStart;
            if (ordinal > wanted) return SourceStopped(InventoryCursorRunStatus.Unavailable, SourceReadIssue.Corrupt, null);
            if (previous != null && previous.Complete) return EmptyPinnedSourcePage(query, source, wanted);
            long own = SealPlus(4096 + InventoryReadMemoryCharge.Text(previous == null || previous.Cursor == null ? null : previous.Cursor.Token),
                InventoryReadMemoryCharge.Rows(query, state));
            long incoming = _readLimits.MaxDecodedRowBytes;
            if (own > _readLimits.MaxStateBytesPerRead || incoming > _readLimits.MaxStateBytesPerRead - own)
                return SourceStopped(InventoryCursorRunStatus.Unavailable, SourceReadIssue.ReaderCapacity, null);
            // [Constraint] source work remains encoded input examined, including inventory rescans. WalkCursor debits
            //   its actual input through ref remainingWork. This call submits at most ONE ER quantum from what remains;
            //   D independently preadmits the entire returned graph under the matched H<=D construction law.
            if (remainingWork < 1) return SourceStopped(InventoryCursorRunStatus.Unavailable, SourceReadIssue.WorkBudget, null);
            bool commands = query.List == SealedSourceList.Commands;
            ExecutionReadSelection selection = commands ? ExecutionReadSelection.ForCommands() : ExecutionReadSelection.ForLifecycle(null);
            ReadExecutionResult read = _history.ReadExecution(new ReadExecutionRequest(query.Binding,
                new ExecutionReadExpectation(execution.Pin, 0, null), selection,
                new ExecutionReadPageBudget(1, long.MaxValue), new ExecutionReadWorkBudget(remainingWork, int.MaxValue),
                previous == null ? null : previous.Cursor, cut), cancellation);
            ExecutionReadCursor returned = read == null ? null : read.Progress != null ? read.Progress.Continuation :
                read.Page == null ? null : read.Page.Commands != null ? read.Page.Commands.Continuation :
                read.Page.Lifecycle == null ? null : read.Page.Lifecycle.Continuation;
            var held = new InventoryHistoryPageState(returned, ordinal, false,
                previous == null ? -1 : previous.Passes, previous == null ? -1 : previous.Offset);
            if (!_terms.ReplaceCursorHistory(id, held))
            {
                if (returned != null) _history.ReleaseRead(returned);
                return SourceStopped(InventoryCursorRunStatus.Unavailable, SourceReadIssue.ReaderCapacity, null);
            }
            if (previous != null && previous.Cursor != null &&
                (returned == null || !string.Equals(previous.Cursor.Token, returned.Token, StringComparison.Ordinal)))
                _history.ReleaseRead(previous.Cursor);
            Outcome late = Late(cut, cancellation);
            if (late != Outcome.Done)
            {
                if (read != null && read.Status == ReadExecutionStatus.Ready) ResetPinnedHistory(id);
                _terms.UpdateCursor(id, HistoryCursorPosition(state, wanted));
                return SourceStopped(late == Outcome.Expired ? InventoryCursorRunStatus.Expired : InventoryCursorRunStatus.Cancelled,
                    SourceReadIssue.None, SourceProgress(state, token));
            }
            if (read == null) return SourceStopped(InventoryCursorRunStatus.Unavailable, SourceReadIssue.Storage, null);
            if (read.Status == ReadExecutionStatus.Scanning)
            {
                ExecutionReadProgress progress = read.Progress;
                if (returned == null || progress == null || !SameHistoryPin(execution.Pin, progress.CapturedPin) ||
                    progress.CompletedPasses < 0 || progress.NextOffset < 0 || progress.NextOffset > execution.Pin.CommittedEndOffset ||
                    previous == null && progress.CompletedPasses == 0 && progress.NextOffset == 0 ||
                    previous != null && previous.Passes >= 0 && (progress.CompletedPasses < previous.Passes ||
                        progress.CompletedPasses == previous.Passes && progress.NextOffset <= previous.Offset))
                    return SourceStopped(InventoryCursorRunStatus.Unavailable, SourceReadIssue.Corrupt, null);
                _terms.ReplaceCursorHistory(id, new InventoryHistoryPageState(returned, ordinal, false,
                    progress.CompletedPasses, progress.NextOffset));
                _terms.UpdateCursor(id, HistoryCursorPosition(state, wanted));
                // [Constraint] this is the actual newly completed inventory qualification pass. Foreign progress is
                //   validated independently above; no selected fact, fabricated offset or assumed history count
                //   escapes.
                return SourceStopped(InventoryCursorRunStatus.Scanning, SourceReadIssue.None, SourceProgress(state, token));
            }
            if (read.Status != ReadExecutionStatus.Ready)
            {
                InventoryCursorRunStatus status = read.Status == ReadExecutionStatus.Expired ? InventoryCursorRunStatus.Expired :
                    read.Status == ReadExecutionStatus.Cancelled ? InventoryCursorRunStatus.Cancelled : InventoryCursorRunStatus.Unavailable;
                SourceReadIssue issue = read.Unavailable == ReadUnavailableReason.ReaderCapacity ? SourceReadIssue.ReaderCapacity :
                    read.Unavailable == ReadUnavailableReason.PageBudget ? SourceReadIssue.PageBudget :
                    read.Unavailable == ReadUnavailableReason.WorkBudget ? SourceReadIssue.WorkBudget :
                    read.Unavailable == ReadUnavailableReason.ExpectedRecordMissing ? SourceReadIssue.ExpectedDataMissing :
                    read.Status == ReadExecutionStatus.SelectionUnknown ? SourceReadIssue.None : SourceReadIssue.Storage;
                return SourceStopped(status, issue, status == InventoryCursorRunStatus.Expired || status == InventoryCursorRunStatus.Cancelled
                    ? SourceProgress(state, token) : null);
            }
            ExecutionReadPage page = read.Page;
            if (page == null || !SameHistoryPin(execution.Pin, page.Pin) || page.Selection == null || page.Selection.Kind != selection.Kind ||
                (commands ? page.Commands == null || page.Lifecycle != null : page.Lifecycle == null || page.Commands != null))
                return SourceStopped(InventoryCursorRunStatus.Unavailable, SourceReadIssue.Corrupt, null);
            bool missing = commands ? page.Commands.Items.IsDefault : page.Lifecycle.Items.IsDefault;
            int count = missing ? 0 : commands ? page.Commands.Items.Length : page.Lifecycle.Items.Length;
            ExecutionPageEnd end = commands ? page.Commands.End : page.Lifecycle.End;
            long? total = commands ? source.Counts.Commands : source.Counts.Lifecycle;
            if (count > 1 || end != ExecutionPageEnd.More && end != ExecutionPageEnd.Complete ||
                end == ExecutionPageEnd.More && (missing || count == 0 || returned == null) ||
                end == ExecutionPageEnd.Complete && returned != null || missing && ordinal != 0)
                return SourceStopped(InventoryCursorRunStatus.Unavailable, SourceReadIssue.Corrupt, null);
            if (missing)
            {
                if (total.HasValue) return SourceStopped(InventoryCursorRunStatus.Unavailable, SourceReadIssue.Corrupt, null);
                _terms.ReplaceCursorHistory(id, new InventoryHistoryPageState(null, 0, true));
                return SourceValue(InventoryCursorRunStatus.Complete, SourceReadIssue.None, source, null, null, true);
            }
            if (ordinal == long.MaxValue && count != 0) return SourceStopped(InventoryCursorRunStatus.Unavailable, SourceReadIssue.Corrupt, null);
            long next = ordinal + count;
            if (end == ExecutionPageEnd.Complete && total.HasValue && total.Value != next ||
                total.HasValue && next > total.Value)
                return SourceStopped(InventoryCursorRunStatus.Unavailable, SourceReadIssue.Corrupt, null);
            _terms.ReplaceCursorHistory(id, new InventoryHistoryPageState(returned, next, end == ExecutionPageEnd.Complete));
            if (count == 0 || ordinal < wanted && end == ExecutionPageEnd.Complete) return EmptyPinnedSourcePage(query, source, wanted);
            if (ordinal < wanted)
            {
                _terms.UpdateCursor(id, HistoryCursorPosition(state, wanted));
                return SourceStopped(InventoryCursorRunStatus.Scanning, SourceReadIssue.None, SourceProgress(state, token));
            }
            long rowBytes = SealPlus(512, incoming);
            long encoding = rowBytes > (long.MaxValue - 8192) / 6 ? long.MaxValue : 8192 + 6 * rowBytes;
            if (incoming > _readLimits.MaxStateBytesPerRead - own || encoding > _readLimits.MaxStateBytesPerRead - own - incoming)
                return SourceStopped(InventoryCursorRunStatus.Unavailable, SourceReadIssue.ReaderCapacity, null);
            InventoryLogRow row = commands ? new InventoryLogRow(page.Pin.Revision, ordinal, page.Commands.Items[0], rowBytes) :
                new InventoryLogRow(page.Pin.Revision, ordinal, page.Lifecycle.Items[0], rowBytes);
            if (commands ? row.Command == null : row.Lifecycle == null)
                return SourceStopped(InventoryCursorRunStatus.Unavailable, SourceReadIssue.Corrupt, null);
            if (InventoryFormat.PageRowBytes(row) > query.PageBudget.MaxPayloadBytes)
                return SourceStopped(InventoryCursorRunStatus.Unavailable, SourceReadIssue.PageBudget, null);
            bool more = end == ExecutionPageEnd.More;
            _terms.UpdateCursor(id, HistoryCursorPosition(state, next));
            var cursor = more ? new SourceReadCursor(token) : null;
            SealedSourcePage result = commands ? new SealedSourcePage(source.Reference, ordinal,
                ImmutableArray.Create(row.Command), more ? SourcePageEnd.More : SourcePageEnd.Complete, cursor) :
                new SealedSourcePage(source.Reference, ordinal, ImmutableArray.Create(row.Lifecycle),
                    more ? SourcePageEnd.More : SourcePageEnd.Complete, cursor);
            return SourceValue(InventoryCursorRunStatus.Complete, SourceReadIssue.None, source, result, null, false);
        }

        private static InventorySourceReadResult EmptyPinnedSourcePage(InventoryCursorQuery query, SourceManifest source, long from)
        {
            SealedSourcePage page = query.List == SealedSourceList.Commands ? new SealedSourcePage(source.Reference, from,
                ImmutableArray<CommandFact>.Empty, SourcePageEnd.Complete, null) : new SealedSourcePage(source.Reference, from,
                ImmutableArray<LifecycleFact>.Empty, SourcePageEnd.Complete, null);
            return SourceValue(InventoryCursorRunStatus.Complete, SourceReadIssue.None, source, page, null, false);
        }

        private static InventoryCursorState HistoryCursorPosition(InventoryCursorState s, long next)
        {
            return new InventoryCursorState(InventoryCursorPhase.Complete, s.MainOrdinal, s.ProbeOrdinal, s.CompletedPasses,
                s.InputOffset, s.Candidate, s.Latest, s.First, s.Matches, s.Census, s.SelectedRows, s.PageStart,
                s.Page, s.PageBytes, s.More, next, s.SelectedParent, s.QualifiedSeriesEnd, s.UseFacts);
        }

        private void ResetPinnedHistory(long id)
        {
            InventoryHistoryPageState history = _terms.CursorHistory(id);
            if (history != null && history.Cursor != null) _history.ReleaseRead(history.Cursor);
            _terms.ReplaceCursorHistory(id, null);
        }
    }
}
