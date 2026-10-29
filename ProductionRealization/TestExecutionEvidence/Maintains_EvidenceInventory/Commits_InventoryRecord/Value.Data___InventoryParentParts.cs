// ◆ Original item/entry prefix and trailer fields, with uses traversed separately in original ordinal order.
namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    // [Constraint] UseCount -1 preserves a missing original array; nonnegative is its original encoded row count,
    //   not qualified matching absence or complete-parent knowledge before every child/trailer/prefix validates.
    internal sealed class InventoryParentPrefix
    {
        internal InventoryParentPrefix(EvidenceReference item, ProducerRef producer, SourceOccurrence occurrence,
            long useCount, ItemUseSummary originalSummary = null)
        { Item = item; Producer = producer; Occurrence = occurrence; UseCount = useCount; OriginalSummary = originalSummary; }
        internal EvidenceReference Item { get; }
        internal ProducerRef Producer { get; }
        internal SourceOccurrence Occurrence { get; }
        internal long UseCount { get; }
        internal ItemUseSummary OriginalSummary { get; }
    }
    internal sealed class InventoryItemEnd
    {
        internal InventoryItemEnd(bool marked, bool deleted) { RetirementMarked = marked; DeletionEstablished = deleted; }
        internal bool RetirementMarked { get; }
        internal bool DeletionEstablished { get; }
    }
    internal sealed class InventoryEntryEnd
    {
        internal InventoryEntryEnd(SealedPayload payload, bool reviewCopy) { Payload = payload; ReviewCopy = reviewCopy; }
        internal SealedPayload Payload { get; }
        internal bool ReviewCopy { get; }
    }
}
