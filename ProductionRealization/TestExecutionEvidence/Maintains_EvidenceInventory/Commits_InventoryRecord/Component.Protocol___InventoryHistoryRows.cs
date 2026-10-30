// ◆ One full original ER row at an exact pin, without copying the command/lifecycle ledgers.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Maintains_ExecutionRecord;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    internal sealed partial class InventoryCommitter
    {
        // [Constraint] The enclosing operation retains its owner allowance through all uses of the returned row.
        //   D preadmits the provider's complete reply, not an encoded page estimate. Releasing the provider cursor
        //   joins that capability; it does not release our charge for a row still held by the seal traversal.
        private Outcome HistoryRow(ExecutionHistoryPin pin, ExecutionReadSelection selection, long ordinal,
            long callerHeld, MonotonicCut cut, CancellationToken cancellation, out CommandFact command,
            out LifecycleFact lifecycle, out bool knownLedger)
        {
            command = null; lifecycle = null; knownLedger = false;
            if (pin == null || ordinal < 0 || _readLimits == null) return Outcome.Unavailable;
            ExecutionReadCursor cursor = null;
            long at = 0, passes = -1, offset = -1;
            try
            {
                while (true)
                {
                    Outcome ended = Late(cut, cancellation);
                    if (ended != Outcome.Done) return ended;
                    long control = 8192 + InventoryReadMemoryCharge.Binding(pin.Binding) +
                        InventoryReadMemoryCharge.Text(pin.TailDigest) + InventoryReadMemoryCharge.Text(cursor == null ? null : cursor.Token);
                    if (selection.Reference != null) control += 96 + InventoryReadMemoryCharge.Text(selection.Reference.ExecutionId) +
                        InventoryReadMemoryCharge.Text(selection.Reference.AdmissionId);
                    control += InventoryReadMemoryCharge.Text(selection.Identity);
                    if (callerHeld < 0 || control > _readLimits.MaxStateBytesPerRead ||
                        callerHeld > _readLimits.MaxStateBytesPerRead - control ||
                        _readLimits.MaxDecodedRowBytes > _readLimits.MaxStateBytesPerRead - control - callerHeld)
                        return Outcome.Unavailable;
                    ReadExecutionResult read = _history.ReadExecution(new ReadExecutionRequest(pin.Binding,
                        new ExecutionReadExpectation(pin, 0, null), selection,
                        new ExecutionReadPageBudget(1, long.MaxValue),
                        new ExecutionReadWorkBudget(long.MaxValue, int.MaxValue), cursor, cut), cancellation);
                    ExecutionReadCursor previous = cursor;
                    cursor = read == null ? null : read.Progress != null ? read.Progress.Continuation :
                        read.Page == null ? null : read.Page.Commands != null ? read.Page.Commands.Continuation :
                        read.Page.Lifecycle == null ? null : read.Page.Lifecycle.Continuation;
                    if (previous != null && (cursor == null || !string.Equals(previous.Token, cursor.Token, StringComparison.Ordinal)))
                        _history.ReleaseRead(previous);
                    ended = Late(cut, cancellation);
                    if (ended != Outcome.Done) return ended;
                    if (read == null) return Outcome.Unavailable;
                    if (read.Status == ReadExecutionStatus.Scanning)
                    {
                        ExecutionReadProgress progress = read.Progress;
                        if (cursor == null || !SameHistoryPin(pin, progress.CapturedPin) ||
                            progress.CompletedPasses < 0 || progress.NextOffset < 0 || progress.NextOffset > pin.CommittedEndOffset ||
                            passes >= 0 && (progress.CompletedPasses < passes ||
                                progress.CompletedPasses == passes && progress.NextOffset <= offset)) return Outcome.Unavailable;
                        passes = progress.CompletedPasses; offset = progress.NextOffset;
                        continue;
                    }
                    if (read.Status == ReadExecutionStatus.SelectionAbsent && read.Conclusion != null &&
                        SameHistoryPin(pin, read.Conclusion.Pin) && selection.Kind == ExecutionReadKind.CommandReference)
                    { knownLedger = true; return Outcome.Done; }
                    if (read.Status != ReadExecutionStatus.Ready || read.Page == null ||
                        !SameHistoryPin(pin, read.Page.Pin) || read.Page.Selection == null ||
                        read.Page.Selection.Kind != selection.Kind)
                        return read.Status == ReadExecutionStatus.Expired ? Outcome.Expired :
                            read.Status == ReadExecutionStatus.Cancelled ? Outcome.Cancelled : Outcome.Unavailable;
                    bool more;
                    if (read.Page.Commands != null)
                    {
                        CommandReadPage page = read.Page.Commands;
                        if (page.Items.IsDefault) return Outcome.Done;
                        knownLedger = true;
                        if (page.Items.Length > 1) return Outcome.Unavailable;
                        if (page.Items.Length == 1)
                        {
                            if (at == ordinal) { command = page.Items[0]; return command == null ? Outcome.Unavailable : Outcome.Done; }
                            if (at == long.MaxValue) return Outcome.Unavailable;
                            at++;
                        }
                        more = page.End == ExecutionPageEnd.More;
                        if (more && page.Items.Length == 0) return Outcome.Unavailable;
                    }
                    else if (read.Page.Lifecycle != null)
                    {
                        LifecycleReadPage page = read.Page.Lifecycle;
                        if (page.Items.IsDefault) return Outcome.Done;
                        knownLedger = true;
                        if (page.Items.Length > 1) return Outcome.Unavailable;
                        if (page.Items.Length == 1)
                        {
                            if (at == ordinal) { lifecycle = page.Items[0]; return lifecycle == null ? Outcome.Unavailable : Outcome.Done; }
                            if (at == long.MaxValue) return Outcome.Unavailable;
                            at++;
                        }
                        more = page.End == ExecutionPageEnd.More;
                        if (more && page.Items.Length == 0) return Outcome.Unavailable;
                    }
                    else return Outcome.Unavailable;
                    if (!more) return cursor == null ? Outcome.Done : Outcome.Unavailable;
                    if (cursor == null) return Outcome.Unavailable;
                    // [Constraint] a new page may begin a new scan quantum; the exact immutable pin remains unchanged.
                    passes = -1; offset = -1;
                }
            }
            finally { if (cursor != null) _history.ReleaseRead(cursor); }
        }
    }
}
