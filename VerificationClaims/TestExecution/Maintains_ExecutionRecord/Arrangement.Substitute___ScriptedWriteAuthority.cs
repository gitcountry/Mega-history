// ◆ Scripted single-writer admission for this box's controlled cases: admits only the grant the case made current, as
//   the real authority promises, and counts tails still held. Not the real authority; the M1 join replaces it.
using System.Threading;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.Tests.TestExecution.Maintains_ExecutionRecord
{
    // [Constraint] controlled box evidence only: BeginTail admits a grant equal in binding, holder, epoch, fence and
    //   purpose to Current (else Stale), answers Closed once Closed is set, and never models the lock file, the
    //   durable epoch or release.
    internal sealed class ScriptedWriteAuthority : IExecutionWriteTail
    {
        private int _held;

        internal WriterGrant Current { get; set; }
        internal bool Closed { get; set; }
        internal int Held { get { return Volatile.Read(ref _held); } }

        public BeginTailStatus BeginTail(BeginTailRequest request, out IWriteTail tail)
        {
            tail = null;
            if (Closed) return BeginTailStatus.Closed;
            WriterGrant g = request.Grant;
            WriterGrant c = Current;
            bool equal = g != null && c != null && g.Holder == c.Holder && g.Epoch == c.Epoch && g.Fence == c.Fence && g.Purpose == c.Purpose
                && g.Binding != null && c.Binding != null && string.Equals(g.Binding.ExecutionId, c.Binding.ExecutionId, System.StringComparison.OrdinalIgnoreCase) && g.Binding.ActivationId == c.Binding.ActivationId
                && g.Binding.Root != null && c.Binding.Root != null && g.Binding.Root.Identity == c.Binding.Root.Identity;
            if (!equal) return BeginTailStatus.Stale;
            Interlocked.Increment(ref _held);
            tail = new Tail(this);
            return BeginTailStatus.Admitted;
        }

        private sealed class Tail : IWriteTail
        {
            private readonly ScriptedWriteAuthority _owner;
            private int _disposed;
            internal Tail(ScriptedWriteAuthority owner) { _owner = owner; }
            public void Dispose() { if (Interlocked.Exchange(ref _disposed, 1) == 0) Interlocked.Decrement(ref _owner._held); }
        }
    }
}
