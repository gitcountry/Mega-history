// ◆ A private accounting identity for one acting synchronous inventory read, not a cursor or effect authority.
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    internal sealed class InventoryReadAdmission
    {
        internal InventoryReadAdmission(long token, ExecutionBinding binding) { Token = token; Binding = binding; }
        internal long Token { get; }
        internal ExecutionBinding Binding { get; }
    }
}
