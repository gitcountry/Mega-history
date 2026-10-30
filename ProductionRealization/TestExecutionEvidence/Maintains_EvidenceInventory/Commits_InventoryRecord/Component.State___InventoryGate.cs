// ◆ One class-G transition gate per execution, waited on within the operation's cut.
using System;
using System.Collections.Generic;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    // [Constraint] Class G: held across InventoryCommitter's own pure rules and its own store Adapter operation,
    //   including the brief Enforces_SingleExecutionWriter admission inside it. Never held across a call into another
    //   box (except that admission), a callback or a wait on another gate. Cross-box order: this gate, then the
    //   Enforces_SingleExecutionWriter ledger, never the reverse. Qualifies_EvidenceBytes happens before entering.
    // [Constraint] the holder is a thread: Exit runs on the thread whose Enter answered true. Executions never share a
    //   gate, so one execution's stalled store call never delays another's entry. The gate is keyed by the whole
    //   binding (root, execution and activation) while the inventory on disk is shared by every activation of the
    //   execution, so two activations do not share a gate: their exclusion rests on the authority's single writer
    //   and on the store's head Conflict.
    internal sealed class InventoryGate
    {
        // [Constraint] the longest single real wait between rechecks of the logical cut and the caller's withdrawal;
        //   a lapse or withdrawal is noticed within it.
        private const int RecheckMilliseconds = 15;

        private readonly object _sync = new object();
        private readonly Dictionary<string, Slot> _slots = new Dictionary<string, Slot>();
        private readonly TimeProvider _time;

        internal InventoryGate(TimeProvider time) { _time = time; }

        // [Constraint] true only when the caller now holds the binding's gate; false when the cut lapsed or the caller
        //   withdrew first, and then nothing is held.
        internal bool Enter(ExecutionBinding binding, MonotonicCut cut, CancellationToken cancellation)
        {
            string key = Key(binding);
            Slot slot;
            lock (_sync)
            {
                if (!_slots.TryGetValue(key, out slot)) { slot = new Slot(); _slots[key] = slot; }
                slot.Users++;
            }
            bool held = false;
            try
            {
                while (!held)
                {
                    TimeSpan elapsed = _time.GetElapsedTime(cut.EntryTimestamp);
                    if (cut.End(elapsed, cancellation.IsCancellationRequested) != CutEnd.None) break;
                    long remaining = cut.Remaining(elapsed).Ticks / TimeSpan.TicksPerMillisecond;
                    held = slot.TryHold((int)Math.Max(1, Math.Min(remaining, RecheckMilliseconds)));
                }
            }
            finally
            {
                if (!held) Leave(key, slot);
            }
            return held;
        }

        internal void Exit(ExecutionBinding binding)
        {
            string key = Key(binding);
            Slot slot;
            lock (_sync) { slot = _slots[key]; slot.Acting = false; }
            slot.Release();
            Leave(key, slot);
        }

        // [Constraint] set by the holder around a store commit only, so a reader answers Changing exactly while a
        //   write of that execution in this process still acts.
        internal void MarkActing(ExecutionBinding binding, bool acting)
        {
            lock (_sync)
            {
                Slot slot;
                if (_slots.TryGetValue(Key(binding), out slot)) slot.Acting = acting;
            }
        }

        internal bool Acting(ExecutionBinding binding)
        {
            lock (_sync)
            {
                Slot slot;
                return _slots.TryGetValue(Key(binding), out slot) && slot.Acting;
            }
        }

        private void Leave(string key, Slot slot)
        {
            lock (_sync)
            {
                slot.Users--;
                if (slot.Users == 0) _slots.Remove(key);
            }
        }

        private static string Key(ExecutionBinding binding)
        {
            return (binding.Root == null ? "" : binding.Root.Identity) + "\u0000" + InventoryFormat.ExecutionKey(binding.ExecutionId) + "\u0000" + binding.ActivationId;
        }

        private sealed class Slot
        {
            private readonly object _hold = new object();
            internal int Users;
            internal bool Acting;
            internal bool TryHold(int milliseconds) { return Monitor.TryEnter(_hold, milliseconds); }
            internal void Release() { Monitor.Exit(_hold); }
        }
    }
}
