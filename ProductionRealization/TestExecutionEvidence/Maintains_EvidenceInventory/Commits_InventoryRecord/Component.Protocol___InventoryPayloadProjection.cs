// ◆ Positive selected facts are reused only after fresh authority and complete actual-prefix verification.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    internal sealed partial class InventoryCommitter
    {
        // [Constraint] null chooses the original complete semantic census. A failed actual verification never chooses
        //   it as a fallback which might conceal corruption. The operation retains its whole projection/native/output
        //   allowance through the final payload call; no returned basis points back to the table.
        private InventoryPayloadBasis ReusedPayloadBasis(ExecutionBinding binding, EvidenceReference requested,
            MonotonicCut cut, CancellationToken cancellation)
        {
            DrainReadMemory();
            Outcome late = Late(cut, cancellation);
            if (late != Outcome.Done) return ProjectionStopped(late);
            InventoryReadAdmission admission = _terms.BeginPayloadOperation(binding);
            if (admission == null) return ProjectionFailed(SourceReadIssue.ReaderCapacity);
            IInventoryFrameScan frame = null;
            bool keep = false;
            try
            {
                InventoryHead expected; long projectionBytes;
                if (!_terms.PayloadProjectionHead(admission, out expected, out projectionBytes)) return null;
                long held = 12288 + InventoryReadMemoryCharge.Binding(binding) +
                    InventoryReadMemoryCharge.Item(requested) + projectionBytes;
                long native = InventoryReadMemoryCharge.NativeContext(binding) + 4096;
                if (held > _readLimits.MaxStateBytesPerRead || native > _readLimits.MaxStateBytesPerRead - held)
                { _terms.DropPayloadProjection(admission.Token); return null; }
                if (_gate.Acting(binding)) return new InventoryPayloadBasis(InventoryCursorRunStatus.Changing,
                    SourceReadIssue.None, 0, null, false, false, 0);
                InventoryHeadRead head = _store.ReadHead(binding, cut, cancellation);
                late = Late(cut, cancellation);
                if (late != Outcome.Done) return ProjectionStopped(late);
                if (head.Status != InventoryHeadStatus.Found)
                {
                    _terms.DropPayloadProjection(admission.Token);
                    if (head.Status == InventoryHeadStatus.Absent)
                        return new InventoryPayloadBasis(InventoryCursorRunStatus.Absent, SourceReadIssue.None, 0, null, false, false, 0);
                    if (head.Status == InventoryHeadStatus.Foreign)
                        return new InventoryPayloadBasis(InventoryCursorRunStatus.Refused, SourceReadIssue.Foreign, 0, null, false, false, 0);
                    return ProjectionFailed(head.Status == InventoryHeadStatus.Corrupt ? SourceReadIssue.Corrupt :
                        head.Status == InventoryHeadStatus.Incompatible ? SourceReadIssue.IncompatibleFormat : SourceReadIssue.Storage);
                }
                if (!InventoryFormat.SameHead(expected, head.Head))
                { _terms.DropPayloadProjection(admission.Token); return null; }
                frame = _store.BeginFrameScan(binding, head.Head, cut, cancellation);
                if (frame == null) return ProjectionStoppedOrCapacity(cut, cancellation);
                while (true)
                {
                    InventoryFrameScanStep step = frame.Advance(long.MaxValue, cut, cancellation);
                    late = Late(cut, cancellation);
                    if (late != Outcome.Done) return ProjectionStopped(late);
                    if (step.Status == InventoryFrameScanStatus.Frame || step.Status == InventoryFrameScanStatus.Scanning) continue;
                    if (step.Status != InventoryFrameScanStatus.Complete)
                    {
                        _terms.DropPayloadProjection(admission.Token);
                        if (step.Status == InventoryFrameScanStatus.Expired || step.Status == InventoryFrameScanStatus.Cancelled)
                            return ProjectionStopped(step.Status == InventoryFrameScanStatus.Expired ? Outcome.Expired : Outcome.Cancelled);
                        return ProjectionFailed(step.Status == InventoryFrameScanStatus.Corrupt ? SourceReadIssue.Corrupt :
                            step.Status == InventoryFrameScanStatus.Incompatible ? SourceReadIssue.IncompatibleFormat : SourceReadIssue.Storage);
                    }
                    break;
                }
                frame.Close(); frame = null;
                EvidenceReference item; bool deleted, known;
                if (!_terms.SelectPayloadProjection(admission, requested, out item, out deleted, out known)) return null;
                var basis = new InventoryPayloadBasis(InventoryCursorRunStatus.Complete, SourceReadIssue.None, 0,
                    item, deleted, known, held, admission);
                keep = true; return basis;
            }
            finally
            {
                if (frame != null) frame.Close();
                if (!keep) _terms.EndOperation(admission);
            }
        }
        private static InventoryPayloadBasis ProjectionFailed(SourceReadIssue issue)
        { return new InventoryPayloadBasis(InventoryCursorRunStatus.Unavailable, issue, 0, null, false, false, 0); }
        private static InventoryPayloadBasis ProjectionStopped(Outcome outcome)
        { return new InventoryPayloadBasis(outcome == Outcome.Expired ? InventoryCursorRunStatus.Expired :
            InventoryCursorRunStatus.Cancelled, SourceReadIssue.None, 0, null, false, false, 0); }
        private InventoryPayloadBasis ProjectionStoppedOrCapacity(MonotonicCut cut, CancellationToken cancellation)
        {
            Outcome late = Late(cut, cancellation);
            return late == Outcome.Done ? ProjectionFailed(SourceReadIssue.ReaderCapacity) : ProjectionStopped(late);
        }
    }
}
