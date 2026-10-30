// ◆ Original legacy replacement bases and immutable append ordinals qualify one parent's bounded use facts.
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    internal static class InventoryUseCensusRules
    {
        internal static EvidenceReference Target(InventoryLogRow row)
        {
            return row.Kind == InventoryLogRowKind.Item ? row.Item == null ? null : row.Item.Item :
                row.Kind == InventoryLogRowKind.ItemUse && !row.LegacyUses ? row.Parent : null;
        }
        private static bool Key(EvidenceReference a, EvidenceReference b)
        { return a != null && b != null && string.Equals(a.ItemId, b.ItemId); }
        internal static long Charge(InventoryUseCensus value)
        {
            return value == null ? 0 : 512 + InventoryReadMemoryCharge.Item(value.Parent) +
                (value.Summary == null ? 0 : 96 + InventoryReadMemoryCharge.Item(value.Summary.Item)) +
                InventoryReadMemoryCharge.Use(value.MatchedUse) + InventoryReadMemoryCharge.Use(value.FirstVideoWindowUse);
        }
        internal static InventoryUseCensus Observe(InventoryUseCensus before, EvidenceReference target, InventoryLogRow row,
            ItemUse requested = null)
        {
            if (target == null || row == null) return before;
            if (row.Kind == InventoryLogRowKind.ItemStart && row.ParentPrefix != null && Key(target, row.ParentPrefix.Item))
                return new InventoryUseCensus(row.ParentPrefix.Item, null, row.Revision, row.Index,
                    row.ParentPrefix.UseCount >= 0, row.ParentPrefix.UseCount < 0, false, 0, 0, false, false, false, false,
                    before != null && before.Bad);
            if (row.Kind == InventoryLogRowKind.Item && row.Item != null && Key(target, row.Item.Item))
            {
                bool same = before != null && InventoryCensusRules.SameItem(before.Parent, row.Item.Item);
                return new InventoryUseCensus(row.Item.Item, row.Item.UseSummary, same ? before.BaseRevision : 0,
                    same ? before.BaseIndex : 0, row.LegacyUses ? same && before.LedgerPresent :
                        row.Item.UseSummary == null || row.Item.UseSummary.Standing != ItemUseSetStanding.Missing,
                    same && before.LegacyMissing, true,
                    same ? before.NextOrdinal : 0, same ? before.VideoInputs : 0, same && before.UnknownMember,
                    same && before.AdmittedStill, same && before.Frame, same && before.NonInput,
                    before != null && before.Bad || row.LegacyUses && !same,
                    same ? before.MatchedUse : null, same && before.VideoWindowRecorded,
                    same ? before.FirstVideoWindowUse : null, same && before.AnyRequired);
            }
            if (row.Kind == InventoryLogRowKind.ItemUse && Key(target, row.Parent))
            {
                bool exact = before != null && InventoryCensusRules.SameItem(before.Parent, row.Parent);
                bool legacy = row.LegacyUses;
                bool valid = exact && (!legacy ? before.HeaderSeen && row.Use != null :
                    row.Revision == before.BaseRevision && row.ParentIndex == before.BaseIndex) &&
                    row.Index == before.NextOrdinal && before.NextOrdinal != long.MaxValue;
                if (!valid) return Failed(before, target);
                ItemUse use = row.Use;
                return new InventoryUseCensus(before.Parent, before.Summary, before.BaseRevision, before.BaseIndex,
                    true, before.LegacyMissing, before.HeaderSeen, before.NextOrdinal + 1,
                    before.VideoInputs + (use != null && use.Role == ItemRole.VideoInput ? 1 : 0),
                    before.UnknownMember || use == null, before.AdmittedStill || use != null && use.Role == ItemRole.AdmittedStill,
                    before.Frame || use != null && (use.Role == ItemRole.VideoInput || use.Role == ItemRole.AdmittedStill),
                    before.NonInput || use != null && use.Role != ItemRole.VideoInput, before.Bad,
                    before.MatchedUse ?? (Matches(use, requested) ? use : null),
                    before.VideoWindowRecorded || requested != null && use != null && use.Role == ItemRole.VideoInput &&
                        string.Equals(use.WindowId, requested.WindowId),
                    before.FirstVideoWindowUse ?? (requested != null && use != null && use.Role == ItemRole.VideoInput &&
                        string.Equals(use.WindowId, requested.WindowId) ? use : null),
                    before.AnyRequired || use != null && use.Requirement == EvidenceRequirement.Required);
            }
            if (row.Kind == InventoryLogRowKind.FrameEnd && before != null && before.HeaderSeen && !Consistent(before))
                return Failed(before, target);
            return before;
        }
        private static InventoryUseCensus Failed(InventoryUseCensus before, EvidenceReference target)
        {
            return before == null ? new InventoryUseCensus(target, null, 0, 0, false, false, false,
                0, 0, false, false, false, false, true) :
                new InventoryUseCensus(before.Parent, before.Summary, before.BaseRevision, before.BaseIndex,
                    before.LedgerPresent, before.LegacyMissing, before.HeaderSeen, before.NextOrdinal, before.VideoInputs,
                    before.UnknownMember, before.AdmittedStill, before.Frame, before.NonInput, true,
                    before.MatchedUse, before.VideoWindowRecorded, before.FirstVideoWindowUse, before.AnyRequired);
        }
        private static bool Matches(ItemUse use, ItemUse requested)
        {
            if (use == null || requested == null || use.Role != requested.Role || use.TriggerClass != requested.TriggerClass ||
                !string.Equals(use.WindowId, string.IsNullOrEmpty(requested.WindowId) ? "" : requested.WindowId)) return false;
            return InventoryCensusRules.SameCommand(use.Command, requested.Command);
        }
        internal static bool Consistent(InventoryUseCensus value)
        {
            if (value == null || value.Bad || !value.HeaderSeen) return false;
            ItemUseSummary summary = value.Summary;
            if (summary == null) return true;
            if (!InventoryCensusRules.SameItem(summary.Item, value.Parent) ||
                summary.Count.HasValue && summary.Count.Value != value.NextOrdinal) return false;
            if (summary.Standing == ItemUseSetStanding.Missing)
                return !value.LedgerPresent && value.NextOrdinal == 0 && !summary.Count.HasValue &&
                    !summary.HasAdmittedStill.HasValue && !summary.AllVideoInput.HasValue;
            if (value.LegacyMissing && value.LedgerPresent && summary.Standing != ItemUseSetStanding.Unknown) return false;
            bool allInput = value.NextOrdinal > 0 && !value.NonInput && !value.UnknownMember;
            if (summary.HasAdmittedStill == false && value.AdmittedStill ||
                summary.HasAdmittedStill == true && !value.AdmittedStill && !value.UnknownMember ||
                summary.AllVideoInput == true && (value.NonInput || value.NextOrdinal == 0) ||
                summary.AllVideoInput == false && allInput) return false;
            return summary.Standing == ItemUseSetStanding.Present || summary.Standing == ItemUseSetStanding.Unknown;
        }
        internal static bool Includes(InventoryUseCensus basis, InventoryLogRow row)
        {
            return basis != null && row.Kind == InventoryLogRowKind.ItemUse &&
                InventoryCensusRules.SameItem(basis.Parent, row.Parent) &&
                (row.LegacyUses ? row.Revision == basis.BaseRevision && row.ParentIndex == basis.BaseIndex :
                    row.Revision > basis.BaseRevision);
        }
        internal static InventoryLogRow Qualified(InventoryLogRow row, InventoryUseCensus facts)
        {
            return new InventoryLogRow(row.Revision, row.Index, row.Item,
                facts.LedgerPresent ? facts.NextOrdinal : (long?)null, facts.LedgerPresent && !facts.UnknownMember,
                row.RetainedBytes + Charge(facts) + 512,
                facts.Frame ? true : facts.UnknownMember || facts.LegacyMissing ? (bool?)null : false,
                facts.NextOrdinal, row.LegacyUses, facts);
        }
    }
}
