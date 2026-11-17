//◆ Scope: Record delivery calls, script stop standing and hold a wake inside ingress.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames;

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames
{
    //◆ Invariant:    Each Stop records whether the queue was sealed. Held wake is watchdog bounded and released by
    //◆               Dispose.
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
        private int _actingWakes;
        private bool _holdTimedOut;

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

        //◆ Scope:
        //◆   Covers:     Scripted Start throw with no retained sink, matching the stream-visible failure shape.
        //◆   Excludes:   An OS thread-start failure. The real loop separately owns rollback to terminal Stopped.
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
                _actingWakes++;
                hold = _holdWake;
                _holdWake = false;
            }
            try
            {
                if (!hold) return;
                _wakeEntered.Set();
                if (!_wakeRelease.Wait(RecordingFrameSink.HoldBound))
                    lock (_gate) _holdTimedOut = true;
            }
            finally
            {
                lock (_gate) { _actingWakes--; Monitor.PulseAll(_gate); }
            }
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

        public void Dispose()
        {
            _wakeRelease.Set();
            var elapsed = Stopwatch.StartNew();
            lock (_gate)
            {
                while (_actingWakes != 0)
                {
                    TimeSpan left = WaitBound - elapsed.Elapsed;
                    if (left <= TimeSpan.Zero) throw new InvalidOperationException("the delivery wake did not return during cleanup");
                    Monitor.Wait(_gate, left);
                }
                if (_holdTimedOut) throw new InvalidOperationException("the held delivery wake reached its watchdog without release");
            }
        }
    }
}
