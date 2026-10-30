// ◆ The writer's own last folded record and head per execution, scoped to the exact grant that produced them.
using System.Collections.Generic;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    // [Constraint] a cache, never a permission: Find answers the remembered record only for the same binding, a grant
    //   equal in holder, epoch, fence and purpose, and a published head equal to the remembered one, read just before;
    //   anything else is a miss and the caller folds the committed region again. Every write it serves is still
    //   admitted by the store through the grant's write tail. Never used to answer a reader. Touched only by the
    //   holder of the execution's inventory gate.
    internal sealed class WriterRecords
    {
        private readonly object _sync = new object();
        private readonly Dictionary<string, Entry> _entries = new Dictionary<string, Entry>();

        internal InventoryRecord Find(ExecutionBinding binding, WriterGrant grant, InventoryHead head)
        {
            lock (_sync)
            {
                Entry entry;
                if (!_entries.TryGetValue(Key(binding), out entry)) return null;
                if (!SameTenure(entry, grant) || !InventoryFormat.SameHead(entry.Head, head)) return null;
                return entry.Record;
            }
        }

        internal void Remember(ExecutionBinding binding, WriterGrant grant, InventoryHead head, InventoryRecord record)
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
            return (binding.Root == null ? "" : binding.Root.Identity) + "\u0000" + InventoryFormat.ExecutionKey(binding.ExecutionId) + "\u0000" + binding.ActivationId;
        }

        private sealed class Entry
        {
            internal string Holder;
            internal long Epoch;
            internal string Fence;
            internal GrantPurpose Purpose;
            internal InventoryHead Head;
            internal InventoryRecord Record;
        }
    }
}
