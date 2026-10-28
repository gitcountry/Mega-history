// ◆ Scripted native-work admission for the catalog store tests: answers as set, and counts admitted tails still held.
using System.Collections.Generic;
using System.Threading;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.Tests.TestExecution.Maintains_ExecutionRecord.ActivatesAndIndexes_Executions
{
    // [Constraint] not the real authority (that join is M1): it admits or refuses by script and records each presented
    //   grant, so a test can see whether and when the store asked and when it gave the tail back.
    internal sealed class ScriptedWriteTail : IExecutionWriteTail
    {
        private readonly object _sync = new object();
        private readonly List<WriterGrant> _presented = new List<WriterGrant>();
        private int _held;
        private int _disposals;

        internal BeginTailStatus Answer { get; set; } = BeginTailStatus.Admitted;
        internal int Held { get { return Volatile.Read(ref _held); } }
        internal int Disposals { get { return Volatile.Read(ref _disposals); } }
        internal int Begun { get { lock (_sync) return _presented.Count; } }
        internal WriterGrant LastPresented { get { lock (_sync) return _presented.Count == 0 ? null : _presented[_presented.Count - 1]; } }
        // [Constraint] runs as each admitted tail is given back, before it counts as released: a case observes there
        //   what the native work had already done.
        internal System.Action OnDispose { get; set; }

        public BeginTailStatus BeginTail(BeginTailRequest request, out IWriteTail tail)
        {
            lock (_sync) _presented.Add(request.Grant);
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
                _owner.OnDispose?.Invoke();
                Interlocked.Increment(ref _owner._disposals);
                if (Interlocked.Exchange(ref _disposed, 1) == 0) Interlocked.Decrement(ref _owner._held);
            }
        }
    }
}
