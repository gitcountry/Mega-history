// ◆ Exact current item qualification precedes an admitted full payload hash and bounded byte reply.
using System.Threading;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    internal sealed partial class InventoryCommitter
    {
        private PayloadAnswer ReadPayloadRows(PayloadRequest request, CancellationToken cancellation)
        {
            if (request == null || !InventoryReadQueries.Binding(request.Binding) ||
                !InventoryReadQueries.Item(request.Item, request.Binding) || request.Offset < 0 || request.MaxBytes <= 0)
                return Payload(PayloadStatus.Refused, RetainedDataUnavailableReason.None);
            InventoryPayloadBasis basis = PayloadBasis(request.Binding, request.Item, request.Cut, cancellation);
            try
            {
                if (basis.Status != InventoryCursorRunStatus.Complete)
                {
                    if (basis.Status == InventoryCursorRunStatus.Absent) return Payload(PayloadStatus.Missing, RetainedDataUnavailableReason.None);
                    return Payload(basis.Status == InventoryCursorRunStatus.Expired ? PayloadStatus.Expired :
                        basis.Status == InventoryCursorRunStatus.Cancelled ? PayloadStatus.Cancelled :
                        basis.Status == InventoryCursorRunStatus.Refused ? PayloadStatus.Refused : PayloadStatus.Unavailable,
                        basis.Status == InventoryCursorRunStatus.Unavailable ? basis.Issue == SourceReadIssue.ReaderCapacity
                            ? RetainedDataUnavailableReason.ReaderCapacity : RetainedDataUnavailableReason.Storage : RetainedDataUnavailableReason.None);
                }
                if (basis.Item == null) return Payload(basis.KnownItems ? PayloadStatus.Missing : PayloadStatus.Unavailable,
                    basis.KnownItems ? RetainedDataUnavailableReason.None : RetainedDataUnavailableReason.Storage);
                if (basis.Deleted) return Payload(PayloadStatus.Retired, RetainedDataUnavailableReason.None);
                long projected = _terms.PayloadProjectionBytes(basis.Operation == null ? basis.Ticket : basis.Operation.Token);
                if (projected != 0 && !InventoryReadMemoryCharge.PayloadFits(request.Binding, basis.Item,
                    request.Offset, request.MaxBytes, _readLimits.MaxStateBytesPerRead - basis.HeldBytes,
                    _readLimits.MaxDecodedRowBytes))
                {
                    // [Constraint] keeping an optional projection must not refuse an otherwise admitted healthy
                    //   payload.
                    _terms.DropPayloadProjection(basis.Operation == null ? basis.Ticket : basis.Operation.Token);
                    basis = new InventoryPayloadBasis(basis.Status, basis.Issue, basis.Ticket, basis.Item,
                        basis.Deleted, basis.KnownItems, basis.HeldBytes - projected, basis.Operation);
                }
                long allowance = _readLimits.MaxStateBytesPerRead - basis.HeldBytes;
                if (allowance <= 0) return Payload(PayloadStatus.Unavailable, RetainedDataUnavailableReason.ReaderCapacity);
                StoredPayloadPage page = _store.ReadVerifiedPayload(request.Binding, basis.Item, request.Offset,
                    request.MaxBytes, allowance, _readLimits.MaxDecodedRowBytes, request.Cut, cancellation);
                Outcome late = Late(request.Cut, cancellation);
                if (late != Outcome.Done) return Payload(late == Outcome.Expired ? PayloadStatus.Expired : PayloadStatus.Cancelled,
                    RetainedDataUnavailableReason.None);
                if (page.Status == StoredPayloadPageStatus.Found)
                    return new PayloadAnswer(PayloadStatus.Bytes, page.Bytes, basis.Item.Length, basis.Item.Sha256,
                        RetainedDataUnavailableReason.None);
                return Payload(page.Status == StoredPayloadPageStatus.Expired ? PayloadStatus.Expired :
                    page.Status == StoredPayloadPageStatus.Cancelled ? PayloadStatus.Cancelled : PayloadStatus.Unavailable,
                    page.Status == StoredPayloadPageStatus.Absent ? RetainedDataUnavailableReason.ExpectedDataMissing :
                    page.Status == StoredPayloadPageStatus.Mismatch ? RetainedDataUnavailableReason.DigestMismatch :
                    page.Status == StoredPayloadPageStatus.Capacity ? RetainedDataUnavailableReason.ReaderCapacity :
                    page.Status == StoredPayloadPageStatus.Expired || page.Status == StoredPayloadPageStatus.Cancelled
                    ? RetainedDataUnavailableReason.None : RetainedDataUnavailableReason.Storage);
            }
            finally
            {
                if (basis.Operation != null) _terms.EndOperation(basis.Operation);
                else CloseCensus(basis.Ticket);
            }
        }
    }
}
