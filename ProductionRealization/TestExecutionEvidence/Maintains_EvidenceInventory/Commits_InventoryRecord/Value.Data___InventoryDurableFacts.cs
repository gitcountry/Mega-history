// ◆ The original bounded durable qualification and resource-tail facts, independent of any whole-record container.
namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    // [Constraint] accepted series end, batch count, last chain digest and the revision that committed it.
    internal sealed class SeriesTail
    {
        internal SeriesTail(long end, long batches, string digest, long revision)
        { End = end; Batches = batches; Digest = digest; Revision = revision; }
        internal long End { get; }
        internal long Batches { get; }
        internal string Digest { get; }
        internal long Revision { get; }
    }

    // [Constraint] exact qualification identity originally returned for an accepted item; never re-derived.
    internal sealed class ItemQualification
    {
        internal ItemQualification(string itemId, CandidateKind kind, string ruleId)
        { ItemId = itemId; Kind = kind; RuleId = ruleId; }
        internal string ItemId { get; }
        internal CandidateKind Kind { get; }
        internal string RuleId { get; }
    }
}
