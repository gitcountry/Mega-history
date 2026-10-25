// ◆ One dispatch run's memory of its reconciliation answers: retained ownership to re-drive, refusals not to retry,
//   and bindings still pending.
using System.Collections.Generic;
using System.Collections.Immutable;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecution.Settles_ExecutionObligations.Dispatches_OwedWork
{
    // [Constraint] Begun by each RunDispatch, used only on that call's thread; keys are DispatchLoop binding
    //   keys. It remembers only the latest answer's facts per binding, never durable work.
    internal sealed class DispatchRun
    {
        // [Constraint] forgets everything of an earlier run; called when a RunDispatch starts.
        internal void Begin()
        {
            _retained.Clear();
            _refused.Clear();
            _pending.Clear();
            Reconciled = 0;
        }

        private readonly Dictionary<string, ExecutionBinding> _retained = new Dictionary<string, ExecutionBinding>();
        private readonly Dictionary<string, bool> _refused = new Dictionary<string, bool>();
        private readonly Dictionary<string, bool> _pending = new Dictionary<string, bool>();

        internal int Reconciled { get; private set; }
        internal int PendingCount { get { return _pending.Count; } }
        internal int RetainedCount { get { return _retained.Count; } }

        internal bool IsRefused(string key) { return _refused.ContainsKey(key); }

        internal void Record(string key, ExecutionBinding binding, bool refused, bool retained, bool keeps)
        {
            Reconciled++;
            if (refused) _refused[key] = true;
            if (retained) _retained[key] = binding;
            else _retained.Remove(key);
            if (keeps) _pending[key] = true;
            else _pending.Remove(key);
        }

        internal ImmutableArray<ExecutionBinding> Retained()
        {
            var bindings = new ExecutionBinding[_retained.Count];
            int i = 0;
            foreach (KeyValuePair<string, ExecutionBinding> entry in _retained) bindings[i++] = entry.Value;
            return ImmutableArray.Create(bindings);
        }
    }
}
