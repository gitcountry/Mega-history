// ◆ Parsed opaque review position and inert exact-prefix expectations; no retained owner cursor or authority.
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;

namespace Mega.TestExecutionReview.Serves_ReviewReads.Reads_ReviewSlices
{
    internal sealed class ReviewParseResult
    {
        internal ReviewParseResult(bool valid, ReviewResume resume) { Valid = valid; Resume = resume; }
        internal bool Valid { get; }
        internal ReviewResume Resume { get; }
    }
    internal sealed class ReviewResume
    {
        internal ReviewResume(bool final, string source, string filter, ExecutionHistoryPin history,
            InventoryReadPin inventory, ReviewPosition position)
        { Final = final; Source = source; Filter = filter; History = history; Inventory = inventory; Position = position; }
        internal bool Final { get; }
        internal string Source { get; }
        internal string Filter { get; }
        internal ExecutionHistoryPin History { get; }
        internal InventoryReadPin Inventory { get; }
        internal ReviewPosition Position { get; }
    }
}
