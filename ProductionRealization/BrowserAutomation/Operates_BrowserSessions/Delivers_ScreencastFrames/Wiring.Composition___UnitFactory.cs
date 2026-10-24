// ◆ Construction surface of unit Delivers_ScreencastFrames (box Operates_BrowserSessions): inert wiring of its own
//   components and Adapters.
using System;

namespace Mega.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames
{
    // [Constraint] used only by Operates_BrowserSessions's box composition (boundary guard MEGA003); each call builds
    //   new instances and forwards no operation.
    public static class UnitFactory
    {
        // [Constraint] one bounded screencast stream over one queue State shared with its delivery Lifetime, offered to
        //   the page lifecycle as ingress and subscription and to the box as frame stream control.
        public static void Create(TimeProvider time, out IFrameIngress ingress, out IFrameSubscription subscription, out IFrameStreamControl control)
        {
            FrameIngressQueue queue = new FrameIngressQueue();
            ScreencastFrameStream frames = new ScreencastFrameStream(queue, new FrameDeliveryLoop(queue, time), time);
            ingress = frames;
            subscription = frames;
            control = frames;
        }
    }
}
