//◆ Selects each cadence point's frame, decodes and delivers it without holding the queue lock, and joins on retirement.
//◆ Best-known arts: producer-consumer; timed wait on the existing activity; cooperative shutdown.
//◇ Minimal sufficiency: one delivery activity per stream; no decode thread, timer service or frame scheduler.
using System;
using System.Threading;

namespace Mega.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames
{
    //◆ Lifetime: one delivery activity per stream: Idle, Running after Start, Stopped once it has ended
    //◆  after a stop request (terminal); Stop only requests and reports, and the activity ends by itself after the
    //◆  drain. It waits on its own wake (Notify) or until the queue's next selection point, claims the one candidate
    //◆  the queue reports due, decodes exactly that sample outside the queue's State and admits it, then takes the
    //◆  selected frame and offers it to the sink outside that State, counting each offer and preserving its admitted
    //◆  Sequence and the image it was admitted on. A sample the cadence never selects is never decoded, here or
    //◆  anywhere. It samples and never repeats: each admitted Sequence is offered exactly once, nothing is re-timed,
    //◆  re-encoded or re-sized, and a quiet page's last repaint still reaches the sink at its own selection point
    //◆  (which the capture cutoff brings forward), with its own receipt as Source and no invented time. Loss facts
    //◆  remain in the queue's fixed summaries and are returned only after the final retirement join; no invented
    //◆  Degradation JPEG, reordered loss packet or double-counting. After the queue is fully closed it drains every
    //◆  admitted frame, then ends. No sink call remains after a joined Stop.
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

        //◆ the stop flag is read before each take and claim: the queue is sealed, with no waiting candidate
        //◆  and no acting claim, before Stop is requested, so an empty take and an empty claim after a seen request
        //◆  are final. A wake counted before them prevents a lost Notify.
        //◆ The wait bound is only a wake hint for the next selection point; eligibility itself is always
        //◆  decided again by the queue on its own clock, so an early or late wake selects nothing out of cadence.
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
                    FrameEvent due;
                    TimeSpan untilDue;
                    if (_queue.TryClaimDue(out due, out untilDue))
                    {
                        Select(due);
                        continue;
                    }
                    if (stopping) return;
                    lock (_gate)
                    {
                        if (_wakes != seen) continue;
                        if (untilDue > TimeSpan.Zero) Monitor.Wait(_gate, untilDue);
                        else Monitor.Wait(_gate);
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

        //◆ every claim this activity takes is answered, so a claim never withholds the queue's seal: a decode
        //◆  that fails unexpectedly admits no image, which is that sample's own disclosed Ingress loss, and the drain
        //◆  continues. Nothing is retried, because the cadence point was already spent on this sample.
        //◇ The same reason as a throwing sink offer below: one unusable sample cannot be allowed to strand
        //◇  retirement, and this activity is now the only caller that can resolve a claim.
        private void Select(FrameEvent claimed)
        {
            DecodedFrameSample sample;
            try
            {
                sample = EncodedFrameSample.Decoded(claimed.Encoded);
            }
            catch (Exception)
            {
                sample = null;
            }
            _queue.Admit(claimed, sample);
        }

        private static void Offer(IFrameSink sink, QueuedFrame queued)
        {
            FrameEvent frame = queued.Frame;
            DecodedFrameSample sample = queued.Sample;
            FrameOfferKind kind = frame.Kind == FrameEventKind.HeldFrame ? FrameOfferKind.HeldFrame : FrameOfferKind.Frame;
            try
            {
                sink.Offer(new FrameOffer(kind, frame.ExecutionId, frame.Session, sample.Image, sample.Width, sample.Height, frame.Source, queued.Sequence));
            }
            catch (Exception)
            {
            }
        }

        private enum Phase { Idle, Running, Stopped }
    }
}
