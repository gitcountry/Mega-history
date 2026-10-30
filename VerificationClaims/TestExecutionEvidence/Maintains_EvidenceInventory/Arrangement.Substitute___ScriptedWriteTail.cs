// ◆ Scripted native-work admission for the box cases: admits exactly the current grant, counts tails held, can hold
//   a store operation at its admission and can move the controlled clock when a chosen tail is given back.
using System;
using System.Threading;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.Tests.TestExecutionEvidence.Maintains_EvidenceInventory
{
    // [Constraint] not the real authority (that join is the M2 Pair): a grant equal to Current in every field is
    //   admitted, anything else is Stale, and Closed is answered while Closed is set. Giving back a tail happens after
    //   the store operation's native work returned, so AfterGiveBack moves logical time exactly after that step.
    internal sealed class ScriptedWriteTail : IExecutionWriteTail
    {
        private int _begun;
        private int _held;
        private int _givenBack;

        internal WriterGrant Current { get; set; }
        internal bool Closed { get; set; }
        internal int Begun { get { return Volatile.Read(ref _begun); } }
        internal int Held { get { return Volatile.Read(ref _held); } }
        // [Constraint] called with the 1-based count of tails given back so far, after each give-back.
        internal Action<int> AfterGiveBack { get; set; }
        // [Constraint] called with the 1-based count of admissions requested, inside the store write before it is
        //   answered: a test-owned rendezvous here holds a write the committer has already begun.
        internal Action<int> OnBegin { get; set; }

        public BeginTailStatus BeginTail(BeginTailRequest request, out IWriteTail tail)
        {
            int begun = Interlocked.Increment(ref _begun);
            Action<int> onBegin = OnBegin;
            if (onBegin != null) onBegin(begun);
            tail = null;
            if (Closed) return BeginTailStatus.Closed;
            if (!Same(request.Grant, Current)) return BeginTailStatus.Stale;
            Interlocked.Increment(ref _held);
            tail = new Tail(this);
            return BeginTailStatus.Admitted;
        }

        private static bool Same(WriterGrant a, WriterGrant b)
        {
            if (a == null || b == null || a.Binding == null || b.Binding == null || a.Binding.Root == null || b.Binding.Root == null) return false;
            return a.Binding.Root.Identity == b.Binding.Root.Identity && a.Binding.ExecutionId == b.Binding.ExecutionId && a.Binding.ActivationId == b.Binding.ActivationId
                && a.Holder == b.Holder && a.Epoch == b.Epoch && a.Fence == b.Fence && a.Purpose == b.Purpose;
        }

        private sealed class Tail : IWriteTail
        {
            private readonly ScriptedWriteTail _owner;
            private int _disposed;
            internal Tail(ScriptedWriteTail owner) { _owner = owner; }

            public void Dispose()
            {
                if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
                Interlocked.Decrement(ref _owner._held);
                int count = Interlocked.Increment(ref _owner._givenBack);
                Action<int> after = _owner.AfterGiveBack;
                if (after != null) after(count);
            }
        }
    }
}
