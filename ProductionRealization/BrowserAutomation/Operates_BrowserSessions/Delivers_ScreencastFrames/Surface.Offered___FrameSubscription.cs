//◆ Expose the current frame subscription to the page owner.
//◆ Best-known arts: interface segregation; immutable configuration.
//◇ Minimal sufficiency: one current subscription needs no registry.
namespace Mega.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames
{
    public interface IFrameSubscription
    {
        //◆ Active with the exact FrameBounds of the StartFrames binding for `executionId` while that
        //◆  binding's ingress is open and not retired; NotConfigured while no active configuration stands for it,
        //◆  which is before any StartFrames and after a start that bound without opening ingress; Retired after
        //◆  RetireFrames; OtherExecution when the binding is another execution's. NotConfigured therefore says no
        //◆  configuration stands, never that no start was attempted. Only Active carries bounds; nothing is
        //◆  guessed from the viewport or launch terms.
        FrameSubscriptionReading Read(string executionId);
    }
}
