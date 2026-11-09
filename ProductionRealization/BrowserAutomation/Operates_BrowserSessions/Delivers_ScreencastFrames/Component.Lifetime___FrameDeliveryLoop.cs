//◆ Scope:        Select, decode and offer due frames outside the queue gate; join on retirement.
//◆ Best-known arts: producer-consumer; timed wait on the existing activity; cooperative shutdown.
//◇ Minimal sufficiency: one delivery activity per stream; no decode thread, timer service or frame scheduler.
using System;
using System.Threading;

namespace Mega.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames
{
    //◆ Invariant:    One owned activity per stream. Decode only a claimed candidate outside the queue gate. Offer its
    //◆               admitted sequence once with original sample receipt, even if the sink throws. A cutoff makes the
    //◆               quiet page’s final eligible repaint due without a synthetic repeat.
    //◆ Meaning:
    //◆   From:       Joined Stop
    //◆   Warrants:   An idle stop needs no thread. A running stop drains the sealed queue and establishes thread exit
    //◆               with nonblocking Join(0).
    //◆   Excludes:   The stop flag as proof of completion. Loss summaries remain with the queue.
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

        private bool Joined()
        {
            return _ended && (_activity == null || _activity.Join(0));
        }

        //◆ Invariant:    Stop follows queue sealing with no pending selection. An empty take and claim after Stop are
        //◆               final; consume a prior wake to avoid losing it. The wait is a hint and queue time decides
        //◆               actual selection.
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

        //◆ Duty:
        //◆   Actor:      Delivery activity
        //◆   Do:         Answer every claim, including a failed decode, so the queue can seal. Unusable images disclose
        //◆               ingress loss and spend that cadence point; no retry.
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
