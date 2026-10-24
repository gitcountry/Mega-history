// ◆ The delivery activity's start and stop answers.
namespace Mega.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames
{
    internal enum FrameDeliveryStart { Started, AlreadyStarted, Stopped }

    // [Constraint] Joined: the activity ended and no sink call is acting; Delivered counts every frame the sink was
    //   offered.
    internal sealed class FrameDeliveryStop
    {
        internal FrameDeliveryStop(bool joined, long delivered) { Joined = joined; Delivered = delivered; }
        internal bool Joined { get; }
        internal long Delivered { get; }
    }
}
