//◆ Scope: Carry the delivery activity’s start and stop answers.
namespace Mega.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames
{
    internal enum FrameDeliveryStart { Started, AlreadyStarted, Stopped }

    //◆ BoundInference:
    //◆   From:       Joined
    //◆   Warrants:   The activity ended and no sink call acts. Delivered counts completed offer attempts including
    //◆               refusals and throws.
    internal sealed class FrameDeliveryStop
    {
        internal FrameDeliveryStop(bool joined, long delivered) { Joined = joined; Delivered = delivered; }
        internal bool Joined { get; }
        internal long Delivered { get; }
    }
}
