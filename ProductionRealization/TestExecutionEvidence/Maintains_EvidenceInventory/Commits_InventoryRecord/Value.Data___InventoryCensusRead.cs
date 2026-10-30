// ◆ A complete bounded census and its still-held accounting ticket, or an unestablished read outcome.
namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    internal sealed class InventoryCensusRead
    {
        internal InventoryCensusRead(InventoryCursorRunStatus status, SourceReadIssue issue, long ticket,
            InventoryHead head, InventoryCensus census, long? expectedSeriesEnd, InventoryLogRow row = null,
            long heldBytes = 0)
        { Status = status; Issue = issue; Ticket = ticket; Head = head; Census = census;
            ExpectedSeriesEnd = expectedSeriesEnd; Row = row; HeldBytes = heldBytes; }
        internal InventoryCursorRunStatus Status { get; }
        internal SourceReadIssue Issue { get; }
        internal long Ticket { get; }
        internal InventoryHead Head { get; }
        internal InventoryCensus Census { get; }
        internal long? ExpectedSeriesEnd { get; }
        internal InventoryLogRow Row { get; }
        internal long HeldBytes { get; }
    }
    internal sealed class InventorySeriesBasis
    {
        internal InventorySeriesBasis(InventoryCursorRunStatus status, SourceReadIssue issue, long ticket,
            int samples, SeriesTail current, long? expectedEnd, long heldBytes)
        { Status = status; Issue = issue; Ticket = ticket; Samples = samples; Current = current;
            ExpectedEnd = expectedEnd; HeldBytes = heldBytes; }
        internal InventoryCursorRunStatus Status { get; }
        internal SourceReadIssue Issue { get; }
        internal long Ticket { get; }
        internal int Samples { get; }
        internal SeriesTail Current { get; }
        internal long? ExpectedEnd { get; }
        internal long HeldBytes { get; }
    }
    internal sealed class InventoryPayloadBasis
    {
        internal InventoryPayloadBasis(InventoryCursorRunStatus status, SourceReadIssue issue, long ticket,
            EvidenceReference item, bool deleted, bool knownItems, long heldBytes, InventoryReadAdmission operation = null)
        { Status = status; Issue = issue; Ticket = ticket; Item = item; Deleted = deleted;
            KnownItems = knownItems; HeldBytes = heldBytes; Operation = operation; }
        internal InventoryCursorRunStatus Status { get; }
        internal SourceReadIssue Issue { get; }
        internal long Ticket { get; }
        internal EvidenceReference Item { get; }
        internal bool Deleted { get; }
        internal bool KnownItems { get; }
        internal long HeldBytes { get; }
        internal InventoryReadAdmission Operation { get; }
    }
}
