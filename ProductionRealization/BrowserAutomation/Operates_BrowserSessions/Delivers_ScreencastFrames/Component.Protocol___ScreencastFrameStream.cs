//◆ Binds ingress and retires frame delivery after in-flight callbacks join.
//◆ Best-known arts: explicit lifecycle; producer-consumer separation.
//◇ Minimal sufficiency: one received queue and delivery owner; no duplicate frame pipeline.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;

namespace Mega.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames
{
    //◆ Protocol: callbacks reserve through BeginSubscription before SDK registration; late setup stays
    //◆  reserved until joined EndSubscription. Enqueue brackets the ingress call, checks exact bound execution, merges
    //◆  loss reports without a JPEG slot and wakes delivery only when a candidate was buffered, so the activity
    //◆  decides that candidate's selection point; no decode, sink call or blocking work on the callback. Start binds
    //◆  once and starts one delivery; another binding or any start after closing is refused.
    //◆  RetireFrames latches CaptureCutoff, closes subscription admission and marks retirement requested, retaining
    //◆  every already admitted frame for delivery and waking the activity for the last pending selection, then returns
    //◆  at once: it never waits for a reservation, callback, selection or delivery. Owed(Callbacks) while any provider
    //◆  subscription/setup or ingress callback remains;
    //◆  Owed(Delivery) once provider work is done but the queue is not sealed because a sample is still waiting or
    //◆  claimed, and after the seal until the activity has drained and ended. At actual provider quiescence with
    //◆  nothing pending, reached by the last EndSubscription itself (or found by a RetireFrames call), the stream
    //◆  closes the queue fully and requests the delivery stop (IFrameDelivery.Stop, nonblocking), so progress needs no
    //◆  further call; Retired then includes the immutable final loss summaries.
    //◆  Repeated retirement keeps that cutoff, summaries and exact binding's final admitted JPEG mark.
    //◆  ReadAdmitted retains that immutable mark after retirement and on every retry: only never-bound/foreign binding
    //◆  answers 0. An earlier mark alone proves neither coverage nor provider quiescence. A sink receives each queued
    //◆  Sequence even when its own store refuses.
    //◆ StartFrames order: Invalid (missing binding/root/execution id/sink, or a non-positive bound or
    //◆  cadence, or JPEG quality outside 1..100), then the cut elapsed-first (Expired, else Cancelled), then Bind:
    //◆  once closing latched SessionClosed; the exact bound binding again ActiveSessionExists; another binding
    //◆  Foreign. Then delivery Start: only Started activates ingress, so when retirement stopped delivery first
    //◆  (SessionClosed) nothing was or will be admitted. Between Bind and activation nothing publishes an active
    //◆  configuration: Read answers NotConfigured and ingress NotStarted. A delivery start that fails operationally
    //◆  leaves that binding bound and never opened; the binding is kept, and RetireFrames closes that state.
    //◆ RetireFrames' binding precondition has its home at IFrameStreamControl.RetireFrames; it is
    //◆  checked atomically inside FrameIngressQueue.BeginClosing, so a refused request mutates nothing.
    //◆ Delivered on every answer is the delivery activity's completed sink-offer attempts so far, a
    //◆  throwing offer included (ReadDelivered before the seal, Stop after): never decreasing while Owed, final on
    //◆  Retired; it is neither storage success nor coverage, and reading it neither requests a stop nor proves a join.
    internal sealed class ScreencastFrameStream : IFrameStreamControl, IFrameIngress, IFrameSubscription
    {
        private readonly FrameIngressQueue _queue;
        private readonly IFrameDelivery _delivery;
        private readonly TimeProvider _time;

        internal ScreencastFrameStream(FrameIngressQueue queue, IFrameDelivery delivery, TimeProvider time)
        {
            if (queue == null) throw new ArgumentNullException(nameof(queue));
            if (delivery == null) throw new ArgumentNullException(nameof(delivery));
            if (time == null) throw new ArgumentNullException(nameof(time));
            _queue = queue;
            _delivery = delivery;
            _time = time;
        }

        public FrameControlAnswer StartFrames(StartFramesRequest request, IFrameSink sink, CancellationToken cancellation)
        {
            if (request == null || sink == null || !Valid(request.Binding) || !Valid(request.Bounds)) return Refused(BrowserRefusal.Invalid);
            MonotonicCut cut = request.Cut;
            CutEnd end = cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
            if (end == CutEnd.Expired) return new FrameControlAnswer(FrameControlStatus.Expired, BrowserRefusal.None);
            if (end == CutEnd.Withdrawn) return new FrameControlAnswer(FrameControlStatus.Cancelled, BrowserRefusal.None);
            BindAnswer bound = _queue.Bind(request.Binding, request.Bounds);
            if (bound == BindAnswer.Closed) return Refused(BrowserRefusal.SessionClosed);
            if (bound == BindAnswer.AlreadyBound) return Refused(BrowserRefusal.ActiveSessionExists);
            if (bound == BindAnswer.OtherExecution) return Refused(BrowserRefusal.Foreign);
            FrameDeliveryStart started = _delivery.Start(sink, request.Bounds);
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

        public long ReadAdmitted(ExecutionBinding binding)
        {
            return _queue.AdmittedFor(binding);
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

        //◆ the call that seals the queue at provider quiescence requests the delivery stop itself.
        private void Settle()
        {
            if (_queue.Close()) _delivery.Stop();
        }

        //◆ provider work this stream is still owed: a held subscription/setup reservation or an ingress
        //◆  callback. A waiting candidate or an acting claim is not provider work; it is the delivery activity's own
        //◆  pending selection, so it is owed at the delivery stage.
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
            return binding != null && binding.Root != null && !string.IsNullOrEmpty(binding.Root.Identity) && !string.IsNullOrEmpty(binding.ExecutionId);
        }

        private static bool Valid(FrameBounds bounds)
        {
            return bounds != null && bounds.MaxBytes > 0 && bounds.MaxWidth > 0 && bounds.MaxHeight > 0 && bounds.Cadence > TimeSpan.Zero &&
                bounds.JpegQuality >= 1 && bounds.JpegQuality <= 100;
        }
    }
}
