// ◆ Configured per-unit read reservation and matching source-transfer ceilings; no stored fact or authority.
namespace Mega.TestExecutionReview.Serves_ReviewReads
{
    // [Constraint] positive owner configuration, supplied at composition rather than by a review request. Each unit
    //   has its own concurrent-call quota and retained-byte reservation; no shared gate or writer exclusion. The
    //   source ceilings are the ACTUAL configured maximum returned graphs, not encoded page lengths or a claim of
    //   measured CLR cost. The receiving unit charges every page/header it keeps after the source call returns.
    //   Method exit releases its reservation, not immutable values already transferred to the caller. Producer
    //   accounting, the summed profile and healthy large-row/concurrent progress need proof before adoption.
    public sealed class ReviewReadLimits
    {
        public ReviewReadLimits(int maxConcurrentReads, long maxRetainedBytesPerRead, int maxPageItems,
            long maxPagePayloadBytes, long sourceQuantumBytes, int sourceQuantumRevisions,
            long historyTransferBytes, long inventoryTransferBytes, long publicationTransferBytes,
            long catalogTransferBytes, long readinessTransferBytes)
        {
            MaxConcurrentReads = maxConcurrentReads; MaxRetainedBytesPerRead = maxRetainedBytesPerRead;
            MaxPageItems = maxPageItems; MaxPagePayloadBytes = maxPagePayloadBytes;
            SourceQuantumBytes = sourceQuantumBytes; SourceQuantumRevisions = sourceQuantumRevisions;
            HistoryTransferBytes = historyTransferBytes; InventoryTransferBytes = inventoryTransferBytes;
            PublicationTransferBytes = publicationTransferBytes;
            CatalogTransferBytes = catalogTransferBytes; ReadinessTransferBytes = readinessTransferBytes;
        }
        public int MaxConcurrentReads { get; }
        public long MaxRetainedBytesPerRead { get; }
        public int MaxPageItems { get; }
        public long MaxPagePayloadBytes { get; }
        public long SourceQuantumBytes { get; }
        public int SourceQuantumRevisions { get; }
        public long HistoryTransferBytes { get; }
        public long InventoryTransferBytes { get; }
        public long PublicationTransferBytes { get; }
        public long CatalogTransferBytes { get; }
        public long ReadinessTransferBytes { get; }
    }
}
