//◆ One shared optional prefix fold and the original bounded rescan fallback, including source and child-use pages.

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    internal sealed partial class InventoryCommitter
    {
        //◆ this optional state belongs to the original read lease. Capacity reverts to the original
        //◆  first-pass candidate/probes; a public input offset never moves backwards without completing its pass.
        private void BeginCursorFold(long id, InventoryCursorQuery query, InventoryCursorState state)
        {
            if (state.Phase != InventoryCursorPhase.Reading || state.MainOrdinal != 0 || state.InputOffset != 0) return;
            long held = SealPlus(InventoryReadMemoryCharge.Rows(query, state),
                SealPlus(InventoryReadMemoryCharge.History(_terms.CursorHistory(id)), 512));
            long native = InventoryReadMemoryCharge.NativeContext(query.Binding) + 32 + 4096;
            if (held > _readLimits.MaxStateBytesPerRead || native > _readLimits.MaxStateBytesPerRead - held) return;
            _terms.BeginCensusFold(id);
        }
        //◆ The read cursor reports a broken fold law as Unavailable with SourceReadIssue.Corrupt, as does its rescan.
        private InventoryCursorRun FinishFold(long id, InventoryCursorQuery query, InventoryCursorState state, long otherHeld)
        {
            if (state.CompletedPasses == long.MaxValue)
                return CursorEnd(InventoryCursorRunStatus.Unavailable, SourceReadIssue.Corrupt, state);
            long passes = state.CompletedPasses + 1;
            state = new InventoryCursorState(InventoryCursorPhase.Reading, 0, 0, passes, state.InputOffset,
                null, null, true, 0, state.Census, state.SelectedRows, state.PageStart, state.Page, state.PageBytes,
                state.More, state.NextIndex, state.SelectedParent, state.QualifiedSeriesEnd);
            _terms.StartCensusFoldRows(id); InventoryLogRow logical;
            while ((logical = _terms.NextCensusFoldRow(id)) != null)
            {
                if (InventoryCensusRules.NeedsProbe(logical) && InventoryUseCensusRules.Target(logical) != null)
                {
                    InventoryUseCensus facts = _terms.CensusFoldFacts(id, logical);
                    if (!InventoryUseCensusRules.Consistent(facts))
                        return CursorEnd(InventoryCursorRunStatus.Unavailable, SourceReadIssue.Corrupt, state);
                    if (logical.Kind == InventoryLogRowKind.Item)
                    {
                        long added = SealPlus(InventoryUseCensusRules.Charge(facts), 512);
                        if (added > _readLimits.MaxDecodedRowBytes || logical.RetainedBytes > _readLimits.MaxDecodedRowBytes - added)
                            return CursorEnd(InventoryCursorRunStatus.Unavailable, SourceReadIssue.ReaderCapacity, state);
                        long held = SealPlus(InventoryReadMemoryCharge.Rows(query, state),
                            SealPlus(_terms.CensusFoldBytes(id), otherHeld));
                        if (held > _readLimits.MaxStateBytesPerRead ||
                            added > _readLimits.MaxStateBytesPerRead - held ||
                            logical.RetainedBytes > _readLimits.MaxStateBytesPerRead - held - added)
                            return CursorEnd(InventoryCursorRunStatus.Unavailable, SourceReadIssue.ReaderCapacity, state);
                        logical = InventoryUseCensusRules.Qualified(logical, facts);
                    }
                }
                InventoryCensus census = InventoryCensusRules.ObserveLogical(state.Census, logical);
                if (census == null) return CursorEnd(InventoryCursorRunStatus.Unavailable, SourceReadIssue.Corrupt, state);
                InventoryLogRow parent = state.SelectedParent;
                if (query.Operation == InventoryReadOperation.Evidence && query.Selection.Kind == EvidenceReadKind.ItemUsesPage &&
                    logical.Kind == InventoryLogRowKind.Item && InventoryCensusRules.SameItem(query.Selection.Item, logical.Item.Item))
                    parent = logical;
                state = new InventoryCursorState(InventoryCursorPhase.Reading, 0, 0, passes, state.InputOffset,
                    null, null, true, 0, census, state.SelectedRows, state.PageStart, state.Page, state.PageBytes,
                    state.More, state.NextIndex, parent, state.QualifiedSeriesEnd);
                if (SelectedLogicalKind(query, logical))
                {
                    InventoryCursorRun captured = CaptureCursorRow(query, state, logical,
                        SealPlus(_terms.CensusFoldBytes(id), otherHeld), SelectedLogicalRow(query, logical));
                    if (captured.Status != InventoryCursorRunStatus.Scanning) return captured;
                    state = captured.State;
                }
            }
            bool uses = query.Operation == InventoryReadOperation.Evidence && query.Selection.Kind == EvidenceReadKind.ItemUsesPage ||
                query.Operation == InventoryReadOperation.Source && query.List == SealedSourceList.ItemUses;
            InventoryCursorPhase phase = uses && state.SelectedParent != null && state.SelectedParent.EnumeratedUseCount.HasValue ?
                InventoryCursorPhase.Uses : InventoryCursorPhase.Complete;
            return CursorEnd(phase == InventoryCursorPhase.Complete ? InventoryCursorRunStatus.Complete : InventoryCursorRunStatus.Scanning,
                SourceReadIssue.None, new InventoryCursorState(phase, 0, 0, passes,
                    phase == InventoryCursorPhase.Complete ? state.InputOffset : 0, null, null, true, 0,
                    state.Census, state.SelectedRows, state.PageStart, state.Page, state.PageBytes, state.More,
                    state.NextIndex, state.SelectedParent, state.QualifiedSeriesEnd));
        }
    }
}
