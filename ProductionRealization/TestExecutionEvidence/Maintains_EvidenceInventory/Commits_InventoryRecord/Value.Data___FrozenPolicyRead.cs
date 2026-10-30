// ◆ An internal policy borrow whose owner retains its graph charge until the operation returns it.
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    internal sealed class FrozenPolicyRead
    {
        internal FrozenPolicyRead(long token, ExecutionBinding binding, FrozenPolicyResolution policy)
        { Token = token; Binding = binding; Policy = policy; }
        internal long Token { get; }
        internal ExecutionBinding Binding { get; }
        internal FrozenPolicyResolution Policy { get; }
    }
}
