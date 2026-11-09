//◆ Scope: Owns the connection's reader, single dispatch, reply writer and their join.
//◆ Best-known arts: structured concurrency; bounded queues.
//◇ Minimal sufficiency: one accepted connection; no worker per request.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests
{
    //◇ JustifyNonobviousChoice:
    //◇   Choice:     Separate reader, serial dispatcher and sole writer.
    //◇   Because:    A blocked dispatch cannot hide channel loss, and replies never compete in transport writes.
    //◆ Invariant:    Track setup, source cancellation, transport operations and disposal without holding the memory
    //◆               lock across them. Disposal that fails or still acts remains owed.
    //◆ BoundInference:
    //◆   From:       An expired read wait, request timeout or expired reply write.
    //◆   Warrants:   No definitive channel loss from that observation. The transport can resume a held read.
    //◆ Duty:
    //◆   When:       The reader sees an over-bound, undecodable or ended transport, or the writer fails.
    //◆   Actor:      Connection.
    //◆   Do:         Report TransportLost or WriteFailed as applicable while Stop has not been asked. Give each Busy
    //◆               refusal its own receipt-based write budget.
    //◇ JustifyNonobviousChoice:
    //◇   Choice:     Read the wake generation before looking for the next write and wait only while it is unchanged.
    //◇   Because:    A wake between an empty-queue observation and waiting then cannot be lost. Queued answers,
    //◇               refusals and Stop wake the writer without polling.
    //◆ Invariant:    Contain exceptions from onRequest and onLoss. An unanswered request keeps its admission.
    //◆               Later requests receive Busy until the answer is taken and dispatch joins, or the channel ends.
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

        //◆ Invariant:    A thread that started before the starter threw still belongs to this owner's join. The
        //◆               optional writerIdle callback runs after an empty queue observation and before the wait
        //◆               decision.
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

        //◆ Duty:
        //◆   Actor:      Connection stop.
        //◆   Do:         Wait within the caller's cut and token for named acting work, then dispose the source. Report
        //◆               the caller's own callback activity without waiting for it.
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

        //◆ Invariant:    Failed disposal releases the claim but leaves Cancellation owed. A later Stop may attempt
        //◆               disposal again.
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

        //◆ Precondition: Hold _gate while identifying the first acting work other than the caller's own activity.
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

        //◆ Invariant:    Publish activity startup, then wait until Start admits it or setup ends by failure or Stop.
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

        //◆ BoundInference:
        //◆   From:       An activity's startup standing.
        //◆   Warrants:   Launched records the start attempt unless it throws while still unstarted. Published means the
        //◆               body reached startup. Ended means its body returned.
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
