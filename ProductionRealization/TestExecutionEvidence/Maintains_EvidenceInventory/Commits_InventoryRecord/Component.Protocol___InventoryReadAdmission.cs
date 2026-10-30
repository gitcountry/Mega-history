// ◆ Fresh authority-head observation and finite owner admission before a retained read capability is created.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    internal sealed partial class InventoryCommitter
    {
        // [Constraint] a head is bounded by the existing MaxHeadBytes. Reserve its raw read, hash and scalar
        //   interpretation as three full passes before submitting that indivisible control observation.
        private const long HeadReadWork = 3L * InventoryFormat.MaxHeadBytes;

        private InventoryCursorStart StartCursor(InventoryCursorQuery template, long work,
            MonotonicCut cut, CancellationToken cancellation)
        {
            // [Constraint] private writer censuses may be called under the own gate. Their public entry already joins
            //   expired foreign progress outside it; do not call ER.ReleaseRead from inside that gate during a nested
            //   scan.
            DrainReadMemory(!template.RetainEmpty);
            Outcome end = Late(cut, cancellation);
            if (end != Outcome.Done) return StartStopped(end);
            InventoryReadAdmission admission = _terms.BeginOperation(template.Binding);
            if (admission == null) return StartFailed(InventoryCursorRunStatus.Unavailable, SourceReadIssue.ReaderCapacity);
            IInventoryRowScan main = null;
            IInventoryFrameScan frame = null;
            bool retained = false;
            try
            {
                long held = InventoryReadMemoryCharge.Query(template);
                long native = InventoryReadMemoryCharge.NativeContext(template.Binding) + 32 + 4096;
                if (held > _readLimits.MaxStateBytesPerRead || native > _readLimits.MaxStateBytesPerRead - held)
                    return StartFailed(InventoryCursorRunStatus.Unavailable, SourceReadIssue.ReaderCapacity);
                if (work < HeadReadWork) return StartFailed(InventoryCursorRunStatus.Unavailable, SourceReadIssue.WorkBudget);
                if (_gate.Acting(template.Binding)) return StartFailed(InventoryCursorRunStatus.Changing, SourceReadIssue.None);
                InventoryHeadRead read = _store.ReadHead(template.Binding, cut, cancellation);
                work -= HeadReadWork;
                end = Late(cut, cancellation);
                if (end != Outcome.Done) return StartStopped(end);
                if (read.Status == InventoryHeadStatus.Absent && !template.RetainEmpty)
                    return StartFailed(InventoryCursorRunStatus.Absent, SourceReadIssue.None);
                if (read.Status == InventoryHeadStatus.Foreign)
                    return StartFailed(InventoryCursorRunStatus.Refused, SourceReadIssue.Foreign);
                if (read.Status != InventoryHeadStatus.Found && read.Status != InventoryHeadStatus.Absent)
                    return StartFailed(InventoryCursorRunStatus.Unavailable,
                        read.Status == InventoryHeadStatus.Corrupt ? SourceReadIssue.Corrupt :
                        read.Status == InventoryHeadStatus.Incompatible ? SourceReadIssue.IncompatibleFormat : SourceReadIssue.Storage);
                InventoryHead head = read.Status == InventoryHeadStatus.Absent ? Genesis : read.Head;
                if (template.Expected != null && head.Revision < template.Expected.MinimumRevision)
                    return StartFailed(InventoryCursorRunStatus.Unavailable, SourceReadIssue.ExpectedDataMissing);
                InventoryReadPin exact = template.Expected == null ? null : template.Expected.ExactPin;
                bool authenticate = false;
                if (exact != null)
                {
                    if (exact.Revision > head.Revision || exact.CommittedEndOffset > head.EndOffset)
                        return StartFailed(InventoryCursorRunStatus.Unavailable, SourceReadIssue.ExpectedDataMissing);
                    if (exact.Revision == 0) head = Genesis;
                    else if (exact.Revision == head.Revision)
                    {
                        if (exact.CommittedEndOffset != head.EndOffset || !string.Equals(exact.TailDigest, head.TailDigest))
                            return StartFailed(InventoryCursorRunStatus.Unavailable, SourceReadIssue.DigestMismatch);
                    }
                    else authenticate = true;
                }
                var query = new InventoryCursorQuery(template.Operation, template.Binding, head, template.Expected,
                    template.Selection, template.Source, template.List, template.Parent, template.Digest,
                    template.FromIndex, template.PageBudget, template.ExpectedSeries, template.ExactProducer, template.RetainEmpty, template.WriteKey);
                InventoryCursorState state = NewCursorState(template.FromIndex);
                string token;
                if (authenticate)
                {
                    frame = _store.BeginFrameScan(query.Binding, head, cut, cancellation);
                    if (frame == null) return StartStoppedOrCapacity(cut, cancellation);
                    token = frame.Identity;
                    state = new InventoryCursorState(InventoryCursorPhase.Authenticating, 0, 0, 0, 0,
                        null, null, true, 0, state.Census, 0, template.FromIndex, state.Page, 0, false);
                }
                else
                {
                    main = NewCursorScan(query, state, cut, cancellation);
                    if (main == null) return StartStoppedOrCapacity(cut, cancellation);
                    token = main.Identity;
                }
                if (!_terms.RetainCursor(admission, token, query, state, main, frame))
                    return StartStoppedOrCapacity(cut, cancellation);
                retained = true;
                if (!authenticate) BeginCursorFold(admission.Token, query, state);
                return new InventoryCursorStart(InventoryCursorRunStatus.Scanning, SourceReadIssue.None,
                    new InventoryCursorEntry(InventoryCursorEntryStatus.Entered, admission.Token, query, state, token), work);
            }
            finally
            {
                if (!retained)
                {
                    if (main != null) main.Close();
                    if (frame != null) frame.Close();
                }
                main = null; frame = null;
                _terms.EndOperation(admission);
            }
        }

        private InventoryCursorStart StartStoppedOrCapacity(MonotonicCut cut, CancellationToken cancellation)
        {
            Outcome end = Late(cut, cancellation);
            return end == Outcome.Done ? StartFailed(InventoryCursorRunStatus.Unavailable, SourceReadIssue.ReaderCapacity) : StartStopped(end);
        }
        private static InventoryCursorStart StartStopped(Outcome end)
        { return StartFailed(end == Outcome.Expired ? InventoryCursorRunStatus.Expired : InventoryCursorRunStatus.Cancelled, SourceReadIssue.None); }
        private static InventoryCursorStart StartFailed(InventoryCursorRunStatus status, SourceReadIssue issue)
        { return new InventoryCursorStart(status, issue, null, 0); }
    }
}
