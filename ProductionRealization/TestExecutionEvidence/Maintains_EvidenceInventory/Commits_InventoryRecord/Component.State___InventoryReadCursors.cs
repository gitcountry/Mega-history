// ◆ Cursor leases share the policy/native-read owner allowance until actual close is acknowledged.
namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    internal sealed partial class InventoryReadMemory
    {
        internal bool RetainCursor(InventoryReadAdmission admission, string token, InventoryCursorQuery query,
            InventoryCursorState state, IInventoryRowScan main, IInventoryFrameScan frame = null)
        {
            if (admission == null || string.IsNullOrEmpty(token) || query == null || state == null ||
                main == null && frame == null)
                return false;
            lock (_sync)
            {
                Held held;
                if (_time == null || _lifetime <= System.TimeSpan.Zero ||
                    !_borrowed.TryGetValue(admission.Token, out held) ||
                    !object.ReferenceEquals(held.Operation, admission)) return false;
                held.Operation = null; held.CursorToken = token; held.CursorOperation = query.Operation;
                held.Query = query; held.Cursor = state; held.Main = main; held.Frame = frame;
                held.Active = true; Expire(held);
                return true;
            }
        }

        internal InventoryCursorEntry EnterCursor(string token, InventoryReadOperation operation)
        {
            lock (_sync)
            {
                foreach (System.Collections.Generic.KeyValuePair<long, Held> pair in _borrowed)
                {
                    Held held = pair.Value;
                    if (held.CursorOperation != operation || !string.Equals(token, held.CursorToken)) continue;
                    Expire(held);
                    if (held.Closing) return new InventoryCursorEntry(InventoryCursorEntryStatus.Stale, 0, null, null);
                    if (held.Active) return new InventoryCursorEntry(InventoryCursorEntryStatus.Busy, 0, null, null);
                    held.Active = true;
                    return new InventoryCursorEntry(InventoryCursorEntryStatus.Entered, pair.Key,
                        held.Query, held.Cursor, held.CursorToken);
                }
                return new InventoryCursorEntry(InventoryCursorEntryStatus.Stale, 0, null, null);
            }
        }

        internal IInventoryRowScan CursorMain(long id)
        { lock (_sync) { Held held; return _borrowed.TryGetValue(id, out held) && held.Active ? held.Main : null; } }

        internal IInventoryRowScan CursorProbe(long id)
        { lock (_sync) { Held held; return _borrowed.TryGetValue(id, out held) && held.Active ? held.Probe : null; } }

        internal IInventoryFrameScan CursorFrame(long id)
        { lock (_sync) { Held held; return _borrowed.TryGetValue(id, out held) && held.Active ? held.Frame : null; } }

        internal InventoryHistoryPageState CursorHistory(long id)
        { lock (_sync) { Held held; return _borrowed.TryGetValue(id, out held) && held.Active ? held.History : null; } }

        internal bool ReplaceCursorHistory(long id, InventoryHistoryPageState history)
        {
            lock (_sync)
            {
                Held held;
                if (!_borrowed.TryGetValue(id, out held) || !held.Active) return false;
                long bytes = history == null ? 0 : 256 + InventoryReadMemoryCharge.Text(history.Cursor == null ? null : history.Cursor.Token);
                if (held.Query != null && held.Cursor != null &&
                    bytes > _perRead - InventoryReadMemoryCharge.Rows(held.Query, held.Cursor)) return false;
                held.History = history; return true;
            }
        }

        internal bool ReplaceCursorFrame(long id, IInventoryFrameScan frame)
        {
            lock (_sync)
            {
                Held held;
                if (!_borrowed.TryGetValue(id, out held) || !held.Active) return false;
                held.Frame = frame; return true;
            }
        }

        internal bool ReplaceCursorQuery(long id, InventoryCursorQuery query)
        {
            lock (_sync)
            {
                Held held;
                if (!_borrowed.TryGetValue(id, out held) || !held.Active) return false;
                held.Query = query; return true;
            }
        }

        internal bool ReplaceCursorMain(long id, IInventoryRowScan main)
        {
            lock (_sync)
            {
                Held held;
                if (!_borrowed.TryGetValue(id, out held) || !held.Active) return false;
                held.Main = main; return true;
            }
        }

        internal bool ReplaceCursorProbe(long id, IInventoryRowScan probe)
        {
            lock (_sync)
            {
                Held held;
                if (!_borrowed.TryGetValue(id, out held) || !held.Active) return false;
                held.Probe = probe; return true;
            }
        }

        internal bool UpdateCursor(long id, InventoryCursorState state)
        {
            lock (_sync)
            {
                Held held;
                if (!_borrowed.TryGetValue(id, out held) || !held.Active) return false;
                held.Cursor = state; Expire(held); return !held.Closing;
            }
        }

        internal void LeaveCursor(long id, bool complete)
        {
            lock (_sync)
            {
                Held held;
                if (!_borrowed.TryGetValue(id, out held)) return;
                held.Closing |= complete; Expire(held); held.Active = false;
            }
        }

        internal void ReleaseCursor(string token, InventoryReadOperation operation)
        {
            lock (_sync)
            {
                foreach (System.Collections.Generic.KeyValuePair<long, Held> pair in _borrowed)
                {
                    Held held = pair.Value;
                    if (held.CursorOperation == operation && string.Equals(token, held.CursorToken)) held.Closing = true;
                }
            }
        }

        internal long TakeClosingCursor(bool includeHistory = true)
        {
            lock (_sync)
            {
                foreach (System.Collections.Generic.KeyValuePair<long, Held> pair in _borrowed)
                {
                    Held held = pair.Value;
                    if (held.CursorToken == null) continue;
                    if (!includeHistory && held.History != null && held.History.Cursor != null) continue;
                    Expire(held);
                    if (!held.Closing || held.Active) continue;
                    held.Active = true; return pair.Key;
                }
                return 0;
            }
        }

        internal void AcknowledgeCursorClose(long id)
        {
            lock (_sync)
            {
                Held held;
                if (!_borrowed.TryGetValue(id, out held) || !held.Active || !held.Closing) return;
                held.Main = null; held.Probe = null; held.Frame = null; held.Query = null; held.Cursor = null; held.History = null;
                if (held.Fold != null) { held.Fold.Clear(); held.Fold = null; }
                ReturnPayloadProjection(held);
                _borrowed.Remove(id); _borrowedBytes -= held.Bytes;
            }
        }

        private void Expire(Held held)
        {
            if (held.CursorToken != null && _time != null && _time.GetElapsedTime(held.Created) >= _lifetime)
                held.Closing = true;
        }
    }
}
