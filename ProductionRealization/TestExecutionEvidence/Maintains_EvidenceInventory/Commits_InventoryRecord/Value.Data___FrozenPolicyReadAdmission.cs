// ◆ An internal memory hold admitted before a cold policy read; it contains no policy facts or effect authority.
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    internal sealed class FrozenPolicyReadAdmission
    {
        internal FrozenPolicyReadAdmission(long token, ExecutionBinding binding) { Token = token; Binding = binding; }
        internal long Token { get; }
        internal ExecutionBinding Binding { get; }
    }
}
