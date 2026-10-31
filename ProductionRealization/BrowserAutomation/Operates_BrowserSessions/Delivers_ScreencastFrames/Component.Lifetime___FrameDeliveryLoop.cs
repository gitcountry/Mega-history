//◆ Delivers admitted frames without holding the queue lock and joins on retirement.
//◆ Best-known arts: producer-consumer; cooperative shutdown.
//◇ Minimal sufficiency: one delivery activity per stream; no thread pool per frame.
using System;
using System.Threading;

namespace Mega.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames
{
    //◆ Lifetime: one delivery activity per stream: Idle, Running after Start, Stopped once it has ended
    //◆  after a stop request (terminal); Stop only requests and reports, and the activity ends by itself after the
    //◆  drain. It waits on its own wake (Notify), takes one frame from the received queue State and offers it to
    //◆  the sink outside that State, counting each offer and preserves its admitted Sequence. Loss facts remain in the
    //◆  queue's fixed summaries and are returned only after the final retirement join; no invented Degradation JPEG,
    //◆  reordered loss packet or double-counting. After the queue is fully closed it drains every admitted frame, then
    //◆  ends. No sink call remains after a joined Stop.
    //◆ A Stop on Idle ends it at once with no activity. Joined is read from the activity's own end and a
    //◆  nonblocking Thread.Join(0), never from the request flag. A sink call that throws counts as offered and the
    //◆  drain continues, so one faulty sink call cannot strand retirement.
    internal sealed class FrameDeliveryLoop : IFrameDelivery
    {
        private readonly FrameIngressQueue _queue;
        private readonly object _gate = new object();
        private Phase _phase = Phase.Idle;
        private bool _stopRequested;
        private bool _ended;
        private long _wakes;
        private long _delivered;
        private Thread _activity;

        internal FrameDeliveryLoop(FrameIngressQueue queue)
        {
            if (queue == null) throw new ArgumentNullException(nameof(queue));
            _queue = queue;
        }

        public FrameDeliveryStart Start(IFrameSink sink, FrameBounds bounds)
        {
            if (sink == null) throw new ArgumentNullException(nameof(sink));
            Thread activity;
            lock (_gate)
            {
                if (_phase == Phase.Stopped) return Joined() ? FrameDeliveryStart.Stopped : FrameDeliveryStart.AlreadyStarted;
                if (_phase == Phase.Running) return FrameDeliveryStart.AlreadyStarted;
                activity = new Thread(() => Run(sink)) { IsBackground = true, Name = "Mega screencast frame delivery" };
                _activity = activity;
                _phase = Phase.Running;
            }
            try
            {
                activity.Start();
            }
            catch (Exception)
            {
                lock (_gate)
                {
                    _activity = null;
                    _ended = true;
                    _phase = Phase.Stopped;
                    Monitor.PulseAll(_gate);
                }
                throw;
            }
            return FrameDeliveryStart.Started;
        }

        public void Notify()
        {
            lock (_gate)
            {
                _wakes++;
                Monitor.PulseAll(_gate);
            }
        }

        public FrameDeliveryStop Stop()
        {
            lock (_gate)
            {
                if (_phase == Phase.Idle)
                {
                    _phase = Phase.Stopped;
                    _ended = true;
                }
                else if (!_stopRequested)
                {
                    _stopRequested = true;
                    _wakes++;
                    Monitor.PulseAll(_gate);
                }
                return new FrameDeliveryStop(Joined(), _delivered);
            }
        }

        public long ReadDelivered()
        {
            lock (_gate) return _delivered;
        }

        //◆ under the gate: the activity ended and its thread has exited (or none was started).
        private bool Joined()
        {
            return _ended && (_activity == null || _activity.Join(0));
        }

        //◆ the stop flag is read before each take: the queue is closed before Stop is requested, so an
        //◆  empty take after a seen request is final. A wake counted before the take prevents a lost Notify.
        private void Run(IFrameSink sink)
        {
            try
            {
                while (true)
                {
                    long seen;
                    bool stopping;
                    lock (_gate)
                    {
                        seen = _wakes;
                        stopping = _stopRequested;
                    }
                    QueuedFrame next;
                    if (_queue.TryTake(out next))
                    {
                        Offer(sink, next);
                        lock (_gate) _delivered++;
                        continue;
                    }
                    if (stopping) return;
                    lock (_gate)
                    {
                        if (_wakes == seen) Monitor.Wait(_gate);
                    }
                }
            }
            finally
            {
                lock (_gate)
                {
                    _ended = true;
                    _phase = Phase.Stopped;
                    Monitor.PulseAll(_gate);
                }
            }
        }

        private static void Offer(IFrameSink sink, QueuedFrame queued)
        {
            FrameEvent frame = queued.Frame;
            FrameOfferKind kind = frame.Kind == FrameEventKind.HeldFrame ? FrameOfferKind.HeldFrame : FrameOfferKind.Frame;
            try
            {
                sink.Offer(new FrameOffer(kind, frame.ExecutionId, frame.Session, frame.Jpeg, frame.Width, frame.Height, frame.Source, queued.Sequence));
            }
            catch (Exception)
            {
            }
        }

        private enum Phase { Idle, Running, Stopped }
    }
}
