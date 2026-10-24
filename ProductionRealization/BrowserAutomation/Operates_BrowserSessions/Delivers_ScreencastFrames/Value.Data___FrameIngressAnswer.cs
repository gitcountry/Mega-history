// ◆ The single classification of one ingress event; counters, JPEG membership and actual lost evidence are distinct.
namespace Mega.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames
{
    // [Constraint] decide in this order under the queue's short gate:
    //   1 Never bound or foreign execution => NotStarted, refusal only. Fully closed => Closed, final summaries
    //   unchanged.
    //   2 Closing JPEG/Held: compare its represented point (FrameOffer.Source convention), never the old image time.
    //     Strictly after cutoff => Closed, intentional trailing, no loss. Unordered => Closed and Ingress/Cutoff only.
    //     Ordered before cutoff continues normal admission. No fresh-image requirement is invented for a Held sample.
    //   3 Closing provider Degradation: Closed only if Loss.SourceComplete and ObservedOrder places its WHOLE
    //     comparable loss envelope strictly after cutoff. Never decide from notification Source/receipt.
    //     Earlier/crossing/partial/unknown/unordered reports continue; they may disclose relevant requested loss
    //     despite a late notification.
    //   4 Eligible JPEG/Held beyond byte/dimension bounds => Oversize, Ingress/Ordinary at that represented point;
    //     no free JPEG slot => Full, likewise. A free slot => Accepted and next Sequence, offered once to the sink.
    //   5 Eligible typed provider Degradation => Accepted, merge Provider/Ordinary even at full JPEG capacity,
    //     preserving actual count/extent/receipt facts; no JPEG slot, Sequence or sink offer. Unknown source stays
    //     unestablished.
    //   Every non-Accepted answer increments Discarded, a diagnostic NOT a loss/coverage count. Only actual typed
    //   losses travel in immutable RetireFrames summaries after all setup/provider/callback/delivery joins. Buffer
    //   refusal after Accepted is TemporaryStorage's loss only; processed Sequence still advances, no second ingress
    //   loss.
    public enum IngressAnswer { Accepted, Closed, Full, Oversize, NotStarted }
}
