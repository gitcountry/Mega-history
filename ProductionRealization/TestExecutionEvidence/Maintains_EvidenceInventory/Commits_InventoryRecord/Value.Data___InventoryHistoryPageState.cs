// ◆ One exact-source ER continuation and its actual ordinal/progress; no selected fact or whole history is cached.
using Mega.TestExecution.Maintains_ExecutionRecord;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    internal sealed class InventoryHistoryPageState
    {
        internal InventoryHistoryPageState(ExecutionReadCursor cursor, long ordinal, bool complete,
            long passes = -1, long offset = -1)
        { Cursor = cursor; Ordinal = ordinal; Complete = complete; Passes = passes; Offset = offset; }
        internal ExecutionReadCursor Cursor { get; }
        internal long Ordinal { get; }
        internal bool Complete { get; }
        internal long Passes { get; }
        internal long Offset { get; }
    }
}
