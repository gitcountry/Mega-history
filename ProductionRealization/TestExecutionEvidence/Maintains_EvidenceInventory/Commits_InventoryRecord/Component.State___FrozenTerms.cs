// ◆ The frozen policy resolution read once per execution activation, kept for later intake decisions.
using System.Collections.Generic;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    // [Constraint] keyed by the whole binding, activation included: the activation froze exactly one resolution and no
    //   later write changes it (FrozenPolicyResolution), so a remembered value is that same durable fact. It is a
    //   cache of a fact, never a permission. A failed or absent read is not remembered.
    internal sealed class FrozenTerms
    {
        private readonly object _sync = new object();
        private readonly Dictionary<string, FrozenPolicyResolution> _policies = new Dictionary<string, FrozenPolicyResolution>();

        internal FrozenPolicyResolution Find(ExecutionBinding binding)
        {
            lock (_sync)
            {
                FrozenPolicyResolution policy;
                return _policies.TryGetValue(Key(binding), out policy) ? policy : null;
            }
        }

        internal void Remember(ExecutionBinding binding, FrozenPolicyResolution policy)
        {
            lock (_sync) { _policies[Key(binding)] = policy; }
        }

        private static string Key(ExecutionBinding binding)
        {
            return (binding.Root == null ? "" : binding.Root.Identity) + "\u0000" + InventoryFormat.ExecutionKey(binding.ExecutionId) + "\u0000" + binding.ActivationId;
        }
    }
}
