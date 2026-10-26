// ◆ The accepted runner connection's frame reader, single dispatch and reply writer, and their join.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests
{
    // [Constraint] Lifetime: Idle, Running after Start, Stopped after a joined Stop (terminal). Three activities over
    //   the received transport and OutstandingRequests State: the reader keeps reading while a dispatch is blocked, so
    //   a loss during a long line is still seen; the dispatch runs one admitted request at a time; the writer performs
    //   every transport write, so answers from different threads never write concurrently. Reserve Start setup before
    //   creating its one source or starting any activity. Reader, dispatch and writer may start privately, but no
    //   request is admitted/dispatched until all three have successfully published startup. Failure closes admission
    //   permanently and answers Failed; every activity/resource already created stays this owner's work. Stop racing
    //   pending setup closes it at once; late setup never reopens or publishes work and is cleaned before Joined. One
    //   connection CancellationTokenSource supplies transport read/write tokens. Stop may notify cancellation because
    //   the transport guarantees short nonblocking registrations; native completion remains the transport's own
    //   activity. Track any in-flight cancellation/control call. Do not hold a memory lock over Cancel, transport calls
    //   or disposal. Keep the source until all setup, reader/dispatch/writer, cancellation calls and transport work
    //   have actually joined and Close answered Closed; only then dispose it exactly once. Concurrent Stop/Start cannot
    //   race a disposed source. A failed or unfinished disposal remains owed. Joined means all of this completed, not
    //   merely that three known workers ended. Each operation keeps its own cut/token. A callback that asks Stop cannot
    //   claim its own whole join; report what still acts.
    // [Constraint] The reader's own internal operations, each with its named finite budget: one Read waits at most
    //   ReadWaitBudget (Expired is silence, never a loss; the transport resumes the held read) and an admission refusal
    //   is written within RefusalWriteBudget of its frame's receipt. Silence, a timed-out request and an Expired reply
    //   write are not losses. A frame that is OverBound or undecodable, or a transport end, is TransportLost. A loss
    //   is reported only while Stop has not been asked.
    // [Constraint] The writer waits on the connection's one wake generation and never polls: a queued answer wakes it
    //   through NotifyReplyQueued, a queued refusal through the reader, and Stop. It reads the generation before it
    //   looks at the queue and waits only while the generation is unchanged, so a wake that lands between an empty
    //   look and the wait is never lost.
    // [Constraint] An exception from onRequest or onLoss is contained in its activity, which continues; a request the
    //   server left unanswered stays open (later requests answer Busy) until the peer's channel ends. An exception
    //   from a transport call or the envelope ends its activity as TransportLost (reader) or WriteFailed (writer).
    internal sealed class RunnerConnection : IRunnerConnection
    {
        private static readonly TimeSpan ReadWaitBudget = TimeSpan.FromSeconds(30);
        private static readonly TimeSpan RefusalWriteBudget = TimeSpan.FromSeconds(5);

        private readonly ITransport _transport;
        private readonly OutstandingRequests _requests;
        private readonly int _maxFrameBytes;
        private readonly TimeProvider _time;
        private readonly Action<Thread> _startActivity;
        private readonly Action _writerIdle;
        private readonly object _gate = new object();
        private long _wakes;
        private bool _started;
        private bool _setupPending;
        private bool _failed;
        private bool _admitting;
        private bool _stopRequested;
        private bool _joined;
        private CancellationTokenSource _source;
        private bool _cancelClaimed;
        private int _cancelling;
        private bool _disposeClaimed;
        private bool _disposed;
        private int _closing;
        private bool _closeAnswered;
        private Action<ChannelFrame, long> _onRequest;
        private Action<ConnectionLoss> _onLoss;
        private bool _lossReported;
        private Activity _reader;
        private Activity _dispatch;
        private Activity _writer;
        private bool _hasPending;
        private ChannelFrame _pendingFrame;
        private long _pendingReceipt;

        internal RunnerConnection(ITransport transport, OutstandingRequests requests, int maxFrameBytes, TimeProvider time)
            : this(transport, requests, maxFrameBytes, time, StartThread, null)
        {
        }

        // [Constraint] startActivity starts each created activity's thread; a throw is that activity's failed start,
        //   and a thread it did start before throwing stays this owner's work to join. writerIdle, when supplied,
        //   runs on the writer after it found the queue empty and before it decides to wait.
        internal RunnerConnection(ITransport transport, OutstandingRequests requests, int maxFrameBytes, TimeProvider time, Action<Thread> startActivity, Action writerIdle)
        {
            _transport = transport;
            _requests = requests;
            _maxFrameBytes = maxFrameBytes;
            _time = time;
            _startActivity = startActivity;
            _writerIdle = writerIdle;
        }

        public void NotifyReplyQueued()
        {
            lock (_gate)
            {
                _wakes++;
                Monitor.PulseAll(_gate);
            }
        }

        public ConnectionStart Start(Action<ChannelFrame, long> onRequest, Action<ConnectionLoss> onLoss)
        {
            if (onRequest == null) throw new ArgumentNullException(nameof(onRequest));
            if (onLoss == null) throw new ArgumentNullException(nameof(onLoss));
            lock (_gate)
            {
                if (_stopRequested) return ConnectionStart.Stopped;
                if (_started) return _failed ? ConnectionStart.Failed : ConnectionStart.AlreadyStarted;
                _started = true;
                _setupPending = true;
                _onRequest = onRequest;
                _onLoss = onLoss;
            }
            bool failed;
            try
            {
                var source = new CancellationTokenSource();
                var reader = new Activity(new Thread(Read) { IsBackground = true, Name = "Mega runner-connection reader" });
                var dispatch = new Activity(new Thread(Dispatch) { IsBackground = true, Name = "Mega runner-connection dispatch" });
                var writer = new Activity(new Thread(Write) { IsBackground = true, Name = "Mega runner-connection writer" });
                lock (_gate)
                {
                    _source = source;
                    _reader = reader;
                    _dispatch = dispatch;
                    _writer = writer;
                }
                failed = !Launch(reader) || !Launch(dispatch) || !Launch(writer);
            }
            catch (Exception)
            {
                failed = true;
            }
            lock (_gate)
            {
                while (Unpublished(_reader) || Unpublished(_dispatch) || Unpublished(_writer)) Monitor.Wait(_gate);
                _setupPending = false;
                if (failed) _failed = true;
                else if (!_stopRequested) _admitting = true;
                _wakes++;
                Monitor.PulseAll(_gate);
                if (_stopRequested) return ConnectionStart.Stopped;
                return failed ? ConnectionStart.Failed : ConnectionStart.Started;
            }
        }

        public ConnectionStop Stop(MonotonicCut cut, CancellationToken cancellation)
        {
            CancellationTokenSource cancel = null;
            lock (_gate)
            {
                if (_joined) return new ConnectionStop(true, ConnectionActivity.None);
                _stopRequested = true;
                _admitting = false;
                _wakes++;
                Monitor.PulseAll(_gate);
                if (_source != null && !_cancelClaimed)
                {
                    _cancelClaimed = true;
                    _cancelling++;
                    cancel = _source;
                }
                _closing++;
            }
            if (cancel != null)
            {
                try { cancel.Cancel(); }
                catch (Exception) { }
                lock (_gate)
                {
                    _cancelling--;
                    _wakes++;
                    Monitor.PulseAll(_gate);
                }
            }
            TransportCloseStatus closed = TransportCloseStatus.Acting;
            try { closed = _transport.Close(cut, cancellation); }
            catch (Exception) { }
            lock (_gate)
            {
                _closing--;
                if (closed == TransportCloseStatus.Closed) _closeAnswered = true;
                _wakes++;
                Monitor.PulseAll(_gate);
            }
            return Join(cut, cancellation);
        }

        // [Constraint] Waits within the caller's cut and token for everything Acting names, then disposes the source
        //   once. The caller's own activity (Stop from inside onRequest or onLoss) is reported, never awaited.
        private ConnectionStop Join(MonotonicCut cut, CancellationToken cancellation)
        {
            ITimer timer = null;
            CancellationTokenRegistration withdrawal = default(CancellationTokenRegistration);
            try
            {
                timer = _time.CreateTimer(Wake, null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
                if (cancellation.CanBeCanceled) withdrawal = cancellation.Register(Wake, null);
                Thread self = Thread.CurrentThread;
                while (true)
                {
                    long seen;
                    CancellationTokenSource dispose = null;
                    lock (_gate)
                    {
                        ConnectionActivity acting = Acting(self);
                        if (acting == ConnectionActivity.None)
                        {
                            ConnectionActivity own = Own(self);
                            if (own != ConnectionActivity.None) return new ConnectionStop(false, own);
                            if (_disposed)
                            {
                                _joined = true;
                                return new ConnectionStop(true, ConnectionActivity.None);
                            }
                            if (!_disposeClaimed)
                            {
                                _disposeClaimed = true;
                                if (_source == null)
                                {
                                    _disposed = true;
                                    continue;
                                }
                                else dispose = _source;
                            }
                        }
                        seen = _wakes;
                    }
                    if (dispose != null)
                    {
                        Dispose(dispose);
                        continue;
                    }
                    TimeSpan elapsed = _time.GetElapsedTime(cut.EntryTimestamp);
                    if (cut.Lapsed(elapsed) || cancellation.IsCancellationRequested)
                    {
                        lock (_gate)
                        {
                            ConnectionActivity acting = Acting(self);
                            if (acting == ConnectionActivity.None) acting = Own(self);
                            if (acting == ConnectionActivity.None && !_disposed) acting = ConnectionActivity.Cancellation;
                            if (acting == ConnectionActivity.None)
                            {
                                _joined = true;
                                return new ConnectionStop(true, ConnectionActivity.None);
                            }
                            return new ConnectionStop(false, acting);
                        }
                    }
                    timer.Change(MonotonicCut.ArmInterval(cut.Remaining(elapsed)), Timeout.InfiniteTimeSpan);
                    lock (_gate)
                    {
                        if (_wakes == seen) Monitor.Wait(_gate);
                    }
                }
            }
            finally
            {
                withdrawal.Dispose();
                if (timer != null) timer.Dispose();
            }
        }

        // [Constraint] A failed disposal leaves the claim released, so the source stays owed (Cancellation) and a
        //   later Stop disposes it again.
        private void Dispose(CancellationTokenSource source)
        {
            bool done = false;
            try
            {
                source.Dispose();
                done = true;
            }
            catch (Exception) { }
            lock (_gate)
            {
                if (done) _disposed = true;
                else _disposeClaimed = false;
                _wakes++;
                Monitor.PulseAll(_gate);
            }
        }

        // [Constraint] Under _gate: the first work that still acts, other than the caller's own activity.
        private ConnectionActivity Acting(Thread self)
        {
            if (_setupPending) return ConnectionActivity.Setup;
            if (Alive(_reader, self)) return ConnectionActivity.Reader;
            if (Alive(_dispatch, self)) return ConnectionActivity.Dispatch;
            if (Alive(_writer, self)) return ConnectionActivity.Writer;
            if (_cancelling > 0 || (_disposeClaimed && !_disposed)) return ConnectionActivity.Cancellation;
            if (_closing > 0 || !_closeAnswered) return ConnectionActivity.Transport;
            return ConnectionActivity.None;
        }

        private ConnectionActivity Own(Thread self)
        {
            if (Mine(_reader, self)) return ConnectionActivity.Reader;
            if (Mine(_dispatch, self)) return ConnectionActivity.Dispatch;
            if (Mine(_writer, self)) return ConnectionActivity.Writer;
            return ConnectionActivity.None;
        }

        private static bool Alive(Activity activity, Thread self)
        {
            return activity != null && activity.Launched && !activity.Ended && activity.Thread != self;
        }

        private static bool Mine(Activity activity, Thread self)
        {
            return activity != null && activity.Launched && !activity.Ended && activity.Thread == self;
        }

        private static bool Unpublished(Activity activity)
        {
            return activity != null && activity.Launched && !activity.Published && !activity.Ended;
        }

        private bool Launch(Activity activity)
        {
            lock (_gate) activity.Launched = true;
            try
            {
                _startActivity(activity.Thread);
                return true;
            }
            catch (Exception)
            {
                lock (_gate)
                {
                    if ((activity.Thread.ThreadState & ThreadState.Unstarted) != 0) activity.Launched = false;
                    _wakes++;
                    Monitor.PulseAll(_gate);
                }
                return false;
            }
        }

        private static void StartThread(Thread thread)
        {
            thread.Start();
        }

        // [Constraint] Publishes the activity's startup, then waits until Start opens admission (true) or setup ended
        //   without it, by failure or Stop (false).
        private bool AwaitAdmission(Activity activity, out CancellationToken token)
        {
            lock (_gate)
            {
                activity.Published = true;
                _wakes++;
                Monitor.PulseAll(_gate);
                while (!_admitting && !_stopRequested && _setupPending) Monitor.Wait(_gate);
                token = _admitting && !_stopRequested ? _source.Token : CancellationToken.None;
                return _admitting && !_stopRequested;
            }
        }

        private void End(Activity activity)
        {
            lock (_gate)
            {
                activity.Ended = true;
                _wakes++;
                Monitor.PulseAll(_gate);
            }
        }

        private void Read()
        {
            Activity activity;
            lock (_gate) activity = _reader;
            try
            {
                CancellationToken token;
                if (!AwaitAdmission(activity, out token)) return;
                while (true)
                {
                    TransportStatus status;
                    ChannelFrame frame = null;
                    try
                    {
                        TransportRead read = _transport.Read(_maxFrameBytes, new MonotonicCut(_time.GetTimestamp(), ReadWaitBudget), token);
                        status = read.Status;
                        if (status == TransportStatus.Done) frame = ChannelEnvelope.DecodeRequest(read.Frame);
                    }
                    catch (Exception)
                    {
                        status = TransportStatus.Disconnected;
                    }
                    long receipt = _time.GetTimestamp();
                    if (Stopping()) return;
                    if (status == TransportStatus.Expired) continue;
                    if (frame == null)
                    {
                        Lose(ConnectionLossKind.TransportLost, receipt);
                        return;
                    }
                    if (frame.Kind == ChannelFrameKind.Retire)
                    {
                        Lose(ConnectionLossKind.RetireFrame, receipt);
                        return;
                    }
                    RequestAdmission admission = _requests.Open(frame.RequestId, new MonotonicCut(receipt, RefusalWriteBudget));
                    if (admission == RequestAdmission.Full)
                    {
                        Lose(ConnectionLossKind.PeerOverrun, receipt);
                        return;
                    }
                    lock (_gate)
                    {
                        if (admission == RequestAdmission.Admitted)
                        {
                            _hasPending = true;
                            _pendingFrame = frame;
                            _pendingReceipt = receipt;
                        }
                        _wakes++;
                        Monitor.PulseAll(_gate);
                    }
                }
            }
            finally
            {
                End(activity);
            }
        }

        private void Dispatch()
        {
            Activity activity;
            lock (_gate) activity = _dispatch;
            try
            {
                CancellationToken token;
                if (!AwaitAdmission(activity, out token)) return;
                while (true)
                {
                    ChannelFrame frame;
                    long receipt;
                    Action<ChannelFrame, long> onRequest;
                    lock (_gate)
                    {
                        while (!_hasPending && !_stopRequested) Monitor.Wait(_gate);
                        if (_stopRequested) return;
                        frame = _pendingFrame;
                        receipt = _pendingReceipt;
                        _hasPending = false;
                        _pendingFrame = null;
                        onRequest = _onRequest;
                    }
                    if (!_requests.TryBeginDispatch(frame.RequestId)) continue;
                    try { onRequest(frame, receipt); }
                    catch (Exception) { }
                    finally { _requests.FinishDispatch(frame.RequestId); }
                }
            }
            finally
            {
                End(activity);
            }
        }

        private void Write()
        {
            Activity activity;
            lock (_gate) activity = _writer;
            try
            {
                CancellationToken token;
                if (!AwaitAdmission(activity, out token)) return;
                while (true)
                {
                    long seen;
                    lock (_gate)
                    {
                        if (_stopRequested) return;
                        seen = _wakes;
                    }
                    QueuedReply next;
                    if (_requests.TryDequeueSend(out next))
                    {
                        TransportStatus written;
                        try { written = _transport.Write(ChannelEnvelope.EncodeReply(next.Reply), next.Cut, token).Status; }
                        catch (Exception) { written = TransportStatus.Disconnected; }
                        _requests.RecordWrite(next.Reply.RequestId, written);
                        if (written == TransportStatus.Done || written == TransportStatus.Expired) continue;
                        Lose(ConnectionLossKind.WriteFailed, _time.GetTimestamp());
                        return;
                    }
                    if (_writerIdle != null) _writerIdle();
                    lock (_gate)
                    {
                        if (_wakes == seen && !_stopRequested) Monitor.Wait(_gate);
                    }
                }
            }
            finally
            {
                End(activity);
            }
        }

        private bool Stopping()
        {
            lock (_gate) return _stopRequested;
        }

        private void Lose(ConnectionLossKind kind, long receipt)
        {
            Action<ConnectionLoss> onLoss;
            lock (_gate)
            {
                if (_lossReported || _stopRequested) return;
                _lossReported = true;
                onLoss = _onLoss;
            }
            try { onLoss(new ConnectionLoss(kind, receipt)); }
            catch (Exception) { }
        }

        private void Wake(object state)
        {
            lock (_gate)
            {
                _wakes++;
                Monitor.PulseAll(_gate);
            }
        }

        // [Constraint] One activity's thread and its observed course: Launched from just before its start, unless that
        //   start throws while the thread is still unstarted; Published when it reached its own startup; Ended when its
        //   body has returned.
        private sealed class Activity
        {
            internal Activity(Thread thread)
            {
                Thread = thread;
            }

            internal readonly Thread Thread;
            internal bool Launched;
            internal bool Published;
            internal bool Ended;
        }
    }
}
