// ◆ One seal operation's authenticated inventory/history headers and finite census, never ledger storage.
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    internal sealed class InventorySealBasis
    {
        internal InventorySealBasis(SealRequest request, InventoryCensusRead inventory, SealedExecution execution,
            long heldBytes, long commandRows, long lifecycleRows)
        { Request = request; Inventory = inventory; Execution = execution; HeldBytes = heldBytes;
            CommandRows = commandRows; LifecycleRows = lifecycleRows; }
        internal SealRequest Request { get; }
        internal ExecutionBinding Binding { get { return Request.Grant.Binding; } }
        internal InventoryCensusRead Inventory { get; }
        internal SealedExecution Execution { get; }
        internal long HeldBytes { get; }
        internal long CommandRows { get; }
        internal long LifecycleRows { get; }
    }
}
