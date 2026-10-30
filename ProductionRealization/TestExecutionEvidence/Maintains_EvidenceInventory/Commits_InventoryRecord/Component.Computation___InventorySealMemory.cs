// ◆ Logical native seal-control overlap; row/fragment and retained source/history facts are charged separately.
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    internal static class InventorySealMemory
    {
        internal static long Control(ExecutionBinding binding)
        {
            long native = InventoryReadMemoryCharge.NativeContext(binding);
            long graph = InventoryReadMemoryCharge.Binding(binding);
            // [Constraint] path/head control charge plus six binding extents for initial codec stream/ToArray overlap;
            //   160 KiB covers the 64 KiB hash/copy block, stage/log FileStream buffers, head encoding/read overlap,
            //   hash objects, fixed source/digest/header fragments and this one temporary's scalar/control carriers.
            return graph > (long.MaxValue - native - 163840) / 6 ? long.MaxValue : native + 6 * graph + 163840;
        }
    }
}
