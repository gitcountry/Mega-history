// ◆ One requested original batch identity and its last exact match, established only after the complete pinned series.
namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    internal sealed class SeriesBatchQuery
    {
        internal SeriesBatchQuery(ProducerRef producer, long sequence) { Producer = producer; Sequence = sequence; }
        internal ProducerRef Producer { get; }
        internal long Sequence { get; }
    }
    internal sealed class SeriesBatchMatch
    {
        internal SeriesBatchMatch(int count, string bodyDigest) { Count = count; BodyDigest = bodyDigest; }
        internal int Count { get; }
        internal string BodyDigest { get; }
    }
}
