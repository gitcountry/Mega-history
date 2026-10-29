// ◆ Finite admission of recovery bindings before their acquisition, retained until their last actual route clears.
using System.Collections.Generic;
using System.Collections.Immutable;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecution.Settles_ExecutionObligations.Reconciles_ExecutionsAsLaterWriter
{
    // [Constraint] One reconciliation caller, with no reentrant admitted operation. A reservation covers the three
    //   payload owners; the protocol removes empty reservations in finally before a snapshot can be observed.
    internal sealed class ActiveBindings
    {
        private readonly int _capacity;
        private readonly Dictionary<string, ExecutionBinding> _bindings = new Dictionary<string, ExecutionBinding>();

        internal ActiveBindings(int capacity) { _capacity = capacity; }

        internal bool Admit(string key, ExecutionBinding binding)
        {
            if (_bindings.ContainsKey(key)) return true;
            if (_capacity <= 0 || _bindings.Count >= _capacity) return false;
            _bindings.Add(key, binding);
            return true;
        }

        internal void Complete(string key, bool retained)
        {
            if (!retained) _bindings.Remove(key);
        }

        internal ImmutableArray<ExecutionBinding> Snapshot()
        {
            var bindings = new ExecutionBinding[_bindings.Count];
            int index = 0;
            foreach (KeyValuePair<string, ExecutionBinding> entry in _bindings) bindings[index++] = entry.Value;
            return ImmutableArray.Create(bindings);
        }
    }
}
