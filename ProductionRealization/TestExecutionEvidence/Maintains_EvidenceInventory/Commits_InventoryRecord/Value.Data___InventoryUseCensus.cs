// ◆ Complete physical ordinal progress for one exact current parent, independent of its original semantic summary.
namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    internal sealed class InventoryUseCensus
    {
        internal InventoryUseCensus(EvidenceReference parent, ItemUseSummary summary, long baseRevision,
            long baseIndex, bool ledgerPresent, bool legacyMissing, bool headerSeen, long nextOrdinal,
            long videoInputs, bool unknownMember, bool admittedStill, bool frame, bool nonInput, bool bad,
            ItemUse matchedUse = null, bool videoWindowRecorded = false, ItemUse firstVideoWindowUse = null,
            bool anyRequired = false)
        { Parent = parent; Summary = summary; BaseRevision = baseRevision; BaseIndex = baseIndex;
            LedgerPresent = ledgerPresent; LegacyMissing = legacyMissing; HeaderSeen = headerSeen;
            NextOrdinal = nextOrdinal; VideoInputs = videoInputs; UnknownMember = unknownMember;
            AdmittedStill = admittedStill; Frame = frame; NonInput = nonInput; Bad = bad;
            MatchedUse = matchedUse; VideoWindowRecorded = videoWindowRecorded;
            FirstVideoWindowUse = firstVideoWindowUse; AnyRequired = anyRequired; }
        internal EvidenceReference Parent { get; }
        internal ItemUseSummary Summary { get; }
        internal long BaseRevision { get; }
        internal long BaseIndex { get; }
        internal bool LedgerPresent { get; }
        internal bool LegacyMissing { get; }
        internal bool HeaderSeen { get; }
        internal long NextOrdinal { get; }
        internal long VideoInputs { get; }
        internal bool UnknownMember { get; }
        internal bool AdmittedStill { get; }
        internal bool Frame { get; }
        internal bool NonInput { get; }
        internal bool Bad { get; }
        internal ItemUse MatchedUse { get; }
        internal bool VideoWindowRecorded { get; }
        internal ItemUse FirstVideoWindowUse { get; }
        internal bool AnyRequired { get; }
    }
}
