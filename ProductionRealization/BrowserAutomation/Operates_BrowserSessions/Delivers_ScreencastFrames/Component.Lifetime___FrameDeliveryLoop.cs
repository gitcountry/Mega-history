// ◆ Delivers queued frames to the sink holding no lock; drains admitted frames and joins on retirement.
using System;

namespace Mega.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames
{
    // [Constraint] Lifetime: one delivery activity per stream: Idle, Running after Start, Stopped once it has ended
    //   after a stop request (terminal); Stop only requests and reports, and the activity ends by itself after the
    //   drain. It waits on its own wake (Notify), takes one frame from the received queue State and offers it to
    //   the sink outside that State, counting each offer and preserves its admitted Sequence. Loss facts remain in the
    //   queue's fixed summaries and are returned only after the final retirement join; no invented Degradation JPEG,
    //   reordered loss packet or double-counting. After the queue is fully closed it drains every admitted frame, then
    //   ends. No sink call remains after a joined Stop.
    internal sealed class FrameDeliveryLoop : IFrameDelivery
    {
        internal FrameDeliveryLoop(FrameIngressQueue queue, TimeProvider time) { throw new NotImplementedException(); }
        public FrameDeliveryStart Start(IFrameSink sink, FrameBounds bounds) { throw new NotImplementedException(); }
        public void Notify() { throw new NotImplementedException(); }
        public FrameDeliveryStop Stop() { throw new NotImplementedException(); }
    }
}
