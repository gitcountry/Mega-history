// ◆ Scripted IExecutionWriteTail for PublicationStore: answers each admission as scripted and records each tail's
//   life, so cases see whether native work ran under an open tail.
using System;
using System.Collections.Generic;
using System.IO;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.Tests.TestExecutionReview.Publishes_SealedReviewBundles.Copies_SealedSource
{
    internal sealed class ScriptedExecutionWriteTail : IExecutionWriteTail
    {
        internal readonly List<WriterGrant> Begun = new List<WriterGrant>();
        internal BeginTailStatus Answer = BeginTailStatus.Admitted;
        internal int Open;
        // [Constraint] every Dispose call, a repeated one included, so a double disposal is visible.
        internal int Disposed;
        internal int DisposalFailures;
        internal Action OnDisposing;

        public BeginTailStatus BeginTail(BeginTailRequest request, out IWriteTail tail)
        {
            Begun.Add(request.Grant);
            tail = null;
            if (Answer != BeginTailStatus.Admitted) return Answer;
            Open++;
            tail = new Tail(this);
            return BeginTailStatus.Admitted;
        }

        private sealed class Tail : IWriteTail
        {
            private readonly ScriptedExecutionWriteTail _owner;
            private bool _disposed;

            internal Tail(ScriptedExecutionWriteTail owner) { _owner = owner; }

            public void Dispose()
            {
                _owner.Disposed++;
                if (_disposed) return;
                if (_owner.OnDisposing != null) _owner.OnDisposing();
                if (_owner.DisposalFailures > 0)
                { _owner.DisposalFailures--; throw new IOException("The scripted tail join was not established."); }
                _disposed = true;
                _owner.Open--;
            }
        }
    }
}
