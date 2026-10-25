// ◆ The series batch identities this process verified from the committed series, per execution; an acceleration.
using System.Collections.Generic;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    // [Constraint] a cache, never the authority: each entry holds a prefix of the committed series that was read and
    //   chain-verified (its end, batch count, sample count, last chain digest and revision) and every batch identity
    //   in it with its sample count and body digest. The committer extends it only by verifying the records from its
    //   end to a published record's pinned end, or by its own committed append; a prefix that does not continue to the
    //   pinned end is forgotten and rebuilt from the series start. Memory grows by one identity per accepted batch,
    //   bounded by the producer's schedule (a held resource claim, like the record itself). Touched only by the holder
    //   of the execution's inventory gate.
    internal sealed class SeriesIndex
    {
        private readonly object _sync = new object();
        private readonly Dictionary<string, Entry> _entries = new Dictionary<string, Entry>();

        // [Constraint] the verified prefix of the binding's series, or null when none is held.
        internal SeriesTail Tip(ExecutionBinding binding, out long samples)
        {
            lock (_sync)
            {
                Entry entry;
                samples = 0;
                if (!_entries.TryGetValue(Key(binding), out entry)) return null;
                samples = entry.Samples;
                return entry.Tip;
            }
        }

        // [Constraint] the recorded batch of `identity` within the held prefix, or null.
        internal SeriesRecord Recorded(ExecutionBinding binding, string identity)
        {
            lock (_sync)
            {
                Entry entry;
                SeriesRecord found;
                if (!_entries.TryGetValue(Key(binding), out entry)) return null;
                Dictionary<string, SeriesRecord> batches = entry.Batches;
                return batches.TryGetValue(identity, out found) ? found : null;
            }
        }

        // [Constraint] appends one verified record to the prefix whose tip is `from` (null: the series start); a held
        //   prefix with another tip is replaced by a new one only when `from` is null.
        internal void Extend(ExecutionBinding binding, SeriesTail from, SeriesTail to, long samples, SeriesRecord record)
        {
            lock (_sync)
            {
                Entry entry;
                string key = Key(binding);
                if (!_entries.TryGetValue(key, out entry) || from == null)
                {
                    if (from != null) return;
                    entry = new Entry { Batches = new Dictionary<string, SeriesRecord>() };
                    _entries[key] = entry;
                }
                else if (!SameTip(entry.Tip, from)) return;
                entry.Tip = to;
                entry.Samples = samples;
                Dictionary<string, SeriesRecord> batches = entry.Batches;
                batches[record.Identity] = record;
            }
        }

        internal void Forget(ExecutionBinding binding)
        {
            lock (_sync) { _entries.Remove(Key(binding)); }
        }

        private static bool SameTip(SeriesTail a, SeriesTail b)
        {
            return a != null && b != null && a.End == b.End && a.Batches == b.Batches && a.Revision == b.Revision && string.Equals(a.Digest, b.Digest);
        }

        private static string Key(ExecutionBinding binding)
        {
            return (binding.Root == null ? "" : binding.Root.Identity) + "\u0000" + InventoryFormat.ExecutionKey(binding.ExecutionId) + "\u0000" + binding.ActivationId;
        }

        private sealed class Entry
        {
            internal SeriesTail Tip;
            internal long Samples;
            internal Dictionary<string, SeriesRecord> Batches;
        }
    }
}
