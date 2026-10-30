// ◆ A bounded positive payload-fact projection transfers between idle custody and full acting read reservations.
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    internal sealed partial class InventoryReadMemory
    {
        private PayloadProjection _payload;
        private long _idlePayloadBytes;

        // [Constraint] only a completed whole-prefix semantic census creates this projection. Every use still
        //   verifies the actual complete bytes at its exact binding/head. It holds no payload bytes, availability,
        //   source/header/use ledgers, or permission. Hits never renew Created. Each active borrower charges the
        //   entire graph inside its full reservation; idle custody is charged separately against the same total.
        private sealed class PayloadProjection
        {
            internal ExecutionBinding Binding;
            internal InventoryHead Head;
            internal PayloadItem First;
            internal long Bytes, Created;
            internal int Borrowers;
            internal bool KnownItems;
        }
        private sealed class PayloadItem
        {
            internal EvidenceReference Item;
            internal bool Deleted;
            internal PayloadItem Next;
            internal PayloadItem(EvidenceReference item, bool deleted, PayloadItem next)
            { Item = item; Deleted = deleted; Next = next; }
        }
        private bool ProjectionExpired(PayloadProjection value)
        { return _time == null || _time.GetElapsedTime(value.Created) >= _lifetime; }

        private void ForgetPayloadProjection()
        {
            // [Constraint] other active aliases keep their immutable graph and their own full charge until actual
            //   return.
            _payload = null; _idlePayloadBytes = 0;
        }
        private void ReturnPayloadProjection(Held held)
        {
            PayloadProjection value = held.Payload; held.Payload = null;
            if (value == null) return;
            value.Borrowers--;
            if (!object.ReferenceEquals(value, _payload) || value.Borrowers != 0) return;
            long remaining = _capacity - _infrastructure - (_borrowedBytes - held.Bytes) - _memoBytes;
            if (ProjectionExpired(value) || value.Bytes > remaining) ForgetPayloadProjection();
            else _idlePayloadBytes = value.Bytes;
        }
        internal bool PayloadProjectionHead(InventoryReadAdmission admission, out InventoryHead head, out long bytes)
        {
            lock (_sync)
            {
                Held held; head = null; bytes = 0;
                if (admission == null || !_borrowed.TryGetValue(admission.Token, out held) ||
                    !object.ReferenceEquals(admission, held.Operation) || held.Payload == null) return false;
                if (ProjectionExpired(held.Payload)) { DropPayloadProjectionCore(held); return false; }
                head = held.Payload.Head; bytes = held.Payload.Bytes; return true;
            }
        }
        // [Constraint] the caller has just completed a fresh actual FrameScan at this same head; no selected
        //   fact may be obtained from this method before that verification. No table reference escapes to basis.
        internal bool SelectPayloadProjection(InventoryReadAdmission admission, EvidenceReference requested,
            out EvidenceReference item, out bool deleted, out bool knownItems)
        {
            lock (_sync)
            {
                Held held; item = null; deleted = false; knownItems = false;
                if (admission == null || !_borrowed.TryGetValue(admission.Token, out held) ||
                    !object.ReferenceEquals(admission, held.Operation) || held.Payload == null ||
                    ProjectionExpired(held.Payload)) return false;
                knownItems = held.Payload.KnownItems;
                for (PayloadItem at = held.Payload.First; at != null; at = at.Next)
                    if (InventoryCensusRules.SameItem(requested, at.Item))
                    { item = at.Item; deleted = at.Deleted; break; }
                return true;
            }
        }
        internal long PayloadProjectionBytes(long id)
        { lock (_sync) { Held h; return _borrowed.TryGetValue(id, out h) && h.Payload != null ? h.Payload.Bytes : 0; } }

        internal void DropPayloadProjection(long id)
        { lock (_sync) { Held h; if (_borrowed.TryGetValue(id, out h)) DropPayloadProjectionCore(h); } }
        private void DropPayloadProjectionCore(Held held)
        {
            PayloadProjection value = held.Payload; held.Payload = null;
            if (value == null) return;
            if (object.ReferenceEquals(value, _payload)) ForgetPayloadProjection();
            value.Borrowers--;
        }
        internal void RequestPayloadProjection(long id)
        { lock (_sync) { Held h; if (_borrowed.TryGetValue(id, out h) && h.Active) h.WantsPayloadProjection = true; } }

        internal void CompletePayloadProjection(long id, InventoryCursorQuery query, InventoryCursorState state, long other)
        {
            lock (_sync)
            {
                Held held;
                if (!_borrowed.TryGetValue(id, out held) || !held.Active || !held.WantsPayloadProjection ||
                    held.Fold == null || held.Fold.Bad || state.Phase != InventoryCursorPhase.Complete ||
                    state.Census.Revision != query.Head.Revision ||
                    _time == null || _time.GetElapsedTime(held.Created) >= _lifetime) return;
                long bytes = held.Fold.PayloadBytes(query.Binding, query.Head);
                long already = InventoryReadMemoryCharge.Rows(query, state);
                if (already < 0 || other < 0 || already > _perRead || held.Fold.Bytes > _perRead - already) return;
                already += held.Fold.Bytes;
                if (other > _perRead - already) return;
                already += other;
                if (2048 > _perRead - already) return;
                already += 2048;
                if (bytes < 0 || bytes > _perRead - already) return;
                // [Constraint] this whole-graph precharge precedes every projection/cell allocation and overlaps the
                //   complete old fold/header/query/page. Failure to fit leaves the healthy uncached path available.
                PayloadProjection value = held.Fold.Payload(query.Binding, query.Head,
                    state.Census.Items.HasValue, held.Created, bytes);
                ForgetPayloadProjection();
                value.Borrowers = 1; held.Payload = value; _payload = value;
            }
        }

        private sealed partial class CensusFold
        {
            internal long PayloadBytes(ExecutionBinding binding, InventoryHead head)
            {
                long bytes = SealPlus(512 + InventoryReadMemoryCharge.Binding(binding),
                    64 + InventoryReadMemoryCharge.Text(head.TailDigest));
                for (Identity at = _first; at != null; at = at.Next)
                    if (at.Row.Kind == InventoryLogRowKind.Item)
                        bytes = SealPlus(bytes, 128 + InventoryReadMemoryCharge.Item(at.Row.Item.Item));
                return bytes;
            }
            internal PayloadProjection Payload(ExecutionBinding binding, InventoryHead head, bool known, long created, long bytes)
            {
                var value = new PayloadProjection { Binding = binding, Head = head, KnownItems = known,
                    Created = created, Bytes = bytes };
                for (Identity at = _first; at != null; at = at.Next)
                    if (at.Row.Kind == InventoryLogRowKind.Item)
                        value.First = new PayloadItem(at.Row.Item.Item, at.Row.Item.DeletionEstablished, value.First);
                return value;
            }
        }
    }
}
