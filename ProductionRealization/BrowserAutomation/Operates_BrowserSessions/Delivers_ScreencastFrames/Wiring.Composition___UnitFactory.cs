//◆ Construct one bounded frame stream and its delivery lifetime.
//◆ Best-known arts: explicit composition; bounded flow.
//◇ Minimal sufficiency: one stream owner needs no event bus or dispatcher framework.
using System;

namespace Mega.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames
{
    //◆ used only by Operates_BrowserSessions's box composition or this unit's own unit test
    //◆  (boundary guard MEGA003); each call builds new instances and forwards no operation.
    public static class UnitFactory
    {
        //◆ one bounded screencast stream over one queue State shared with its delivery Lifetime, offered to
        //◆  the page lifecycle as ingress and subscription and to the box as frame stream control. The queue and the
        //◆  stream read the same supplied clock, so admission, selection cadence and start cuts share one domain.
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
