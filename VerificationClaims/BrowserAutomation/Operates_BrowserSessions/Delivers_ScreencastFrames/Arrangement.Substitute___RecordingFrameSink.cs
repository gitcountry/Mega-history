//◆ Records offers and can hold, fault or probe inside one offer.
//◆ Best-known arts: recording test double; deterministic rendezvous.
//◇ Minimal sufficiency: One consumer port avoids image processing or a second delivery queue.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames
{
    //◆ A held offer waits at most HoldBound, and Dispose releases it, so a failed case never strands the
    //◆  delivery thread. Concurrency is counted to observe that offers never overlap.
    internal sealed class RecordingFrameSink : IFrameSink, IDisposable
    {
        internal static readonly TimeSpan HoldBound = TimeSpan.FromSeconds(30);
        private static readonly TimeSpan WaitBound = TimeSpan.FromSeconds(10);
        private readonly object _gate = new object();
        private readonly List<FrameOffer> _offers = new List<FrameOffer>();
        private readonly ManualResetEventSlim _release = new ManualResetEventSlim(true);
        private int _acting;
        private int _mostActing;
        private bool _holdNext;
        private int _faultOn;

        internal SinkAnswer Answer { get; set; } = SinkAnswer.Accepted;

        //◆ runs inside the next offer only, on the delivery thread.
        internal Action DuringNextOffer { get; set; }

        internal int MostActing { get { lock (_gate) return _mostActing; } }

        internal FrameOffer[] Offers { get { lock (_gate) return _offers.ToArray(); } }

        internal void HoldNext()
        {
            lock (_gate)
            {
                _holdNext = true;
                _release.Reset();
            }
        }

        internal void Release() { _release.Set(); }

        //◆ the n-th offer (1-based) throws after it was recorded.
        internal void FaultOn(int offer) { lock (_gate) _faultOn = offer; }

        public SinkAnswer Offer(FrameOffer offer)
        {
            bool hold;
            int number;
            Action during;
            lock (_gate)
            {
                _acting++;
                if (_acting > _mostActing) _mostActing = _acting;
                _offers.Add(offer);
                number = _offers.Count;
                hold = _holdNext;
                _holdNext = false;
                during = DuringNextOffer;
                DuringNextOffer = null;
                Monitor.PulseAll(_gate);
            }
            try
            {
                if (during != null) during();
                if (hold) _release.Wait(HoldBound);
                if (number == _faultOn) throw new InvalidOperationException("scripted sink fault");
                return Answer;
            }
            finally
            {
                lock (_gate)
                {
                    _acting--;
                    Monitor.PulseAll(_gate);
                }
            }
        }

        //◆ true once at least `count` offers have entered the sink, within the wait bound.
        internal bool AwaitOffers(int count)
        {
            var elapsed = Stopwatch.StartNew();
            lock (_gate)
            {
                while (_offers.Count < count)
                {
                    TimeSpan left = WaitBound - elapsed.Elapsed;
                    if (left <= TimeSpan.Zero) return false;
                    Monitor.Wait(_gate, left);
                }
                return true;
            }
        }

        public void Dispose() { _release.Set(); }
    }
}
