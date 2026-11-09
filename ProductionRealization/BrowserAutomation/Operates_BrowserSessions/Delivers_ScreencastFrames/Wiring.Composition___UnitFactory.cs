//◆ Scope:        Construct one bounded frame stream and its delivery lifetime.
//◆ Best-known arts: explicit composition; bounded flow.
//◇ Minimal sufficiency: one stream owner needs no event bus or dispatcher framework.
using System;

namespace Mega.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames
{
    //◆ Invariant:    Each call builds a fresh inert composition.
    public static class UnitFactory
    {
        //◆ Invariant:    Queue and stream share the supplied clock for admission, cadence and start cuts.
        public static void Create(TimeProvider time, out IFrameIngress ingress, out IFrameSubscription subscription, out IFrameStreamControl control)
        {
            FrameIngressQueue queue = new FrameIngressQueue(time);
            ScreencastFrameStream frames = new ScreencastFrameStream(queue, new FrameDeliveryLoop(queue), time);
            ingress = frames;
            subscription = frames;
            control = frames;
        }
    }
}
