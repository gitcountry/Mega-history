// ◆ Binds the sink, admits frames to the received queue and retires delivery after joining in-flight callbacks.
using System;
using System.Threading;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames
{
    // [Constraint] Protocol: callbacks reserve through BeginSubscription before SDK registration; late setup stays
    //   reserved until joined EndSubscription. Enqueue brackets the ingress call, checks exact bound execution, merges
    //   loss reports without a JPEG slot and notifies delivery only for accepted frames; no sink call/blocking work on
    //   the callback. Start binds once and starts one delivery; another binding or any start after closing is refused.
    //   RetireFrames latches CaptureCutoff, closes subscription admission and marks retirement requested, retaining
    //   eligible in-flight pre-cutoff frames, then returns at once: it never waits for a reservation, callback or
    //   delivery. Owed(Callbacks) while any provider subscription/setup or ingress callback remains. At actual provider
    //   quiescence, reached by the last EndSubscription itself (or found by a RetireFrames call), the stream closes the
    //   queue fully and requests the delivery stop (IFrameDelivery.Stop, nonblocking), so progress needs no further
    //   call; Owed(Delivery) until that activity has drained and ended; Retired then includes the immutable final loss
    //   summaries. Repeated retirement keeps that cutoff, summaries and exact binding's final admitted JPEG mark.
    //   ReadAdmitted retains that immutable mark after retirement and on every retry: only never-bound/foreign binding
    //   answers0. An earlier mark alone proves neither coverage nor provider quiescence. A sink receives each queued
    //   Sequence even when its own store refuses.
    internal sealed class ScreencastFrameStream : IFrameStreamControl, IFrameIngress, IFrameSubscription
    {
        internal ScreencastFrameStream(FrameIngressQueue queue, IFrameDelivery delivery, TimeProvider time) { throw new NotImplementedException(); }
        public FrameControlAnswer StartFrames(StartFramesRequest request, IFrameSink sink, CancellationToken cancellation) { throw new NotImplementedException(); }
        public FrameRetireAnswer RetireFrames(RetireFramesRequest request) { throw new NotImplementedException(); }
        public long ReadAdmitted(ExecutionBinding binding) { throw new NotImplementedException(); }
        public bool BeginSubscription() { throw new NotImplementedException(); }
        public void EndSubscription() { throw new NotImplementedException(); }
        public IngressAnswer Enqueue(FrameEvent frame) { throw new NotImplementedException(); }
        public FrameSubscriptionReading Read(string executionId) { throw new NotImplementedException(); }
    }
}
