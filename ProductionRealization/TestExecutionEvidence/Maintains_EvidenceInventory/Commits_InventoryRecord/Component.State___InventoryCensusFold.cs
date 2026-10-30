// ◆ A census may trade its repeated native passes for one admitted identity fold within its original read lease.
namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    internal sealed partial class InventoryReadMemory
    {
        internal bool BeginCensusFold(long id)
        {
            lock (_sync)
            {
                Held held;
                if (!_borrowed.TryGetValue(id, out held) || !held.Active || held.Fold != null) return false;
                held.Fold = new CensusFold(); return true;
            }
        }
        internal long CensusFoldBytes(long id)
        { lock (_sync) { Held h; return _borrowed.TryGetValue(id, out h) && h.Fold != null ? h.Fold.Bytes : 0; } }
        internal bool CensusFoldBad(long id)
        { lock (_sync) { Held h; return _borrowed.TryGetValue(id, out h) && h.Fold != null && h.Fold.Bad; } }
        internal bool ObserveCensusFold(long id, InventoryLogRow row, ItemUse requested, long other, out bool bad)
        {
            lock (_sync)
            {
                Held h; bad = false;
                if (!_borrowed.TryGetValue(id, out h) || !h.Active || h.Fold == null) return false;
                if (h.Fold.Bad) { bad = true; return true; }
                bool admitted = h.Fold.Observe(row, requested, other, _perRead); bad = h.Fold.Bad; return admitted;
            }
        }
        internal void StartCensusFoldRows(long id)
        { lock (_sync) { Held h; if (_borrowed.TryGetValue(id, out h) && h.Fold != null) h.Fold.StartRows(); } }
        internal InventoryLogRow NextCensusFoldRow(long id)
        { lock (_sync) { Held h; return _borrowed.TryGetValue(id, out h) && h.Fold != null ? h.Fold.NextRow() : null; } }
        internal InventoryUseCensus CensusFoldFacts(long id, InventoryLogRow row)
        { lock (_sync) { Held h; return _borrowed.TryGetValue(id, out h) && h.Fold != null ? h.Fold.Facts(row) : null; } }
        internal void ClearCensusFold(long id)
        { lock (_sync) { Held h; if (_borrowed.TryGetValue(id, out h) && h.Fold != null) { h.Fold.Clear(); h.Fold = null; } } }

        // [Constraint] a table may survive Scanning returns only within its original read lease; it never certifies
        //   a later head. Linked cells avoid a growing backing array and its uncharged old/new overlap. Every
        //   cell/graph is admitted before retention; shortage chooses the original constant-state rescan, never a
        //   smaller ledger or a changed source fact.
        private sealed partial class CensusFold
        {
            private sealed class Identity
            {
                internal InventoryLogRow Row;
                internal Identity Next;
                internal Identity(InventoryLogRow row) { Row = row; }
            }
            private sealed class Uses
            {
                internal EvidenceReference Target;
                internal InventoryUseCensus Facts;
                internal Uses Next;
                internal Uses(EvidenceReference target) { Target = target; }
            }
            private Identity _first;
            private Identity _last;
            private Identity _reading;
            private Uses _uses;
            internal long Bytes { get; private set; } = 512;
            internal bool Bad { get; private set; }

            private static long SealPlus(long a, long b)
            { return a < 0 || b < 0 || a > long.MaxValue - b ? long.MaxValue : a + b; }

            internal void StartRows() { _reading = _first; }
            internal InventoryLogRow NextRow()
            {
                if (_reading == null) return null;
                InventoryLogRow row = _reading.Row; _reading = _reading.Next; return row;
            }

            private bool Fits(long extra, long other, long limit)
            { return extra >= 0 && other >= 0 && Bytes <= limit && other <= limit - Bytes && extra <= limit - Bytes - other; }

            internal bool Observe(InventoryLogRow row, ItemUse requested, long other, long limit)
            {
                EvidenceReference parent = row.Kind == InventoryLogRowKind.ItemStart ?
                    row.ParentPrefix == null ? null : row.ParentPrefix.Item :
                    row.Kind == InventoryLogRowKind.Item ? row.Item == null ? null : row.Item.Item :
                    row.Kind == InventoryLogRowKind.ItemUse ? row.Parent : null;
                // [Constraint] keyless item semantics stay with the original rescan, which intentionally cannot
                //   establish all replacement identities. A bounded fast route is optional, never a new admissible-data
                //   rule.
                if (parent != null && string.IsNullOrEmpty(parent.ItemId)) return false;
                if (parent != null)
                {
                    Uses group = _uses;
                    while (group != null && !string.Equals(group.Target.ItemId, parent.ItemId)) group = group.Next;
                    if (group == null)
                    {
                        long added = SealPlus(256, InventoryReadMemoryCharge.Item(parent));
                        if (!Fits(added, other, limit)) return false;
                        group = new Uses(parent) { Next = _uses }; _uses = group; Bytes += added;
                    }
                    if (!ObserveUses(group, row, requested, other, limit)) return false;
                    if (Bad) return true;
                }
                else if (row.Kind == InventoryLogRowKind.FrameEnd)
                {
                    for (Uses group = _uses; group != null; group = group.Next)
                    {
                        if (!ObserveUses(group, row, requested, other, limit)) return false;
                        if (Bad) return true;
                    }
                }
                if (!InventoryCensusRules.IdentityRow(row)) return true;
                Identity found = InventoryCensusRules.NeedsProbe(row) ? _first : null;
                while (found != null && !InventoryCensusRules.SameKey(found.Row, row)) found = found.Next;
                if (found != null)
                {
                    if (InventoryCensusRules.IsAppendIdentity(row)) { Bad = true; return true; }
                    // [Constraint] the old latest row and the newly decoded row overlap until this assignment.
                    if (!Fits(row.RetainedBytes, other, limit)) return false;
                    Bytes = Bytes - found.Row.RetainedBytes + row.RetainedBytes; found.Row = row;
                    return true;
                }
                long rowBytes = row.Kind == InventoryLogRowKind.ItemUse ?
                    SealPlus(InventoryLogRow.EnvelopeBytes, InventoryReadMemoryCharge.Item(row.Parent)) : row.RetainedBytes;
                long cell = SealPlus(256, rowBytes);
                if (!Fits(cell, other, limit)) return false;
                // [Constraint] child values are reduced to the existing bounded facts above. Only the immutable append
                //   identity is needed to detect a repeated old ordinal after a legacy replacement reset; no Uses list
                //   is kept.
                if (row.Kind == InventoryLogRowKind.ItemUse)
                    row = new InventoryLogRow(false, row.Revision, row.ParentIndex, row.Index, row.Parent, null,
                        rowBytes, false);
                var next = new Identity(row);
                if (_last == null) _first = next; else _last.Next = next;
                _last = next; Bytes += cell;
                return true;
            }

            private bool ObserveUses(Uses group, InventoryLogRow row, ItemUse requested, long other, long limit)
            {
                long old = InventoryUseCensusRules.Charge(group.Facts);
                // [Constraint] Observe allocates a fixed census carrier and can retain references from this row, plus
                //   the prior match/first-window witnesses. Charge both old and conservative new graphs before calling
                //   it.
                long next = SealPlus(2048, SealPlus(old, SealPlus(row.RetainedBytes, row.RetainedBytes)));
                if (!Fits(next, other, limit)) return false;
                InventoryUseCensus facts = InventoryUseCensusRules.Observe(group.Facts, group.Target, row, requested);
                long actual = InventoryUseCensusRules.Charge(facts);
                if (actual > next) return false;
                group.Facts = facts; Bytes = Bytes - old + actual;
                Bad |= facts != null && facts.Bad;
                return true;
            }

            internal InventoryUseCensus Facts(InventoryLogRow row)
            {
                EvidenceReference parent = InventoryUseCensusRules.Target(row);
                if (parent == null) return null;
                for (Uses group = _uses; group != null; group = group.Next)
                    if (string.Equals(group.Target.ItemId, parent.ItemId)) return group.Facts;
                return null;
            }

            internal void Clear()
            {
                while (_first != null)
                { Identity next = _first.Next; _first.Row = null; _first.Next = null; _first = next; }
                _last = null; _reading = null;
                while (_uses != null)
                { Uses next = _uses.Next; _uses.Target = null; _uses.Facts = null; _uses.Next = null; _uses = next; }
                Bytes = 512;
            }
        }
    }
}
