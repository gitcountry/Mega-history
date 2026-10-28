// ◆ Complete-parent use knowledge, without retaining the item's unbounded use list.
namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory
{
    public enum ItemUseSetStanding { Missing, Present, Unknown }

    // [Constraint] derived from ALL uses of this exact Item at the containing inventory pin or sealed source, never
    //   caller authority. Missing preserves default, Present+Count0 preserves Empty, Unknown is unestablished.
    //   HasAdmittedStill follows the complete set; AllVideoInput is true only for a present nonempty set with every
    //   use known VideoInput. Missing/unknown knowledge is null, never positive retention eligibility. Required is not
    //   a keep predicate; verified output, actual pins and producer retirement still belong to IRetentionRules.
    public sealed class ItemUseSummary
    {
        public ItemUseSummary(EvidenceReference item, ItemUseSetStanding standing, long? count,
            bool? hasAdmittedStill, bool? allVideoInput)
        { Item = item; Standing = standing; Count = count; HasAdmittedStill = hasAdmittedStill;
            AllVideoInput = allVideoInput; }
        public EvidenceReference Item { get; }
        public ItemUseSetStanding Standing { get; }
        public long? Count { get; }
        public bool? HasAdmittedStill { get; }
        public bool? AllVideoInput { get; }
    }
}
