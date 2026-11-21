//◆ Scope: Bind ingress and retire delivery after callbacks and admitted work join.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Observes_HostMachine;

namespace Mega.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames
{
    //◆ Invariant:    IFrameIngress owns callback reservation and admission. Notify delivery only on a buffered
    //◆               candidate. The last reservation or callback can advance sealing without another RetireFrames
    //◆               request.
    //◆ Duty:
    //◆   Actor:      Stream
    //◆   Do:         Validate bindings, sink and frame terms before elapsed/cancellation. Bind before starting
    //◆               delivery; only Started activates ingress. A failed start leaves its binding closed to admission
    //◆               until retirement.
    //◆ BoundInference:
    //◆   From:       Delivered
    //◆   Warrants:   Completed sink offer attempts including throws, nondecreasing while Owed and final on Retired. The
    //◆               count is independent of stored evidence, coverage, a stop request and join.
    //◆ Invariant:    Queue.BeginClosing validates the IFrameStreamControl binding atomically before mutation.
    internal sealed class ScreencastFrameStream : IFrameStreamControl, IFrameIngress, IFrameSubscription
    {
        private readonly FrameIngressQueue _queue;
        private readonly IFrameDelivery _delivery;
        private readonly TimeProvider _time;
        private readonly IHostObservation _observation;

        internal ScreencastFrameStream(FrameIngressQueue queue, IFrameDelivery delivery, TimeProvider time, IHostObservation observation)
        {
            if (queue == null) throw new ArgumentNullException(nameof(queue));
            if (delivery == null) throw new ArgumentNullException(nameof(delivery));
            if (time == null) throw new ArgumentNullException(nameof(time));
            if (observation == null) throw new ArgumentNullException(nameof(observation));
            _queue = queue;
            _delivery = delivery;
            _time = time;
            _observation = observation;
        }

        public FrameControlAnswer StartFrames(StartFramesRequest request, IFrameSink sink, CancellationToken cancellation)
        {
            if (request == null || sink == null || !Valid(request.Binding) || !Valid(request.Bounds)) return Refused(BrowserRefusal.Invalid);
            MonotonicCut cut = request.Cut;
            CutEnd end = cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
            if (end == CutEnd.Expired) return new FrameControlAnswer(FrameControlStatus.Expired, BrowserRefusal.None);
            if (end == CutEnd.Withdrawn) return new FrameControlAnswer(FrameControlStatus.Cancelled, BrowserRefusal.None);
            ClockReading reading = null;
            try { reading = _observation.ReadClock(); }
            catch (Exception) { }
            end = cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
            if (end == CutEnd.Expired) return new FrameControlAnswer(FrameControlStatus.Expired, BrowserRefusal.None);
            if (end == CutEnd.Withdrawn) return new FrameControlAnswer(FrameControlStatus.Cancelled, BrowserRefusal.None);
            BindAnswer bound = _queue.Bind(request.Binding, request.Bounds, reading?.Observed?.ClockDomain);
            if (bound == BindAnswer.Closed) return Refused(BrowserRefusal.SessionClosed);
            if (bound == BindAnswer.AlreadyBound) return Refused(BrowserRefusal.ActiveSessionExists);
            if (bound == BindAnswer.OtherExecution) return Refused(BrowserRefusal.Foreign);
            FrameDeliveryStart started = _delivery.Start(sink);
            if (started == FrameDeliveryStart.Stopped) return Refused(BrowserRefusal.SessionClosed);
            if (started == FrameDeliveryStart.AlreadyStarted) return Refused(BrowserRefusal.ActiveSessionExists);
            _queue.Activate();
            return new FrameControlAnswer(FrameControlStatus.Started, BrowserRefusal.None);
        }

        public FrameRetireAnswer RetireFrames(RetireFramesRequest request)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            if (request.CaptureCutoff == null) throw new ArgumentException("RetireFrames needs its capture cutoff", nameof(request));
            if (!Valid(request.Binding)) throw new ArgumentException("RetireFrames needs a well-formed execution binding", nameof(request));
            if (!_queue.BeginClosing(request.Binding, request.CaptureCutoff)) throw new ArgumentException("RetireFrames names another execution binding than the bound one", nameof(request));
            _delivery.Notify();
            _queue.Close();
            if (!_queue.IsClosed)
                return new FrameRetireAnswer(FrameRetireStatus.Owed, _delivery.ReadDelivered(), _queue.Discarded,
                    ProviderActing() ? FrameOwedStage.Callbacks : FrameOwedStage.Delivery, default(ImmutableArray<FrameLoss>));
            FrameDeliveryStop stop = _delivery.Stop();
            if (!stop.Joined) return new FrameRetireAnswer(FrameRetireStatus.Owed, stop.Delivered, _queue.Discarded, FrameOwedStage.Delivery, default(ImmutableArray<FrameLoss>));
            return new FrameRetireAnswer(FrameRetireStatus.Retired, stop.Delivered, _queue.Discarded, FrameOwedStage.None, _queue.Losses());
        }

        public FrameAdmissionSnapshot ReadAdmission(ExecutionBinding binding)
        {
            return _queue.AdmissionFor(binding);
        }

        public void BeginArrival() { _queue.EnterCallback(); }

        public void EndArrival()
        {
            _queue.ExitCallback();
            Settle();
        }

        public bool TryReadFirstFrameActivity(ExecutionBinding binding, out ObservationTime first)
        {
            return _queue.TryReadFirstFrameActivity(binding, out first);
        }

        public bool BeginSubscription()
        {
            return _queue.BeginSubscription();
        }

        public void EndSubscription()
        {
            _queue.EndSubscription();
            Settle();
        }

        public IngressAnswer Enqueue(FrameEvent frame)
        {
            if (frame == null) throw new ArgumentNullException(nameof(frame));
            _queue.EnterCallback();
            try
            {
                IngressAnswer answer = _queue.TryEnqueue(frame);
                if (answer == IngressAnswer.Buffered) _delivery.Notify();
                return answer;
            }
            finally
            {
                _queue.ExitCallback();
                Settle();
            }
        }

        public FrameSubscriptionReading Read(string executionId)
        {
            return _queue.Reading(executionId);
        }

        //◆ Duty:
        //◆   Actor:      Stream
        //◆   Do:         Request delivery stop in the call that seals the queue at provider quiescence.
        private void Settle()
        {
            if (_queue.Close()) _delivery.Stop();
        }

        //◆ BoundInference:
        //◆   From:       Provider work owed
        //◆   Warrants:   A subscription/setup reservation or ingress callback still acts. Waiting candidate or acting
        //◆               selection is delivery work.
        private bool ProviderActing()
        {
            return _queue.SubscriptionsActing != 0 || _queue.CallbacksActing != 0;
        }

        private static FrameControlAnswer Refused(BrowserRefusal refusal)
        {
            return new FrameControlAnswer(FrameControlStatus.Refused, refusal);
        }

        private static bool Valid(ExecutionBinding binding)
        {
            return binding != null && binding.Root != null && !string.IsNullOrEmpty(binding.Root.Identity)
                && ExecutionIdentity.IsAsciiExecutionId(binding.ExecutionId);
        }

        private static bool Valid(FrameBounds bounds)
        {
            return bounds != null && bounds.MaxBytes > 0 && bounds.MaxWidth > 0 && bounds.MaxHeight > 0 && bounds.Cadence > TimeSpan.Zero &&
                bounds.JpegQuality >= 1 && bounds.JpegQuality <= 100;
        }
    }
}
