// ◆ The frame stream's current configuration, read by the page owner before it subscribes a page.
namespace Mega.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames
{
    public interface IFrameSubscription
    {
        // [Constraint] Active with the exact FrameBounds of the StartFrames binding for `executionId` while that
        //   binding is bound and not retired; NotConfigured before any StartFrames; Retired after RetireFrames;
        //   OtherExecution when the binding is another execution's. Only Active carries bounds; nothing is guessed from
        //   the viewport or launch terms.
        FrameSubscriptionReading Read(string executionId);
    }
}
