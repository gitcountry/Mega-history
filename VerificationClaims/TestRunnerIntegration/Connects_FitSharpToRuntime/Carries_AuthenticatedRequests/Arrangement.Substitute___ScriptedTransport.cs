//◆ Queues transport answers, holds selected operations and records every call.
//◆ Best-known arts: coherent transport test double; explicit interleavings.
//◇ Minimal sufficiency: no native pipe or authentication effects.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests;

namespace Mega.Tests.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests
{
    //◆ A Read with nothing queued waits (bounded by the case's watchdog) until the case queues one or the
    //◆  supplied token is cancelled, which answers Disconnected; its cancellation registration only signals. A Write
    //◆  or Close waits while its gate is held. ThrowNextRead and ThrowNextWrite make the next queued Read, or the next
    //◆  Write, throw instead. Every wait releases on its own bound so a failed case cannot hang.
    internal sealed class ScriptedTransport : ITransport
    {
        internal static readonly TimeSpan Watchdog = TimeSpan.FromSeconds(20);

        private readonly object _gate = new object();
        private readonly Queue<TransportRead> _reads = new Queue<TransportRead>();
        private readonly Queue<TransportStatus> _writeAnswers = new Queue<TransportStatus>();
        private readonly Queue<TransportCloseStatus> _closeAnswers = new Queue<TransportCloseStatus>();
        private readonly List<byte[]> _written = new List<byte[]>();
        private readonly List<MonotonicCut> _writeCuts = new List<MonotonicCut>();
        private readonly List<bool> _tokenDisposedAtClose = new List<bool>();
        private int _readCalls;
        private int _closeCalls;

        internal TransportStatus ConnectAnswer = TransportStatus.Done;
        internal TransportStatus AcceptAnswer = TransportStatus.Done;
        internal Exception AcceptFailure;
        internal int AcceptCalls;
        internal bool PeerExited { get; set; }

        public bool TryReadPeerExit(out DateTimeOffset? exitTime, uint waitMilliseconds = 0)
        {
            exitTime = null;
            return PeerExited;
        }
        internal string AcceptEndpoint;
        internal ProcessRef AcceptPeer;
        internal string AcceptDigest;
        internal MonotonicCut AcceptCut;
        internal volatile TransportCloseStatus CloseDefault = TransportCloseStatus.Closed;
        internal volatile bool ThrowNextRead;
        internal volatile bool ThrowNextWrite;
        internal int ConnectCalls;
        internal string ConnectEndpoint;
        internal ProcessRef ConnectPeer;
        internal string ConnectCredential;
        internal MonotonicCut ConnectCut;
        internal CancellationToken ConnectToken;
        internal readonly ManualResetEventSlim WriteGate = new ManualResetEventSlim(true);
        internal readonly ManualResetEventSlim AcceptGate = new ManualResetEventSlim(true);
        internal readonly ManualResetEventSlim AcceptEntered = new ManualResetEventSlim(false);
        internal readonly ManualResetEventSlim WriteEntered = new ManualResetEventSlim(false);
        internal readonly ManualResetEventSlim CloseGate = new ManualResetEventSlim(true);
        internal readonly ManualResetEventSlim CloseEntered = new ManualResetEventSlim(false);
        internal readonly ManualResetEventSlim CancellationNotified = new ManualResetEventSlim(false);
        internal CancellationToken LastToken;

        public TransportOutcome Accept(string endpoint, ProcessRef expectedPeer, string authenticationDigest, MonotonicCut cut, CancellationToken cancellation)
        {
            lock (_gate)
            {
                AcceptCalls++;
                AcceptEndpoint = endpoint;
                AcceptPeer = expectedPeer;
                AcceptDigest = authenticationDigest;
                AcceptCut = cut;
            }
            AcceptEntered.Set();
            AcceptGate.Wait(Watchdog);
            if (AcceptFailure != null) throw AcceptFailure;
            return new TransportOutcome(AcceptAnswer, AcceptAnswer == TransportStatus.Done ? 4242 : 0);
        }

        public TransportOutcome Connect(string endpoint, ProcessRef expectedPeer, string credential, MonotonicCut cut, CancellationToken cancellation)
        {
            lock (_gate)
            {
                ConnectCalls++;
                ConnectEndpoint = endpoint;
                ConnectPeer = expectedPeer;
                ConnectCredential = credential;
                ConnectCut = cut;
                ConnectToken = cancellation;
                return new TransportOutcome(ConnectAnswer, ConnectAnswer == TransportStatus.Done ? 4242 : 0);
            }
        }

        public TransportOutcome Write(ImmutableArray<byte> frame, MonotonicCut cut, CancellationToken cancellation)
        {
            TransportStatus answer;
            lock (_gate)
            {
                if (ThrowNextWrite)
                {
                    ThrowNextWrite = false;
                    throw new InvalidOperationException("scripted write failure");
                }
                LastToken = cancellation;
                _written.Add(frame.ToArray());
                _writeCuts.Add(cut);
                answer = _writeAnswers.Count > 0 ? _writeAnswers.Dequeue() : TransportStatus.Done;
                Monitor.PulseAll(_gate);
            }
            WriteEntered.Set();
            WriteGate.Wait(Watchdog);
            return new TransportOutcome(answer, 0);
        }

        public TransportRead Read(int maxFrameBytes, MonotonicCut cut, CancellationToken cancellation)
        {
            CancellationTokenRegistration registration = cancellation.Register(Notify);
            try
            {
                DateTime bound = DateTime.UtcNow + Watchdog;
                lock (_gate)
                {
                    LastToken = cancellation;
                    _readCalls++;
                    Monitor.PulseAll(_gate);
                    while (_reads.Count == 0 && !cancellation.IsCancellationRequested && DateTime.UtcNow < bound) Monitor.Wait(_gate, TimeSpan.FromMilliseconds(50));
                    if (_reads.Count > 0 && !cancellation.IsCancellationRequested && ThrowNextRead)
                    {
                        ThrowNextRead = false;
                        _reads.Dequeue();
                        throw new InvalidOperationException("scripted read failure");
                    }
                    if (_reads.Count > 0 && !cancellation.IsCancellationRequested) return _reads.Dequeue();
                    return new TransportRead(TransportStatus.Disconnected, null);
                }
            }
            finally
            {
                registration.Dispose();
            }
        }

        public TransportCloseStatus Close(MonotonicCut cut, CancellationToken cancellation)
        {
            lock (_gate)
            {
                _closeCalls++;
                _tokenDisposedAtClose.Add(IsDisposed(LastToken));
            }
            CloseEntered.Set();
            CloseGate.Wait(Watchdog);
            lock (_gate) return _closeAnswers.Count > 0 ? _closeAnswers.Dequeue() : CloseDefault;
        }

        internal void QueueRead(TransportStatus status, byte[] frame)
        {
            lock (_gate)
            {
                _reads.Enqueue(new TransportRead(status, frame));
                Monitor.PulseAll(_gate);
            }
        }

        internal void QueueWriteAnswer(TransportStatus status)
        {
            lock (_gate) _writeAnswers.Enqueue(status);
        }

        internal void QueueCloseAnswer(TransportCloseStatus status)
        {
            lock (_gate) _closeAnswers.Enqueue(status);
        }

        internal int ReadCalls { get { lock (_gate) return _readCalls; } }

        internal int CloseCalls { get { lock (_gate) return _closeCalls; } }

        internal int PendingReads { get { lock (_gate) return _reads.Count; } }

        internal bool[] TokenDisposedAtClose { get { lock (_gate) return _tokenDisposedAtClose.ToArray(); } }

        internal byte[][] Written { get { lock (_gate) return _written.ToArray(); } }

        internal MonotonicCut[] WriteCuts { get { lock (_gate) return _writeCuts.ToArray(); } }

        //◆ True once count writes were recorded; false at the watchdog.
        internal bool AwaitWrites(int count)
        {
            DateTime bound = DateTime.UtcNow + Watchdog;
            lock (_gate)
            {
                while (_written.Count < count && DateTime.UtcNow < bound) Monitor.Wait(_gate, TimeSpan.FromMilliseconds(50));
                return _written.Count >= count;
            }
        }

        //◆ True once count reads were entered (the reader is waiting in its count-th Read).
        internal bool AwaitReadCalls(int count)
        {
            DateTime bound = DateTime.UtcNow + Watchdog;
            lock (_gate)
            {
                while (_readCalls < count && DateTime.UtcNow < bound) Monitor.Wait(_gate, TimeSpan.FromMilliseconds(50));
                return _readCalls >= count;
            }
        }

        //◇ A disposed CancellationTokenSource refuses its WaitHandle; a live or default token does not.
        internal static bool IsDisposed(CancellationToken token)
        {
            try
            {
                WaitHandle probe = token.WaitHandle;
                return probe == null;
            }
            catch (ObjectDisposedException)
            {
                return true;
            }
        }

        //◆ The release-everything path for a case's cleanup.
        internal void ReleaseAll()
        {
            AcceptGate.Set();
            WriteGate.Set();
            CloseGate.Set();
        }

        private void Notify()
        {
            CancellationNotified.Set();
            lock (_gate) Monitor.PulseAll(_gate);
        }
    }
}
