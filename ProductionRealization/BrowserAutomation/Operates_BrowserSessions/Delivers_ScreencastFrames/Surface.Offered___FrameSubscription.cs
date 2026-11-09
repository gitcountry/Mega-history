//◆ Scope: Expose the current frame subscription to the page owner.
//◆ Best-known arts: interface segregation; immutable configuration.
//◇ Minimal sufficiency: one current subscription needs no registry.
namespace Mega.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames
{
    public interface IFrameSubscription
    {
        //◆ BoundInference:
        //◆   From:       Active
        //◆   Warrants:   The exact StartFrames binding’s bounds, while ingress is open and not retired. Viewport or
        //◆               launch terms supply no bounds.
        //◆ BoundInference:
        //◆   From:       NotConfigured
        //◆   Warrants:   No active configuration for this binding. An attempt may have bound and failed before ingress
        //◆               opened.
        //◆   LeavesOpen: Whether start was attempted.
        FrameSubscriptionReading Read(string executionId);
    }
}
