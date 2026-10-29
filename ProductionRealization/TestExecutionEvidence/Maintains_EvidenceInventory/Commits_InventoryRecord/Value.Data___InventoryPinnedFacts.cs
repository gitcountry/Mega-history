// ◆ One immutable parent-use append and the original pre-handoff basis, without copied child/work ledgers.
namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    internal sealed class InventoryUseAppend
    {
        internal InventoryUseAppend(EvidenceReference parent, long ordinal, ItemUse use)
        { Parent = parent; Ordinal = ordinal; Use = use; }
        internal EvidenceReference Parent { get; }
        internal long Ordinal { get; }
        internal ItemUse Use { get; }
    }
    internal sealed class InventoryHandoffBasis
    {
        internal InventoryHandoffBasis(Handoff handoff, InventoryHead before, bool temporaryFramesRemoved)
        { Handoff = handoff; Before = before; TemporaryFramesRemoved = temporaryFramesRemoved; }
        internal Handoff Handoff { get; }
        internal InventoryHead Before { get; }
        internal bool TemporaryFramesRemoved { get; }
    }
}
