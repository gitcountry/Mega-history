//◆ Scope: Supply associated test clocks, record delivery calls and hold a wake inside ingress.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Observes_HostMachine;

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames
{
    //◆ Scope: Associate the supplied test clock with its actual persisted receipt domain; offer no host observations.
    internal sealed class FrameClockObservation : IHostObservation
    {
        private readonly TimeProvider _time;
        private readonly string _domain;
        internal Action DuringRead { get; set; }
        internal FrameClockObservation(TimeProvider time, string domain = FrameSamples.Domain)
        {
            _time = time;
            _domain = domain;
        }
        public ClockReading ReadClock()
        {
            if (DuringRead != null) DuringRead();
            if (_domain == null) return null;
            long raw = _time.GetTimestamp();
            long tick = ObservedDuration.ToPersistedUnits(raw, _time.TimestampFrequency);
            return new ClockReading(raw, new ObservationTime(_domain, false, 0, tick, Disposition.Unavailable,
                default(DateTimeOffset), default(DateTimeOffset), TimeShape.Point, TimeSpan.FromTicks(1)));
        }
        public ObserveProcessesResult ObserveProcesses(ObserveProcessesRequest request, CancellationToken cancellation)
        {
            throw new InvalidOperationException("this arrangement supplies only clock readings");
        }
        public MachineSampleResult SampleMachine(MachineSampleRequest request, CancellationToken cancellation)
        {
            throw new InvalidOperationException("this arrangement supplies only clock readings");
        }
    }

    //◆ Scope: Advance a raw 3 kHz cadence clock from a nonzero origin without timer activity.
    internal sealed class FrameCadenceClock : TimeProvider
    {
        private long _timestamp = 3000;
        public override long TimestampFrequency { get { return 3000; } }
        public override long GetTimestamp() { return _timestamp; }
        internal void AdvanceMilliseconds(int milliseconds) { _timestamp += milliseconds * 3L; }
    }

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

        public FrameDeliveryStart Start(IFrameSink sink)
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
