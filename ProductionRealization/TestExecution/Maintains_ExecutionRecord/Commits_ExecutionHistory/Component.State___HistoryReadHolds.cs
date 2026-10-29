// ◆ Finite data-only reader admission, exact cursor binding and original nonrenewed leases; no activity or handles.
using System;
using System.Collections.Generic;

namespace Mega.TestExecution.Maintains_ExecutionRecord.Commits_ExecutionHistory
{
    internal sealed class HistoryReadHolds
    {
        private readonly object _sync = new object();
        private readonly Dictionary<string, Entry> _entries = new Dictionary<string, Entry>();
        private readonly List<int> _reclaimed = new List<int>();
        private readonly bool[] _slots;
        private readonly TimeProvider _time;
        private readonly ExecutionReadAdmissionLimits _limits;
        private long _retained;
        internal HistoryReadHolds(TimeProvider time, ExecutionReadAdmissionLimits limits)
        { _time = time; _limits = limits; _slots = new bool[limits.MaxScans]; _retained = 4096L * limits.MaxScans; }

        // [Constraint] expired inactive derived state is removed BEFORE every fresh admission decision. Its slot
        //   and bytes remain charged until the committer clears that preconstructed pool member and acknowledges it.
        //   A same-call reclamation retry admits the successor; no expired lease alone permanently gates capacity.
        internal ReadExecutionStatus Begin(ReadExecutionRequest request, string newToken)
        {
            lock (_sync)
            {
                Sweep();
                if (request.Continuation != null)
                {
                    Entry known;
                    if (!_entries.TryGetValue(request.Continuation.Token, out known) || known.Released
                        || _time.GetElapsedTime(known.Started) >= _limits.ScanLifetime) return ReadExecutionStatus.StaleContinuation;
                    if (!HistoryProbe.SameRead(request, known.Request)) return ReadExecutionStatus.Refused;
                    if (known.Busy) return ReadExecutionStatus.Unavailable;
                    known.Busy = true;
                    return ReadExecutionStatus.Ready;
                }
                if (_entries.Count >= _limits.MaxScans || _limits.MaxRetainedBytesPerScan - 4096 > _limits.MaxRetainedBytesTotal - _retained
                    || _entries.ContainsKey(newToken)) return ReadExecutionStatus.Unavailable;
                int slot = -1;
                for (int i = 0; i < _slots.Length; i++) if (!_slots[i]) { slot = i; break; }
                if (slot < 0) return ReadExecutionStatus.Unavailable;
                long started = _time.GetTimestamp();
                _slots[slot] = true;
                _entries.Add(newToken, new Entry { Request = request, Started = started, Slot = slot, Busy = true });
                _retained += _limits.MaxRetainedBytesPerScan - 4096;
                return ReadExecutionStatus.Ready;
            }
        }
        internal int Slot(string token) { lock (_sync) return _entries[token].Slot; }
        internal bool Initialized(string token) { lock (_sync) return _entries[token].Initialized; }
        internal void MarkInitialized(string token) { lock (_sync) _entries[token].Initialized = true; }
        internal void Finish(string token, bool keep)
        {
            lock (_sync)
            {
                Entry entry;
                if (!_entries.TryGetValue(token, out entry)) return;
                entry.Busy = false;
                if (!keep || entry.Released || _time.GetElapsedTime(entry.Started) >= _limits.ScanLifetime) Remove(token);
            }
        }
        internal void Release(ExecutionReadCursor cursor)
        {
            if (cursor == null || string.IsNullOrEmpty(cursor.Token)) return;
            lock (_sync)
            {
                Entry entry;
                if (!_entries.TryGetValue(cursor.Token, out entry)) return;
                entry.Released = true;
                if (!entry.Busy) Remove(cursor.Token);
            }
        }
        internal int TakeReclaimed()
        {
            lock (_sync)
            {
                if (_reclaimed.Count == 0) return -1;
                int slot = _reclaimed[_reclaimed.Count - 1]; _reclaimed.RemoveAt(_reclaimed.Count - 1);
                return slot;
            }
        }
        internal void AcknowledgeCleared(int slot) { lock (_sync) { _slots[slot] = false; _retained -= _limits.MaxRetainedBytesPerScan - 4096; } }
        private void Sweep()
        {
            var expired = new List<string>();
            foreach (var pair in _entries)
                if (!pair.Value.Busy && (pair.Value.Released || _time.GetElapsedTime(pair.Value.Started) >= _limits.ScanLifetime)) expired.Add(pair.Key);
            foreach (string token in expired) Remove(token);
        }
        private void Remove(string token)
        {
            Entry entry = _entries[token]; _entries.Remove(token); _reclaimed.Add(entry.Slot);
        }
        private sealed class Entry
        {
            internal ReadExecutionRequest Request;
            internal long Started;
            internal int Slot;
            internal bool Busy, Released, Initialized;
        }
    }
}
