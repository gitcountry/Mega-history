//◆ Scope: Record offers and hold, fault or probe one call.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames
{
    //◆ Invariant:    A held offer is bounded by HoldBound and released by Dispose. Track simultaneous offers to observe
    //◆               overlap.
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
        private bool _holdTimedOut;

        internal SinkAnswer Answer { get; set; } = SinkAnswer.Accepted;

        //◆ Invariant:    The probe runs once inside the next offer on the delivery thread.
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

        //◆ Invariant:    The configured one-based offer throws after it is recorded.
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
                if (hold && !_release.Wait(HoldBound))
                    lock (_gate) _holdTimedOut = true;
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

        //◆ BoundInference:
        //◆   From:       AwaitOffers returns true
        //◆   Warrants:   At least the requested number of offers entered.
        //◆   LeavesOpen: Whether the offers completed.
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

        public void Dispose()
        {
            _release.Set();
            var elapsed = Stopwatch.StartNew();
            lock (_gate)
            {
                while (_acting != 0)
                {
                    TimeSpan left = WaitBound - elapsed.Elapsed;
                    if (left <= TimeSpan.Zero) throw new InvalidOperationException("the sink's acting offer did not return during cleanup");
                    Monitor.Wait(_gate, left);
                }
                if (_holdTimedOut) throw new InvalidOperationException("the held sink offer reached its watchdog without release");
            }
        }
    }
}
