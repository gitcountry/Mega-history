// ◆ One census pass's findings: the selected bindings, whether product work is owed, and whether the pass was clean.
using System.Collections.Generic;
using System.Collections.Immutable;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecution.Settles_ExecutionObligations.Dispatches_OwedWork
{
    // [Constraint] Begun by each census pass, used only on the dispatch thread. A binding is selected once per pass by
    //   its key; Complete starts true and only ever turns false (a Partial page, a failed, expired or unread read).
    internal sealed class CensusTally
    {
        private readonly Dictionary<string, bool> _keys = new Dictionary<string, bool>();
        private readonly List<ExecutionBinding> _selected = new List<ExecutionBinding>();

        // [Constraint] starts a fresh pass: nothing selected, clean, nothing owed, not cancelled.
        internal void Begin()
        {
            _keys.Clear();
            _selected.Clear();
            Complete = true;
            ProductOwed = false;
            Cancelled = false;
        }

        internal bool Complete { get; private set; }
        internal bool ProductOwed { get; private set; }
        internal bool Cancelled { get; private set; }

        internal void Unclean() { Complete = false; }
        internal void Owe() { ProductOwed = true; }
        internal void Cancel() { Cancelled = true; }

        internal void Select(string key, ExecutionBinding binding)
        {
            if (_keys.ContainsKey(key)) return;
            _keys[key] = true;
            _selected.Add(binding);
        }

        internal bool Contains(string key) { return _keys.ContainsKey(key); }

        internal ImmutableArray<ExecutionBinding> Selected() { return ImmutableArray.Create(_selected.ToArray()); }
    }
}
