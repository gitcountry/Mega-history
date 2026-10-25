// ◆ Owed Box cases for FrameStreamControl: each Fact fails as owed until implemented; nameof subjects are compile-bound
//   intent, not coverage.

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions
{
    // [Constraint] Owed intent (no Fact added here): RetireFrames requested by capture's early stop before
    //   RetireBrowser latches the first cutoff and delivers no later frame; after RetireBrowser ended the provider,
    //   RetireFrames answers its join with that actual end, not a failure. Twin: RetireFrames after a healthy stream.
    public sealed class FrameStreamControlBoxTest
    {
        [global::Xunit.Fact]
        public void RetireFrames_SupersedesPendingStart_WhenStartPending()
        {
            _ = nameof(global::Mega.BrowserAutomation.Operates_BrowserSessions.IFrameStreamControl.RetireFrames);
            _ = nameof(global::Mega.BrowserAutomation.Operates_BrowserSessions.IFrameStreamControl.StartFrames);
            throw new global::System.NotImplementedException("owed: U02 Box obligation with real Chrome; a deterministic held start at Box scope has no seam and stays owed");
        }
    }
}
