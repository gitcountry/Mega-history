// ◆ The grant and adoption scope this reconciliation still owns, per execution binding, until their release or
//   retirement is confirmed.
using System.Collections.Generic;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecution.Settles_ExecutionObligations.Reconciles_ExecutionsAsLaterWriter
{
    // [Constraint] Owns: only references to what this reconciliation acquired and has not yet seen confirmed
    //   released: the exact grant (until Release answers Released or the grant is stale) and the one open adoption
    //   scope (until Retire answers Retired). It copies no process membership, job, epoch history or schedule. Keys
    //   are RecoveryIdentities.BindingKey values, so one execution's held cleanup never blocks another's.
    // [Constraint] A new scope requires the retained grant of that epoch and none still open for that binding.
    //   Cohorts advance while that grant is held. Once both routes are confirmed clear the entry is removed; a
    //   later acquisition advances the epoch, so it cannot reopen an earlier scope. One dispatch-thread caller.
    internal sealed class RetainedOwnership
    {
        private readonly Dictionary<string, Entry> _entries = new Dictionary<string, Entry>();

        internal int RetainedBindingCount { get { return _entries.Count; } }

        internal WriterGrant Grant(string key)
        {
            Entry entry;
            return _entries.TryGetValue(key, out entry) ? entry.Grant : null;
        }

        internal void HoldGrant(string key, WriterGrant grant)
        {
            if (grant == null) return;
            Find(key).Grant = grant;
        }

        // [Constraint] clears the grant only when it is the exact one still held.
        internal void ClearGrant(string key, WriterGrant grant)
        {
            Entry entry;
            if (grant == null || !_entries.TryGetValue(key, out entry) || !ReferenceEquals(entry.Grant, grant)) return;
            entry.Grant = null;
            if (entry.Scope == null) _entries.Remove(key);
        }

        internal OwnedScope Scope(string key)
        {
            Entry entry;
            return _entries.TryGetValue(key, out entry) ? entry.Scope : null;
        }

        // [Constraint] null without the held grant of this epoch, or while its earlier scope must drain; otherwise
        //   the next cohort's scope, retained before it is used.
        internal OwnedScope OpenScope(string key, string executionId, long epoch)
        {
            Entry entry;
            if (!_entries.TryGetValue(key, out entry) || entry.Grant == null || entry.Grant.Epoch != epoch || entry.Scope != null) return null;
            entry.Cohorts++;
            entry.Scope = RecoveryIdentities.AdoptionScope(executionId, epoch, entry.Cohorts);
            return entry.Scope;
        }

        // [Constraint] clears the scope only when it is the exact one still retained.
        internal void ClearScope(string key, OwnedScope scope)
        {
            Entry entry;
            if (scope == null || !_entries.TryGetValue(key, out entry) || !ReferenceEquals(entry.Scope, scope)) return;
            entry.Scope = null;
            if (entry.Grant == null) _entries.Remove(key);
        }

        private Entry Find(string key)
        {
            Entry entry;
            if (!_entries.TryGetValue(key, out entry))
            {
                entry = new Entry();
                _entries.Add(key, entry);
            }
            return entry;
        }

        private sealed class Entry
        {
            internal WriterGrant Grant;
            internal OwnedScope Scope;
            internal long Cohorts;
        }
    }
}
