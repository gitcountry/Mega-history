// ◆ Complete-parent use facts for one candidate identity, without its unbounded use list.
namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Decides_EvidenceIntake
{
    // [Constraint] qualified at IntakeView.Revision for the exact Parent. MatchedUse is the recorded candidate row
    //   (or established absence); the count and window predicate cover all parent uses, never one returned page.
    // [Constraint] EnumeratedUseCount is established only by a complete unfiltered traversal of the exact parent's
    //   contiguous zero-based original ordinals at this revision; it is that traversal's next ordinal. Null stays
    //   unestablished, never zero. It does not overwrite the original ItemUseSummary's unknown count or flags.
    public sealed class OccurrenceUseFacts
    {
        public OccurrenceUseFacts(EvidenceReference parent, ItemUse matchedUse, long videoInputCount, bool videoWindowRecorded,
            long? enumeratedUseCount)
        { Parent = parent; MatchedUse = matchedUse; VideoInputCount = videoInputCount; VideoWindowRecorded = videoWindowRecorded;
            EnumeratedUseCount = enumeratedUseCount; }
        public EvidenceReference Parent { get; }
        public ItemUse MatchedUse { get; }
        public long VideoInputCount { get; }
        public bool VideoWindowRecorded { get; }
        public long? EnumeratedUseCount { get; }
    }
}
