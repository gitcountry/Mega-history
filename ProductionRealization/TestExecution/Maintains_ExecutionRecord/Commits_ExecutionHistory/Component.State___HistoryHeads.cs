// ◆ The writer's own last known head and folded record per execution, scoped to the grant that produced them.
using System.Collections.Generic;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecution.Maintains_ExecutionRecord.Commits_ExecutionHistory
{
    // [Constraint] a writer's memory only: Find answers the remembered record only for the same binding, a grant equal
    //   in holder, epoch, fence and purpose, and a durable head equal to the remembered one; anything else (a new
    //   tenure, another head) is a miss and the caller folds the committed region again. Never used to answer a
    //   reader. Touched only by the holder of the execution's history gate.
    internal sealed class HistoryHeads
    {
        private readonly object _sync = new object();
        private readonly Dictionary<string, Entry> _entries = new Dictionary<string, Entry>();

        internal HistoryRecord Find(ExecutionBinding binding, WriterGrant grant, HistoryHead head)
        {
            lock (_sync)
            {
                Entry entry;
                if (!_entries.TryGetValue(Key(binding), out entry)) return null;
                if (!SameTenure(entry, grant) || !HistoryFormat.SameHead(entry.Head, head)) return null;
                return entry.Record;
            }
        }

        internal void Remember(ExecutionBinding binding, WriterGrant grant, HistoryHead head, HistoryRecord record)
        {
            lock (_sync) { _entries[Key(binding)] = new Entry { Holder = grant.Holder, Epoch = grant.Epoch, Fence = grant.Fence, Purpose = grant.Purpose, Head = head, Record = record }; }
        }

        internal void Forget(ExecutionBinding binding)
        {
            lock (_sync) { _entries.Remove(Key(binding)); }
        }

        private static bool SameTenure(Entry entry, WriterGrant grant)
        {
            return grant != null && string.Equals(entry.Holder, grant.Holder) && entry.Epoch == grant.Epoch && string.Equals(entry.Fence, grant.Fence) && entry.Purpose == grant.Purpose;
        }

        private static string Key(ExecutionBinding binding)
        {
            return (binding.Root == null ? "" : binding.Root.Identity) + "\u0000" + binding.ExecutionId + "\u0000" + binding.ActivationId;
        }

        private sealed class Entry
        {
            internal string Holder;
            internal long Epoch;
            internal string Fence;
            internal GrantPurpose Purpose;
            internal HistoryHead Head;
            internal HistoryRecord Record;
        }
    }
}
