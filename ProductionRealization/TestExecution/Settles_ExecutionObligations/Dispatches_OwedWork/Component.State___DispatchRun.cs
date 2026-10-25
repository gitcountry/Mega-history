// ◆ The dispatch loop's memory of its reconciliation answers: retained ownership routes to service, product work
//   not to retry in this run, and bindings still pending.
using System.Collections.Generic;
using System.Collections.Immutable;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecution.Settles_ExecutionObligations.Dispatches_OwedWork
{
    // [Constraint] Owned by one DispatchLoop (one per process composition) and used only on the RunDispatch caller's
    //   thread; keys are DispatchLoop binding keys. It remembers only answers' facts per binding, never durable work.
    //   A retained route is this process's knowledge that the reconciliation still holds an owned grant or scope for
    //   that binding: it outlives a single RunDispatch call and is cleared only by an answer that establishes the
    //   ownership is gone, never by a throw or by a later call's Begin.
    internal sealed class DispatchRun
    {
        // [Constraint] starts a RunDispatch call: forgets the earlier call's refusals, failures and count, and every
        //   pending binding except the retained routes, which stay to be serviced and counted.
        internal void Begin()
        {
            _refused.Clear();
            var stale = new List<string>();
            foreach (KeyValuePair<string, bool> entry in _pending) if (!_retained.ContainsKey(entry.Key)) stale.Add(entry.Key);
            foreach (string key in stale) _pending.Remove(key);
            Reconciled = 0;
        }

        private readonly Dictionary<string, ExecutionBinding> _retained = new Dictionary<string, ExecutionBinding>();
        private readonly Dictionary<string, bool> _refused = new Dictionary<string, bool>();
        private readonly Dictionary<string, bool> _pending = new Dictionary<string, bool>();

        internal int Reconciled { get; private set; }
        internal int PendingCount { get { return _pending.Count; } }

        // [Constraint] product work for this binding is not attempted again in this call (it was Refused or its
        //   attempt threw); servicing a retained route is not affected.
        internal bool IsRefused(string key) { return _refused.ContainsKey(key); }

        // [Constraint] an answer the reconciliation returned: it establishes whether ownership is still retained
        //   (ReleaseOwed sets the route, its absence clears it); pending (StillPending) when it keeps the worker or
        //   stays retained.
        internal void RecordAnswer(string key, ExecutionBinding binding, bool refused, bool retained, bool keeps)
        {
            Reconciled++;
            if (refused) _refused[key] = true;
            if (retained) _retained[key] = binding;
            else _retained.Remove(key);
            if (keeps || retained) _pending[key] = true;
            else _pending.Remove(key);
        }

        // [Constraint] an attempt that threw or returned no answer: its product work is not retried in this call and it
        //   stays pending; a known retained route is kept, since nothing established that the ownership is gone.
        internal void RecordFailure(string key)
        {
            Reconciled++;
            _refused[key] = true;
            _pending[key] = true;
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
