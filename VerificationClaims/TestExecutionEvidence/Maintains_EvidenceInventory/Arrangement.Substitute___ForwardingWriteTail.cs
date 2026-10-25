// ◆ Controlled delivery over the real write authority: forwards every admission to the real tail unchanged and, after
//   a chosen real tail has been given back, moves the logical clock.
using System;
using System.Threading;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.Tests.TestExecutionEvidence.Maintains_EvidenceInventory
{
    // [Constraint] never answers for the authority: the real BeginTail decides every admission and the real tail is
    //   given back first; AfterGiveBack then runs with the 1-based count of tails given back through this forwarder,
    //   so logical time moves exactly after a store operation's native work and its real tail ended.
    internal sealed class ForwardingWriteTail : IExecutionWriteTail
    {
        private readonly IExecutionWriteTail _real;
        private int _givenBack;

        internal ForwardingWriteTail(IExecutionWriteTail real) { _real = real; }

        internal Action<int> AfterGiveBack { get; set; }

        public BeginTailStatus BeginTail(BeginTailRequest request, out IWriteTail tail)
        {
            IWriteTail real;
            BeginTailStatus status = _real.BeginTail(request, out real);
            tail = status == BeginTailStatus.Admitted ? new Tail(this, real) : null;
            return status;
        }

        private sealed class Tail : IWriteTail
        {
            private readonly ForwardingWriteTail _owner;
            private readonly IWriteTail _real;
            private int _disposed;

            internal Tail(ForwardingWriteTail owner, IWriteTail real) { _owner = owner; _real = real; }

            public void Dispose()
            {
                if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
                _real.Dispose();
                int count = Interlocked.Increment(ref _owner._givenBack);
                Action<int> after = _owner.AfterGiveBack;
                if (after != null) after(count);
            }
        }
    }
}
