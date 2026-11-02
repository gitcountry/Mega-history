//◆ Expose the current frame subscription to the page owner.
//◆ Best-known arts: interface segregation; immutable configuration.
//◇ Minimal sufficiency: one current subscription needs no registry.
namespace Mega.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames
{
    public interface IFrameSubscription
    {
        //◆ Active with the exact FrameBounds of the StartFrames binding for `executionId` while that
        //◆  binding is bound and not retired; NotConfigured before any StartFrames; Retired after RetireFrames;
        //◆  OtherExecution when the binding is another execution's. Only Active carries bounds; nothing is guessed from
        //◆  the viewport or launch terms.
        FrameSubscriptionReading Read(string executionId);
    }
}
