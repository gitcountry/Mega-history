// ◆ The original immutable selection and limits bound to one issued inventory read token.
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    internal sealed class InventoryCursorQuery
    {
        internal InventoryCursorQuery(InventoryReadOperation operation, ExecutionBinding binding,
            InventoryHead head, InventoryReadExpectation expected, EvidenceReadSelection selection,
            SealedSourceReference source, SealedSourceList list, EvidenceReference parent, string digest,
            long fromIndex, SourceReadPageBudget pageBudget, SampleSeriesReference expectedSeries = null,
            ProducerRef exactProducer = null, bool retainEmpty = false, InventoryWriteKey writeKey = null)
        { Operation = operation; Binding = binding; Head = head; Expected = expected; Selection = selection;
            Source = source; List = list; Parent = parent; Digest = digest; FromIndex = fromIndex;
            PageBudget = pageBudget; ExpectedSeries = expectedSeries; ExactProducer = exactProducer;
            RetainEmpty = retainEmpty; WriteKey = writeKey; }
        internal InventoryReadOperation Operation { get; }
        internal ExecutionBinding Binding { get; }
        internal InventoryHead Head { get; }
        internal InventoryReadExpectation Expected { get; }
        internal EvidenceReadSelection Selection { get; }
        internal SealedSourceReference Source { get; }
        internal SealedSourceList List { get; }
        internal EvidenceReference Parent { get; }
        internal string Digest { get; }
        internal long FromIndex { get; }
        internal SourceReadPageBudget PageBudget { get; }
        internal SampleSeriesReference ExpectedSeries { get; }
        internal ProducerRef ExactProducer { get; }
        internal bool RetainEmpty { get; }
        internal InventoryWriteKey WriteKey { get; }
    }
    internal enum InventoryCursorEntryStatus { Entered, Stale, Busy }
    internal sealed class InventoryCursorEntry
    {
        internal InventoryCursorEntry(InventoryCursorEntryStatus status, long id,
            InventoryCursorQuery query, InventoryCursorState state, string token = null)
        { Status = status; Id = id; Query = query; State = state; Token = token; }
        internal InventoryCursorEntryStatus Status { get; }
        internal long Id { get; }
        internal InventoryCursorQuery Query { get; }
        internal InventoryCursorState State { get; }
        internal string Token { get; }
    }
}
