// ◆ The replacements this process submitted whose outcome is still unestablished, one per execution, until a read-back
//   settles them.
using System.Collections.Generic;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecution.Maintains_ExecutionRecord.Commits_ExecutionHistory
{
    // [Constraint] touched only by the holder of the execution's history gate, so a read-back and the settlement it
    //   decides are one step. Process memory only: a later process settles nothing of an earlier one, it reads. An
    //   entry stays until a successful read-back settles it; a failed read leaves it unresolved.
    internal sealed class UnsettledCommits
    {
        private readonly object _sync = new object();
        private readonly Dictionary<string, UnsettledCommit> _pending = new Dictionary<string, UnsettledCommit>();

        internal void Remember(ExecutionBinding binding, UnsettledCommit commit)
        {
            lock (_sync) { _pending[Key(binding)] = commit; }
        }

        // [Constraint] the execution's unsettled commit, or null, left in place.
        internal UnsettledCommit Find(ExecutionBinding binding)
        {
            lock (_sync)
            {
                UnsettledCommit commit;
                return _pending.TryGetValue(Key(binding), out commit) ? commit : null;
            }
        }

        // [Constraint] removes and returns the execution's unsettled commit, or null; the caller settles it from a read
        //   it already holds.
        internal UnsettledCommit Take(ExecutionBinding binding)
        {
            lock (_sync)
            {
                UnsettledCommit commit;
                string key = Key(binding);
                if (!_pending.TryGetValue(key, out commit)) return null;
                _pending.Remove(key);
                return commit;
            }
        }

        private static string Key(ExecutionBinding binding)
        {
            return (binding.Root == null ? "" : binding.Root.Identity) + "\u0000" + binding.ExecutionId + "\u0000" + binding.ActivationId;
        }
    }
}
