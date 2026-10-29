// ◆ One qualified source and one original row/position; no complete ledgers or inferred source facts.
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;

namespace Mega.TestExecutionReview.Serves_ReviewReads.Reads_ReviewSlices
{
    internal sealed class ReviewTraversal
    {
        internal ReviewTraversal(ReviewSource source, int list, bool events, long ordinal,
            ExecutionReadCursor cursor, ExecutionReadCursor held, bool complete)
        { Source = source; List = list; Events = events; Ordinal = ordinal;
            Cursor = cursor; Held = held; Complete = complete; }
        internal ReviewSource Source { get; }
        internal int List { get; }
        internal bool Events { get; }
        internal long Ordinal { get; }
        internal ExecutionReadCursor Cursor { get; }
        internal ExecutionReadCursor Held { get; }
        internal bool Complete { get; }
    }
    internal sealed class ReviewSource
    {
        internal ReviewSource(ExecutionBinding binding, ReviewHeader header, ExecutionReadPage history, EvidenceReadPage inventory)
        { Binding = binding; Header = header; History = history; Inventory = inventory; }
        internal ExecutionBinding Binding { get; }
        internal ReviewHeader Header { get; }
        internal ExecutionReadPage History { get; }
        internal EvidenceReadPage Inventory { get; }
        internal bool Final { get { return Header != null; } }
    }

    internal sealed class ReviewPosition
    {
        internal ReviewPosition(int list, long revision, int kind, long ordinal)
        { List = list; Revision = revision; Kind = kind; Ordinal = ordinal; }
        internal int List { get; }
        internal long Revision { get; }
        internal int Kind { get; }
        internal long Ordinal { get; }
    }

    internal sealed class ReviewRow
    {
        internal ReviewRow(ReviewPosition position, TimelineEntry timeline, IndexEntry index,
            TriggerFact trigger, SealedJob job, EvidenceGap gap)
        { Position = position; Timeline = timeline; Index = index; Trigger = trigger; Job = job; Gap = gap; }
        internal ReviewPosition Position { get; }
        internal TimelineEntry Timeline { get; }
        internal IndexEntry Index { get; }
        internal TriggerFact Trigger { get; }
        internal SealedJob Job { get; }
        internal EvidenceGap Gap { get; }
    }
}
