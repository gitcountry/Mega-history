//◆ Scope: Construct one bounded frame stream and its delivery lifetime.
using System;
using Mega.TestExecution.Observes_HostMachine;

namespace Mega.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames
{
    //◆ Invariant:    Each call builds a fresh inert composition.
    public static class UnitFactory
    {
        //◆ Precondition: Observation uses this same producing clock; its actual reading supplies the domain.
        public static void Create(TimeProvider time, IHostObservation observation, out IFrameIngress ingress, out IFrameSubscription subscription, out IFrameStreamControl control)
        {
            FrameIngressQueue queue = new FrameIngressQueue(time);
            ScreencastFrameStream frames = new ScreencastFrameStream(queue, new FrameDeliveryLoop(queue), time, observation);
            ingress = frames;
            subscription = frames;
            control = frames;
        }
    }
}
