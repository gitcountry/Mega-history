//◆ Scope:        Expose the current frame subscription to the page owner.
//◆ Best-known arts: interface segregation; immutable configuration.
//◇ Minimal sufficiency: one current subscription needs no registry.
namespace Mega.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames
{
    public interface IFrameSubscription
    {
        //◆ Meaning:
        //◆   From:       Active
        //◆   Warrants:   The exact StartFrames binding’s bounds, available only while ingress is open and not retired.
        //◆   Excludes:   A bound inferred from viewport or launch terms.
        //◆ Meaning:
        //◆   From:       NotConfigured
        //◆   Warrants:   No active configuration for this binding.
        //◆   Excludes:   No start was attempted. An attempt may bind and fail before opening ingress.
        FrameSubscriptionReading Read(string executionId);
    }
}
