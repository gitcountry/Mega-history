// ◆ One actual admitted ER history-commit tail is held before its reply reaches the real store.
using System;
using System.Threading;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.Tests.CooperationGuarantees
{
    // [Constraint] The actual grant/status/tail are forwarded. Only the armed, isolated RecordLifecycle call is
    //   held; activation/catalog calls run disarmed. No native work can begin in ER while this reply is withheld.
    internal sealed class HeldHistoryWriteTail : IExecutionWriteTail, IDisposable
    {
        private readonly IExecutionWriteTail _inner;
        private readonly ManualResetEventSlim _ready = new ManualResetEventSlim(false);
        private readonly ManualResetEventSlim _continue = new ManualResetEventSlim(false);
        private readonly object _gate = new object();
        private readonly bool _prematureDispose = false;
        private WriterGrant _expected;
        private int _armed;
        private bool _readyWasPublished, _returned, _ended;
        internal HeldHistoryWriteTail(IExecutionWriteTail inner) { _inner = inner; }
        internal BeginTailStatus ActualStatus { get; private set; }
        internal BeginTailRequest ActualRequest { get; private set; }
        internal bool ActualTailWasNonNull { get; private set; }
        internal bool PrematurelyDisposed { get; private set; }
        internal bool Returned { get { lock (_gate) return _returned; } }
        internal bool Ended { get { lock (_gate) return _ended; } }

        internal void Arm(WriterGrant grant)
        {
            lock (_gate)
            {
                if (_expected != null) throw new InvalidOperationException("WriterHandoff barrier is one-shot");
                _expected = grant;
                _armed = 1;
            }
        }

        public BeginTailStatus BeginTail(BeginTailRequest request, out IWriteTail tail)
        {
            BeginTailStatus status = _inner.BeginTail(request, out tail);
            if (Interlocked.CompareExchange(ref _armed, 0, 1) != 1) return status;
            IWriteTail actual = tail;
            bool transferred = false;
            try
            {
                lock (_gate)
                {
                    ActualRequest = request;
                    ActualStatus = status;
                    ActualTailWasNonNull = actual != null;
                    if (!SameGrant(request == null ? null : request.Grant, _expected) || status != BeginTailStatus.Admitted || actual == null)
                        throw new InvalidOperationException("WriterHandoff did not reach the exact real admitted commit tail");
                    if (_prematureDispose) { actual.Dispose(); PrematurelyDisposed = true; }
                    _readyWasPublished = true;
                    _ready.Set();
                }
                if (!_continue.Wait(TimeSpan.FromSeconds(15))) throw new TimeoutException("WriterHandoff continuation gate was not opened");
                lock (_gate) { transferred = true; _returned = true; }
                tail = actual;
                return status;
            }
            finally
            {
                // [Constraint] An exceptional unreturned reply never let ER enter native continuation. Once handed
                //   off, only ER's native-completion finally may dispose the tail; timeout never revokes it here.
                if (!transferred && actual != null) actual.Dispose();
                lock (_gate) _ended = true;
            }
        }

        internal bool AwaitReady(TimeSpan bound) { return _ready.Wait(bound); }
        internal void Open() { _continue.Set(); }
        public void Dispose()
        {
            lock (_gate)
            {
                if (_readyWasPublished && !_ended) throw new InvalidOperationException("WriterHandoff gates remain reachable by the held thread");
                _ready.Dispose();
                _continue.Dispose();
            }
        }
        private static bool SameGrant(WriterGrant a, WriterGrant b)
        {
            return a != null && b != null && a.Binding.Root.Identity == b.Binding.Root.Identity && a.Binding.ExecutionId == b.Binding.ExecutionId && a.Binding.ActivationId == b.Binding.ActivationId && a.Holder == b.Holder && a.Epoch == b.Epoch && a.Fence == b.Fence && a.Purpose == b.Purpose;
        }
    }
}
