// ◆ Finite evictable derived writer progress, scoped to exact grant/head/probe; never an uncertain-publication proof.
using System;
using System.Collections.Generic;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecution.Maintains_ExecutionRecord.Commits_ExecutionHistory
{
    internal sealed class HistoryHeads
    {
        private readonly object _sync = new object();
        private readonly Dictionary<string, Entry> _entries = new Dictionary<string, Entry>();
        private readonly List<int> _reclaimed = new List<int>();
        private readonly bool[] _slots;
        private readonly TimeProvider _time;
        private readonly TimeSpan _lifetime;
        private readonly long _entryBytes;
        internal HistoryHeads(TimeProvider time, TimeSpan lifetime, int capacity, long entryBytes)
        { _time = time; _lifetime = lifetime; _slots = new bool[capacity]; _entryBytes = entryBytes; }
        internal bool TryUse(ExecutionBinding binding, WriterGrant grant, HistoryHead head, HistoryDecisionProbe probe)
        {
            lock (_sync)
            {
                Entry entry;
                if (!_entries.TryGetValue(HistoryFormat.Key(binding), out entry) || entry.Busy || entry.Discard
                    || !SameGrant(entry.Grant, grant) || !HistoryFormat.SameHead(entry.Head, head) || !HistoryProbe.Same(entry.Probe, probe)
                    || _time.GetElapsedTime(entry.Started) >= _lifetime) return false;
                entry.Busy = true;
                return true;
            }
        }
        internal int Slot(ExecutionBinding binding) { lock (_sync) return _entries[HistoryFormat.Key(binding)].Slot; }
        internal bool CandidatePass(ExecutionBinding binding) { lock (_sync) return _entries[HistoryFormat.Key(binding)].CandidatePass; }
        internal bool MetadataPass(ExecutionBinding binding) { lock (_sync) return _entries[HistoryFormat.Key(binding)].MetadataPass; }
        internal void SetCandidatePass(ExecutionBinding binding)
        { lock (_sync) { Entry entry = _entries[HistoryFormat.Key(binding)]; entry.CandidatePass = true; entry.MetadataPass = false; } }
        internal void SetMetadataPass(ExecutionBinding binding)
        { lock (_sync) { Entry entry = _entries[HistoryFormat.Key(binding)]; entry.MetadataPass = true; entry.CandidatePass = false; } }
        internal void Advance(ExecutionBinding binding, HistoryHead head)
        { lock (_sync) { Entry entry = _entries[HistoryFormat.Key(binding)]; entry.Head = head; entry.CandidatePass = false; entry.MetadataPass = false; } }
        internal bool Start(ExecutionBinding binding, WriterGrant grant, HistoryHead head, HistoryDecisionProbe probe)
        {
            lock (_sync)
            {
                string key = HistoryFormat.Key(binding);
                if (_entries.ContainsKey(key)) return false;
                int slot = -1;
                for (int i = 0; i < _slots.Length; i++) if (!_slots[i]) { slot = i; break; }
                if (slot < 0) return false;
                long started = _time.GetTimestamp();
                _slots[slot] = true;
                _entries.Add(key, new Entry { Grant = grant, Head = head, Probe = probe, Started = started, Slot = slot, Busy = true });
                return true;
            }
        }
        internal long EndUse(ExecutionBinding binding)
        {
            lock (_sync)
            {
                string key = HistoryFormat.Key(binding);
                Entry entry;
                if (!_entries.TryGetValue(key, out entry)) return 0;
                entry.Busy = false;
                if (!entry.Discard) return 0;
                Remove(key);
                return _entryBytes;
            }
        }
        internal long Forget(ExecutionBinding binding)
        {
            lock (_sync)
            {
                string key = HistoryFormat.Key(binding);
                Entry entry;
                if (!_entries.TryGetValue(key, out entry)) return 0;
                if (entry.Busy) { entry.Discard = true; return 0; }
                Remove(key);
                return _entryBytes;
            }
        }
        internal long EvictOne(ExecutionBinding except)
        {
            lock (_sync)
            {
                string selected = null;
                string exceptKey = except == null ? null : HistoryFormat.Key(except);
                foreach (var pair in _entries)
                    if (!pair.Value.Busy && !string.Equals(pair.Key, exceptKey)) { selected = pair.Key; break; }
                if (selected == null) return 0;
                Remove(selected);
                return _entryBytes;
            }
        }
        internal void SweepExpired()
        {
            lock (_sync)
            {
                var remove = new List<string>();
                foreach (var pair in _entries) if (!pair.Value.Busy && _time.GetElapsedTime(pair.Value.Started) >= _lifetime) remove.Add(pair.Key);
                foreach (string key in remove) Remove(key);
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
        internal void AcknowledgeCleared(int slot) { lock (_sync) _slots[slot] = false; }
        private void Remove(string key) { Entry entry = _entries[key]; _entries.Remove(key); _reclaimed.Add(entry.Slot); }
        private static bool SameGrant(WriterGrant a, WriterGrant b)
        { return a != null && b != null && string.Equals(a.Holder, b.Holder) && a.Epoch == b.Epoch && string.Equals(a.Fence, b.Fence) && a.Purpose == b.Purpose; }
        private sealed class Entry
        {
            internal WriterGrant Grant;
            internal HistoryHead Head;
            internal HistoryDecisionProbe Probe;
            internal long Started;
            internal int Slot;
            internal bool Busy, CandidatePass, MetadataPass, Discard;
        }
    }
}
