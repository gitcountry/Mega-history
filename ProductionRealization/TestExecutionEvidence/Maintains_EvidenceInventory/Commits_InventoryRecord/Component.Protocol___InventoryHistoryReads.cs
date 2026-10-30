// ◆ Bounded current-history summary traversal at one captured pin and the original cut.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    internal sealed partial class InventoryCommitter
    {
        // [Constraint] the caller holds an InventoryReadMemory reservation through this call and every use of the
        // returned summary. A verified pin identifies the prefix; only the provider's completed Summary establishes
        // its facts. Every acquired progress capability is released on success, failure, cancellation and exception.
        private ReadExecutionResult ReadHistorySummary(ExecutionBinding binding, ExecutionReadExpectation expectation,
            MonotonicCut cut, CancellationToken cancellation, out Outcome failed, bool conflictOnForeign = false,
            long callerHeldBytes = 0)
        {
            failed = Outcome.Unavailable;
            if (_readLimits == null || _readLimits.MaxStateBytesPerRead <= 0 || _readLimits.MaxDecodedRowBytes <= 0)
                return null;
            ExecutionReadCursor cursor = null;
            ExecutionHistoryPin captured = null;
            long passes = -1, offset = -1;
            try
            {
                while (true)
                {
                    Outcome late = Late(cut, cancellation);
                    if (late != Outcome.Done) { failed = late; return null; }
                    long own = 8192 + InventoryReadMemoryCharge.Binding(binding) +
                        InventoryReadMemoryCharge.Text(cursor == null ? null : cursor.Token);
                    if (expectation != null)
                    {
                        own += 64 + InventoryReadMemoryCharge.Text(expectation.TerminalIdentity);
                        if (expectation.ExactPin != null) own += 96 + InventoryReadMemoryCharge.Binding(expectation.ExactPin.Binding) +
                            InventoryReadMemoryCharge.Text(expectation.ExactPin.TailDigest);
                    }
                    if (captured != null) own += 96 + InventoryReadMemoryCharge.Binding(captured.Binding) +
                        InventoryReadMemoryCharge.Text(captured.TailDigest);
                    // D is the existing decoded incoming-row allowance, not encoded page bytes. A matched composer
                    // must prove the actual ER return graph H <= D. Admit D plus already-held caller/progress graphs
                    // BEFORE invocation; the post-Ready measurement below is only a defensive contradiction check.
                    if (callerHeldBytes < 0 || own > _readLimits.MaxStateBytesPerRead ||
                        callerHeldBytes > _readLimits.MaxStateBytesPerRead - own ||
                        _readLimits.MaxDecodedRowBytes > _readLimits.MaxStateBytesPerRead - own - callerHeldBytes)
                        return null;
                    var request = new ReadExecutionRequest(binding, expectation, ExecutionReadSelection.ForSummary(),
                        new ExecutionReadPageBudget(1, long.MaxValue),
                        new ExecutionReadWorkBudget(long.MaxValue, int.MaxValue), cursor, cut);
                    ReadExecutionResult read = _history.ReadExecution(request, cancellation);
                    // Take ownership of the returned token before releasing the replaced one. The finally still
                    // joins that new capability if releasing the old one throws.
                    ExecutionReadCursor previous = cursor;
                    cursor = read == null || read.Progress == null ? null : read.Progress.Continuation;
                    if (previous != null && (cursor == null || !string.Equals(previous.Token, cursor.Token, StringComparison.Ordinal)))
                        _history.ReleaseRead(previous);
                    late = Late(cut, cancellation);
                    if (late != Outcome.Done) { failed = late; return null; }
                    if (read == null) return null;
                    if (read.Status == ReadExecutionStatus.Refused && read.Refusal == RefusalExplanation.Foreign)
                    { failed = conflictOnForeign ? Outcome.Refused : Outcome.Unavailable; return null; }
                    if (read.Status == ReadExecutionStatus.Scanning)
                    {
                        ExecutionReadProgress progress = read.Progress;
                        if (cursor == null || progress.CapturedPin == null ||
                            !InventoryFormat.SameBinding(binding, progress.CapturedPin.Binding) ||
                            progress.CompletedPasses < 0 || progress.NextOffset < 0 ||
                            progress.NextOffset > progress.CapturedPin.CommittedEndOffset ||
                            captured != null && (!SameHistoryPin(captured, progress.CapturedPin) ||
                                progress.CompletedPasses < passes ||
                                progress.CompletedPasses == passes && progress.NextOffset <= offset)) return null;
                        captured = progress.CapturedPin; passes = progress.CompletedPasses; offset = progress.NextOffset;
                        continue;
                    }
                    if (read.Status == ReadExecutionStatus.Ready)
                    {
                        ExecutionReadPage page = read.Page;
                        if (page == null || page.Pin == null || page.Summary == null ||
                            page.Selection == null || page.Selection.Kind != ExecutionReadKind.Summary ||
                            captured != null && !SameHistoryPin(captured, page.Pin) ||
                            !MatchesHistoryExpectation(page.Pin, page.Summary, expectation)) return null;
                        if (!InventoryFormat.SameBinding(binding, page.Pin.Binding) ||
                            page.Summary.Activation != null && !InventoryFormat.SameBinding(binding, page.Summary.Activation.Binding))
                        { failed = conflictOnForeign ? Outcome.Refused : Outcome.Unavailable; return null; }
                        long graph = InventoryHistoryMemory.Summary(page.Pin, page.Summary);
                        if (graph > _readLimits.MaxDecodedRowBytes || graph > _readLimits.MaxStateBytesPerRead - own - callerHeldBytes)
                            return null;
                    }
                    failed = read.Status == ReadExecutionStatus.Expired ? Outcome.Expired :
                        read.Status == ReadExecutionStatus.Cancelled ? Outcome.Cancelled : Outcome.Done;
                    return read;
                }
            }
            finally { if (cursor != null) _history.ReleaseRead(cursor); }
        }

        private static bool MatchesHistoryExpectation(ExecutionHistoryPin pin, ExecutionSummary summary,
            ExecutionReadExpectation expectation)
        {
            return expectation == null ||
                (expectation.ExactPin == null || SameHistoryPin(pin, expectation.ExactPin)) &&
                pin.Revision >= expectation.MinimumRevision &&
                (string.IsNullOrEmpty(expectation.TerminalIdentity) || summary.Terminal != null &&
                    string.Equals(summary.Terminal.Identity, expectation.TerminalIdentity, StringComparison.Ordinal));
        }
    }
}
