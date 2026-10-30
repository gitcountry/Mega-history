// ◆ Synchronous callers keep their same bounded read reservation through projections and the final native operation.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    internal sealed partial class InventoryCommitter
    {
        private InventoryCensusRead ReadCensus(InventoryCursorQuery query, MonotonicCut cut,
            CancellationToken cancellation, bool payloadProjection = false)
        {
            InventoryCursorStart started = StartCursor(query, long.MaxValue, cut, cancellation);
            if (started.Entry == null)
                return new InventoryCensusRead(started.Status, started.Issue, 0,
                    started.Status == InventoryCursorRunStatus.Absent ? Genesis : null,
                    started.Status == InventoryCursorRunStatus.Absent ? InventoryCensusRules.Empty() : null, null);
            long id = started.Entry.Id;
            if (payloadProjection) _terms.RequestPayloadProjection(id);
            InventoryCursorState state = started.Entry.State;
            query = started.Entry.Query;
            long work = started.RemainingWork;
            started = null;
            bool keep = false;
            try
            {
                InventoryCursorRun run = WalkCursor(id, ref query, state, ref work, cut, cancellation);
                state = null;
                bool usable = _terms.UpdateCursor(id, run.State);
                Outcome late = Late(cut, cancellation);
                if (late != Outcome.Done) return new InventoryCensusRead(late == Outcome.Expired
                    ? InventoryCursorRunStatus.Expired : InventoryCursorRunStatus.Cancelled, SourceReadIssue.None, 0, null, null, null);
                if (!usable) return new InventoryCensusRead(InventoryCursorRunStatus.Unavailable,
                    SourceReadIssue.ReaderCapacity, 0, null, null, null);
                if (run.Status != InventoryCursorRunStatus.Complete)
                    return new InventoryCensusRead(run.Status == InventoryCursorRunStatus.Scanning
                        ? InventoryCursorRunStatus.Unavailable : run.Status,
                        run.Status == InventoryCursorRunStatus.Scanning ? SourceReadIssue.WorkBudget : run.Issue, 0, null, null, null);
                InventoryReadPin pin = CursorPin(query);
                if (run.State.Census.Revision != pin.Revision)
                    return new InventoryCensusRead(InventoryCursorRunStatus.Unavailable, SourceReadIssue.Corrupt, 0, null, null, null);
                keep = true;
                return new InventoryCensusRead(InventoryCursorRunStatus.Complete, SourceReadIssue.None, id,
                    query.Head, run.State.Census, run.State.QualifiedSeriesEnd,
                    run.State.Page.Length == 0 ? null : run.State.Page[0], InventoryReadMemoryCharge.Rows(query, run.State));
            }
            finally
            {
                if (!keep) { _terms.LeaveCursor(id, true); DrainReadMemory(false); }
            }
        }

        private void CloseCensus(long ticket)
        {
            if (ticket == 0) return;
            _terms.LeaveCursor(ticket, true); DrainReadMemory(false);
        }

        private InventorySeriesBasis SeriesBasis(ExecutionBinding binding, SampleSeriesReference expected,
            MonotonicCut cut, CancellationToken cancellation)
        {
            var query = new InventoryCursorQuery(InventoryReadOperation.Evidence, binding, Genesis, null,
                EvidenceReadSelection.ForSummary(), null, default(SealedSourceList), null, null,
                0, new SourceReadPageBudget(1, long.MaxValue), expected);
            InventoryCensusRead read = ReadCensus(query, cut, cancellation);
            if (read.Status != InventoryCursorRunStatus.Complete)
                return new InventorySeriesBasis(read.Status, read.Issue, 0, 0, null, null, 0);
            long ticket = read.Ticket;
            bool transferred = false;
            try
            {
                var basis = new InventorySeriesBasis(read.Status, read.Issue, ticket, read.Census.Samples,
                    read.Census.Series, read.ExpectedSeriesEnd, InventoryReadMemoryCharge.Query(query) + 1024);
                // [Constraint] the full census's policy/source/header graphs leave this operation before a series
                //   decoder starts. The same full reservation remains held; no second slot or uncharged overlap.
                if (!_terms.UpdateCursor(ticket, NewCursorState(0)))
                    return new InventorySeriesBasis(InventoryCursorRunStatus.Unavailable, SourceReadIssue.ReaderCapacity,
                        0, 0, null, null, 0);
                transferred = true;
                return basis;
            }
            finally { if (!transferred) CloseCensus(ticket); }
        }

        private InventoryPayloadBasis PayloadBasis(ExecutionBinding binding, EvidenceReference item,
            MonotonicCut cut, CancellationToken cancellation)
        {
            InventoryPayloadBasis reused = ReusedPayloadBasis(binding, item, cut, cancellation);
            if (reused != null) return reused;
            var query = new InventoryCursorQuery(InventoryReadOperation.Evidence, binding, Genesis, null,
                EvidenceReadSelection.ForItem(item), null, default(SealedSourceList), null, null,
                0, new SourceReadPageBudget(1, long.MaxValue));
            InventoryCensusRead read = ReadCensus(query, cut, cancellation, true);
            if (read.Status != InventoryCursorRunStatus.Complete)
                return new InventoryPayloadBasis(read.Status, read.Issue, 0, null, false, false, 0);
            long ticket = read.Ticket;
            bool transferred = false;
            try
            {
                ItemSummary selected = read.Row == null ? null : read.Row.Item;
                var basis = new InventoryPayloadBasis(read.Status, read.Issue, ticket,
                    selected == null ? null : selected.Item, selected != null && selected.DeletionEstablished,
                    read.Census.Items.HasValue, InventoryReadMemoryCharge.Query(query) +
                        InventoryReadMemoryCharge.Item(selected == null ? null : selected.Item) + 1024 +
                        _terms.PayloadProjectionBytes(ticket));
                selected = null;
                if (!_terms.UpdateCursor(ticket, NewCursorState(0)))
                    return new InventoryPayloadBasis(InventoryCursorRunStatus.Unavailable, SourceReadIssue.ReaderCapacity,
                        0, null, false, false, 0);
                transferred = true;
                return basis;
            }
            finally { if (!transferred) CloseCensus(ticket); }
        }
    }
}
