// ◆ Scripted native-work admission for the store's own cases: answers as set and counts tails begun, held and given
//   back.
using System.Threading;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.Tests.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    // [Constraint] not the real authority: it admits or refuses by script, so a case sees whether the store asked
    //   before native work and gave the tail back after it. The real join is the box Pair.
    internal sealed class ScriptedWriteTail : IExecutionWriteTail
    {
        private int _begun;
        private int _held;
        private int _disposals;

        internal BeginTailStatus Answer { get; set; } = BeginTailStatus.Admitted;
        internal int Begun { get { return Volatile.Read(ref _begun); } }
        internal int Held { get { return Volatile.Read(ref _held); } }
        internal int Disposals { get { return Volatile.Read(ref _disposals); } }

        public BeginTailStatus BeginTail(BeginTailRequest request, out IWriteTail tail)
        {
            Interlocked.Increment(ref _begun);
            tail = null;
            if (Answer != BeginTailStatus.Admitted) return Answer;
            Interlocked.Increment(ref _held);
            tail = new Tail(this);
            return BeginTailStatus.Admitted;
        }

        private sealed class Tail : IWriteTail
        {
            private readonly ScriptedWriteTail _owner;
            private int _disposed;
            internal Tail(ScriptedWriteTail owner) { _owner = owner; }

            public void Dispose()
            {
                Interlocked.Increment(ref _owner._disposals);
                if (Interlocked.Exchange(ref _disposed, 1) == 0) Interlocked.Decrement(ref _owner._held);
            }
        }
    }
}
