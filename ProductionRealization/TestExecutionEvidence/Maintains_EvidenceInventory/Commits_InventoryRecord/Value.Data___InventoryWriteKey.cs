// ◆ One private exact requested row key; never a public selector or an inventory-sized registry.
namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    internal sealed class InventoryWriteKey
    {
        internal InventoryWriteKey(InventoryLogRowKind kind, string identity, ProducerRef producer = null, ItemUse candidateUse = null)
        { Kind = kind; Identity = identity; Producer = producer; CandidateUse = candidateUse; }
        internal InventoryLogRowKind Kind { get; }
        internal string Identity { get; }
        internal ProducerRef Producer { get; }
        internal ItemUse CandidateUse { get; }
    }
}
