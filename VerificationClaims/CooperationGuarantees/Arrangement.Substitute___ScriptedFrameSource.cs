// ◆ A consumer-owned frame source for the capture box in a cooperation without a browser: it binds the sink StartFrames
//   supplies and, on one activity of its own, offers real JPEG frames to it at a fixed cadence, each sampled at the
//   real host's clock.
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
    //   here, so the frame owner's own bounds, losses and join stay its separate proofs. What it does keep is the
    //   contract the capture box depends on: the sink is called only between StartFrames and a Retired answer, never
    //   re-entrantly (one activity, joined before Retired is answered), each offer carries the next Sequence, the
    //   admitted mark covers it before the sink is called, and each frame's sample point is the host's own clock
    //   reading in the convention FrameOffer states (SourceKnown, SourceTick = ReceiptTick, Point). A sink answer other
    //   than Accepted is kept and offered nothing further for that frame. An activity that does not join within the
    //   bound is answered Owed(Delivery), never Retired.
    internal sealed class ScriptedFrameSource : IFrameStreamControl
    {
        private static readonly TimeSpan JoinBound = TimeSpan.FromSeconds(10);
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
            Thread activity;
            lock (_gate)
            {
                _stop = true;
                activity = _activity;
                Monitor.PulseAll(_gate);
            }
            if (activity != null && !activity.Join(JoinBound))
            {
                lock (_gate) return new FrameRetireAnswer(FrameRetireStatus.Owed, _admitted, 0, FrameOwedStage.Delivery, ImmutableArray<FrameLoss>.Empty);
            }
            lock (_gate)
            {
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
                    var sample = new ObservationTime(at.ClockDomain, true, at.ReceiptTick, at.ReceiptTick, Disposition.Unavailable, default(DateTimeOffset), default(DateTimeOffset), TimeShape.Point, at.Precision);
                    byte[] jpeg = _frame(index++);
                    long sequence;
                    IFrameSink sink;
                    string executionId;
                    lock (_gate)
                    {
                        if (_stop) return;
                        sequence = ++_admitted;
                        sink = _sink;
                        executionId = _binding.ExecutionId;
                    }
                    SinkAnswer answer = sink.Offer(new FrameOffer(FrameOfferKind.Frame, executionId, null, ImmutableArray.Create(jpeg), _width, _height, sample, sequence));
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
                lock (_gate) _failure = failure;
            }
        }
    }
}
