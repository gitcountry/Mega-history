// ◆ A consumer-owned frame source for the capture box in a cooperation without a browser: it binds the sink StartFrames
//   supplies and, on one activity of its own, offers real JPEG frames to it at a fixed cadence, each stamped as the
//   real Chrome provider stamps one.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Observes_HostMachine;

namespace Mega.Tests.CooperationGuarantees
{
    // [Constraint] Not the browser provider: no screencast, callback queue or delivery thread of the frame owner exists
    //   here, so the frame owner's own bounds and losses stay its separate proof. What it keeps is the contract the
    //   capture box depends on: the sink is called only between StartFrames and a Retired answer, never re-entrantly
    //   (one activity, joined before Retired is answered), each offer carries the next Sequence and the admitted mark
    //   covers it before the sink is called.
    // [Constraint] The stamp is the provider's own tuple (ChromeProvider): the host's producing clock domain, no source
    //   time (SourceKnown false, SourceTick 0), the host reading as the receipt, an observed UTC bracket standing for
    //   the page's own timestamp, a point, and a session. Capture alone derives the represented sample point from it
    //   (SampleWindows.SamplePoint); this source never does, so a capture that forgot to would lose its frames here.
    // [Constraint] RetireFrames is a nonblocking request and status as the contract says: the first call latches the
    //   stop and answers at once, Owed(Delivery) while the activity has not finished and Retired from a later call once
    //   it has, the admitted mark and no loss summaries. A sink answer other than Accepted is counted and offered
    //   nothing further for that frame.
    internal sealed class ScriptedFrameSource : IFrameStreamControl
    {
        private readonly object _gate = new object();
        private readonly IHostObservation _host;
        private readonly Func<int, byte[]> _frame;
        private readonly int _width, _height;
        private readonly TimeSpan _cadence;
        private IFrameSink _sink;
        private ExecutionBinding _binding;
        private Thread _activity;
        private bool _stop;
        private bool _retired;
        private long _admitted;
        private int _notAccepted;
        private Exception _failure;
        private long _holdSequence;
        private bool _offerHeld, _releaseHeld;

        internal ScriptedFrameSource(IHostObservation host, Func<int, byte[]> frame, int width, int height, TimeSpan cadence)
        {
            _host = host;
            _frame = frame;
            _width = width;
            _height = height;
            _cadence = cadence;
        }

        internal int Offered { get { lock (_gate) return (int)_admitted; } }
        internal int NotAccepted { get { lock (_gate) return _notAccepted; } }
        internal Exception Failure { get { lock (_gate) return _failure; } }

        // [Constraint] A case may hold one already-admitted offer before its sink call. This preserves the actual
        //   admitted-before-processed ordering; release or source retirement lets that same offer finish.
        internal long HoldAfterOffers(int count)
        {
            lock (_gate)
            {
                if (count < 1 || _holdSequence != 0) throw new InvalidOperationException("offer hold is not fresh");
                _holdSequence = _admitted + count;
                _offerHeld = _releaseHeld = false;
                return _holdSequence;
            }
        }

        internal bool AwaitHeldOffer(TimeSpan bound)
        {
            var elapsed = System.Diagnostics.Stopwatch.StartNew();
            lock (_gate)
            {
                while (!_offerHeld && _failure == null)
                {
                    TimeSpan remaining = bound - elapsed.Elapsed;
                    if (remaining <= TimeSpan.Zero) return false;
                    Monitor.Wait(_gate, remaining);
                }
                return _offerHeld;
            }
        }

        internal void ReleaseHeldOffer()
        {
            lock (_gate)
            {
                if (_releaseHeld) return;
                _releaseHeld = true;
                if (_offerHeld) Monitor.PulseAll(_gate);
            }
        }

        public FrameControlAnswer StartFrames(StartFramesRequest request, IFrameSink sink, CancellationToken cancellation)
        {
            lock (_gate)
            {
                if (_retired || _sink != null) return new FrameControlAnswer(FrameControlStatus.Refused, BrowserRefusal.Invalid);
                _sink = sink;
                _binding = request.Binding;
                _activity = new Thread(Offer) { IsBackground = true, Name = "Mega cooperation frame source" };
                _activity.Start();
                return new FrameControlAnswer(FrameControlStatus.Started, BrowserRefusal.None);
            }
        }

        public long ReadAdmitted(ExecutionBinding binding)
        {
            lock (_gate) return _binding != null && string.Equals(_binding.ExecutionId, binding.ExecutionId, StringComparison.OrdinalIgnoreCase) ? _admitted : 0;
        }

        public FrameRetireAnswer RetireFrames(RetireFramesRequest request)
        {
            lock (_gate)
            {
                _stop = true;
                Monitor.PulseAll(_gate);
                if (_activity != null && _activity.IsAlive) return new FrameRetireAnswer(FrameRetireStatus.Owed, _admitted, 0, FrameOwedStage.Delivery, ImmutableArray<FrameLoss>.Empty);
                _retired = true;
                return new FrameRetireAnswer(FrameRetireStatus.Retired, _admitted, 0, FrameOwedStage.None, ImmutableArray<FrameLoss>.Empty);
            }
        }

        private void Offer()
        {
            try
            {
                int index = 0;
                while (true)
                {
                    lock (_gate)
                    {
                        if (_stop) return;
                    }
                    ClockReading reading = _host.ReadClock();
                    if (reading == null || reading.Observed == null) throw new InvalidOperationException("the real host supplied no clock observation for a frame");
                    ObservationTime at = reading.Observed;
                    DateTimeOffset page = DateTimeOffset.UtcNow;
                    var stamp = new ObservationTime(at.ClockDomain, false, 0, at.ReceiptTick, Disposition.Observed, page, page, TimeShape.Point, at.Precision);
                    byte[] jpeg = _frame(index++);
                    long sequence;
                    IFrameSink sink;
                    ExecutionBinding binding;
                    lock (_gate)
                    {
                        if (_stop) return;
                        sequence = ++_admitted;
                        sink = _sink;
                        binding = _binding;
                        if (sequence == _holdSequence)
                        {
                            _offerHeld = true;
                            Monitor.PulseAll(_gate);
                            while (!_releaseHeld && !_stop) Monitor.Wait(_gate);
                            _offerHeld = false;
                            _holdSequence = 0;
                        }
                    }
                    var session = new SessionRef(binding.ExecutionId, "cooperation-session", 1);
                    SinkAnswer answer = sink.Offer(new FrameOffer(FrameOfferKind.Frame, binding.ExecutionId, session, ImmutableArray.Create(jpeg), _width, _height, stamp, sequence));
                    lock (_gate)
                    {
                        if (answer != SinkAnswer.Accepted) _notAccepted++;
                        if (_stop) return;
                        Monitor.Wait(_gate, _cadence);
                    }
                }
            }
            catch (Exception failure)
            {
                lock (_gate) { _failure = failure; Monitor.PulseAll(_gate); }
            }
        }
    }
}
