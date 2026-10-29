// ◆ Finite pre-submission proof reservations; uncertain accepted duties are never evicted for capacity or age.
using System.Collections.Generic;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecution.Maintains_ExecutionRecord.Commits_ExecutionHistory
{
    internal sealed class UnsettledCommits
    {
        private readonly object _sync = new object();
        private readonly Dictionary<string, Entry> _pending = new Dictionary<string, Entry>();
        private readonly int _bindings;
        private readonly long _bytes;
        private long _used;
        internal UnsettledCommits(int bindings, long bytes) { _bindings = bindings; _bytes = bytes; _used = 4096; }

        // [Constraint] called before a possibly-effectful store commit. False submits nothing and loses no prior
        //   accepted proof. A reservation remains after unknown publication or a thrown store call until read-back.
        internal bool Reserve(ExecutionBinding binding, UnsettledCommit commit, long bytes)
        {
            lock (_sync)
            {
                string key = HistoryFormat.Key(binding);
                if (bytes <= 0 || bytes > _bytes - _used || _pending.Count >= _bindings || _pending.ContainsKey(key)) return false;
                _pending.Add(key, new Entry { Commit = commit, Bytes = bytes });
                _used += bytes;
                return true;
            }
        }
        internal UnsettledCommit Find(ExecutionBinding binding)
        { lock (_sync) { Entry entry; return _pending.TryGetValue(HistoryFormat.Key(binding), out entry) ? entry.Commit : null; } }
        internal UnsettledCommit Take(ExecutionBinding binding)
        {
            lock (_sync)
            {
                Entry entry;
                string key = HistoryFormat.Key(binding);
                if (!_pending.TryGetValue(key, out entry)) return null;
                _pending.Remove(key); _used -= entry.Bytes;
                return entry.Commit;
            }
        }
        private sealed class Entry { internal UnsettledCommit Commit; internal long Bytes; }
    }
}
