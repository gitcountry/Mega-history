// ◆ Scripted write-tail admission that records every BeginTail and every disposal, so a case can see which tails
//   are still registered while a native call acts.
using System;
using System.Collections.Generic;
using System.Threading;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames
{
    // [Constraint] Answer applies to every later BeginTail; a tail disposed twice counts once, so Active is the number
    //   of admitted tails not yet disposed.
    internal sealed class RecordingWriteTail : IExecutionWriteTail
    {
        private readonly object _gate = new object();
        private readonly List<WriterGrant> _presented = new List<WriterGrant>();
        private int _admitted;
        private int _disposed;

        internal BeginTailStatus Answer = BeginTailStatus.Admitted;

        internal int Begins
        {
            get { lock (_gate) return _presented.Count; }
        }

        internal int Active
        {
            get { lock (_gate) return _admitted - _disposed; }
        }

        internal WriterGrant LastPresented
        {
            get { lock (_gate) return _presented.Count == 0 ? null : _presented[_presented.Count - 1]; }
        }

        // [Constraint] polls the recorded count only; true once no admitted tail remains, false at the bound.
        internal bool WaitQuiet(TimeSpan bound)
        {
            DateTime until = DateTime.UtcNow + bound;
            while (Active != 0)
            {
                if (DateTime.UtcNow >= until) return false;
                Thread.Sleep(10);
            }
            return true;
        }

        public BeginTailStatus BeginTail(BeginTailRequest request, out IWriteTail tail)
        {
            lock (_gate)
            {
                _presented.Add(request.Grant);
                tail = null;
                if (Answer != BeginTailStatus.Admitted) return Answer;
                _admitted++;
                tail = new Tail(this);
                return BeginTailStatus.Admitted;
            }
        }

        private void Ended()
        {
            lock (_gate) _disposed++;
        }

        private sealed class Tail : IWriteTail
        {
            private readonly RecordingWriteTail _owner;
            private int _disposed;

            internal Tail(RecordingWriteTail owner)
            {
                _owner = owner;
            }

            public void Dispose()
            {
                if (Interlocked.Exchange(ref _disposed, 1) == 0) _owner.Ended();
            }
        }
    }
}
