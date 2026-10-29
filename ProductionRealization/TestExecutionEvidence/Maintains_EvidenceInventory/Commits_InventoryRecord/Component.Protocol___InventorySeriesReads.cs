// ◆ Series reads qualify their expected triple in original inventory steps before reading the same pinned series.
using System.Threading;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    internal sealed partial class InventoryCommitter
    {
        private SeriesAnswer ReadSeriesRows(ReadSeriesRequest request, CancellationToken cancellation)
        {
            if (request == null || !InventoryReadQueries.Binding(request.Binding) || request.FromIndex < 0 ||
                request.MaxItems <= 0 || !ValidReference(request.Expected))
                return SeriesOf(SeriesReadStatus.Refused, RetainedDataUnavailableReason.None);
            InventorySeriesBasis basis = SeriesBasis(request.Binding, request.Expected, request.Cut, cancellation);
            try
            {
                if (basis.Status != InventoryCursorRunStatus.Complete)
                {
                    if (basis.Status == InventoryCursorRunStatus.Absent)
                        return SeriesOf(request.Expected == null ? SeriesReadStatus.Missing : SeriesReadStatus.Unavailable,
                            request.Expected == null ? RetainedDataUnavailableReason.None : RetainedDataUnavailableReason.ExpectedDataMissing);
                    return SeriesOf(basis.Status == InventoryCursorRunStatus.Expired ? SeriesReadStatus.Expired :
                        basis.Status == InventoryCursorRunStatus.Cancelled ? SeriesReadStatus.Cancelled :
                        basis.Status == InventoryCursorRunStatus.Refused ? SeriesReadStatus.Refused :
                        basis.Status == InventoryCursorRunStatus.Changing ? SeriesReadStatus.Changing : SeriesReadStatus.Unavailable,
                        basis.Status == InventoryCursorRunStatus.Unavailable ? basis.Issue == SourceReadIssue.ReaderCapacity
                            ? RetainedDataUnavailableReason.ReaderCapacity : RetainedDataUnavailableReason.Storage : RetainedDataUnavailableReason.None);
                }
                SampleSeriesReference pin = request.Expected;
                bool live = pin == null;
                if (basis.Current == null)
                    return SeriesOf(live ? SeriesReadStatus.Missing : SeriesReadStatus.Unavailable,
                        live ? RetainedDataUnavailableReason.None : RetainedDataUnavailableReason.ExpectedDataMissing);
                if (!live && !basis.ExpectedEnd.HasValue)
                    return SeriesOf(SeriesReadStatus.Unavailable, pin.Count > basis.Samples
                        ? RetainedDataUnavailableReason.ExpectedDataMissing : RetainedDataUnavailableReason.DigestMismatch);
                if (live) pin = new SampleSeriesReference(basis.Samples, basis.Current.Digest, basis.Current.Revision);
                long allowance = _readLimits.MaxStateBytesPerRead - basis.HeldBytes;
                if (allowance <= 0) return SeriesOf(SeriesReadStatus.Unavailable, RetainedDataUnavailableReason.ReaderCapacity);
                StoredSeriesPage page = _store.ReadSeriesPage(request.Binding, live ? basis.Current.End : basis.ExpectedEnd.Value,
                    pin, live, request.FromIndex, request.MaxItems, allowance, _readLimits.MaxDecodedRowBytes, request.Cut, cancellation);
                Outcome late = Late(request.Cut, cancellation);
                if (late != Outcome.Done) return SeriesOf(SeriesStatusOf(late), RetainedDataUnavailableReason.None);
                switch (page.Status)
                {
                    case StoredSeriesPageStatus.Found:
                        return new SeriesAnswer(SeriesReadStatus.Read, page.Samples, page.Total, page.Exhausted,
                            RetainedDataUnavailableReason.None);
                    case StoredSeriesPageStatus.Absent:
                        return SeriesOf(SeriesReadStatus.Unavailable, RetainedDataUnavailableReason.ExpectedDataMissing);
                    case StoredSeriesPageStatus.Corrupt:
                        return SeriesOf(SeriesReadStatus.Unavailable, RetainedDataUnavailableReason.DigestMismatch);
                    case StoredSeriesPageStatus.Capacity:
                        return SeriesOf(SeriesReadStatus.Unavailable, RetainedDataUnavailableReason.ReaderCapacity);
                    case StoredSeriesPageStatus.Expired: return SeriesOf(SeriesReadStatus.Expired, RetainedDataUnavailableReason.None);
                    case StoredSeriesPageStatus.Cancelled: return SeriesOf(SeriesReadStatus.Cancelled, RetainedDataUnavailableReason.None);
                    default: return SeriesOf(SeriesReadStatus.Unavailable, RetainedDataUnavailableReason.Storage);
                }
            }
            finally { CloseCensus(basis.Ticket); }
        }
    }
}
