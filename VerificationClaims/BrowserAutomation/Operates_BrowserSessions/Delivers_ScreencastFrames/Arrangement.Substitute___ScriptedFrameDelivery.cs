//◆ Records starts/wakes/stops, scripts stop standing and can hold a wake inside ingress.
//◆ Best-known arts: scripted test double; deterministic callback rendezvous.
//◇ Minimal sufficiency: One held wake exposes acting-callback retirement without a scheduler model.
using System;
using System.Collections.Generic;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames;

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames
{
    //◆ Each Stop records whether the queue was already sealed when it was requested. A held wake waits at
    //◆  most RecordingFrameSink.HoldBound, and Dispose releases it.
    internal sealed class ScriptedFrameDelivery : IFrameDelivery, IDisposable
    {
        private static readonly TimeSpan WaitBound = TimeSpan.FromSeconds(10);
        private readonly FrameIngressQueue _queue;
        private readonly object _gate = new object();
        private readonly List<IFrameSink> _sinks = new List<IFrameSink>();
        private readonly ManualResetEventSlim _wakeEntered = new ManualResetEventSlim(false);
        private readonly ManualResetEventSlim _wakeRelease = new ManualResetEventSlim(true);
        private bool _holdWake;
        private int _wakes;
        private int _stops;
        private int _stopsBeforeSeal;

        internal ScriptedFrameDelivery(FrameIngressQueue queue) { _queue = queue; }

        internal FrameDeliveryStart StartAnswer { get; set; } = FrameDeliveryStart.Started;
        internal bool StopJoined { get; set; } = true;
        internal long StopDelivered { get; set; }
        internal long DeliveredSoFar { get; set; }

        internal IFrameSink[] Sinks { get { lock (_gate) return _sinks.ToArray(); } }
        internal int Wakes { get { lock (_gate) return _wakes; } }
        internal int Stops { get { lock (_gate) return _stops; } }
        internal int StopsBeforeSeal { get { lock (_gate) return _stopsBeforeSeal; } }

        internal void HoldNextWake()
        {
            lock (_gate)
            {
                _holdWake = true;
                _wakeEntered.Reset();
                _wakeRelease.Reset();
            }
        }

        internal bool AwaitHeldWake() { return _wakeEntered.Wait(WaitBound); }

        internal void ReleaseWake() { _wakeRelease.Set(); }

        //◆ when set, Start holds no sink and leaves by throwing, which is the shape the production loop's
        //◆  own operational failure has: it rolls its state back to terminal Stopped and rethrows, so nothing is
        //◆  started and the call does not answer. This is a scripted port throw and never an OS thread failure;
        //◆  a case using it establishes this stream's control flow, not that Thread.Start can fail.
        internal bool ThrowOnStart { get; set; }

        public FrameDeliveryStart Start(IFrameSink sink, FrameBounds bounds)
        {
            lock (_gate)
            {
                if (ThrowOnStart) throw new InvalidOperationException("scripted delivery start failure");
                _sinks.Add(sink);
                return StartAnswer;
            }
        }

        public void Notify()
        {
            bool hold;
            lock (_gate)
            {
                _wakes++;
                hold = _holdWake;
                _holdWake = false;
            }
            if (!hold) return;
            _wakeEntered.Set();
            _wakeRelease.Wait(RecordingFrameSink.HoldBound);
        }

        public FrameDeliveryStop Stop()
        {
            lock (_gate)
            {
                _stops++;
                if (!_queue.IsClosed) _stopsBeforeSeal++;
                return new FrameDeliveryStop(StopJoined, StopDelivered);
            }
        }

        public long ReadDelivered()
        {
            lock (_gate) return DeliveredSoFar;
        }

        public void Dispose() { _wakeRelease.Set(); }
    }
}
