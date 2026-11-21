//◆ Scope: Admit bounded screencast frames at one cadence and disclose typed loss.
namespace Mega.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames
{
    public interface IFrameIngress
    {
        //◆ Duty:
        //◆   Actor:      The frame producer.
        //◆   Do:         Begin an arrival before reading its receipt; end it once after enqueue or loss reporting.
        void BeginArrival();
        void EndArrival();

        //◆ Precondition:
        //◆   Requires:   Use a subscribed page callback or that provider’s own report of an unconfirmed subscribe. A
        //◆               failed subscribe report has no sample and may have no reservation. Give up access to
        //◆               transferred sample text.
        //◆   By:         Provider
        //◆ Duty:
        //◆   Actor:      Ingress
        //◆   Do:         Under one short gate, classify binding/activation before fully closed, then event kind,
        //◆               cutoff, provider reports and encoded shape. NotStarted, a fully closed stream and unknown-kind
        //◆               Invalid change no loss summary. Never decode, block or call the sink.
        //◆ BoundInference:
        //◆   From:       JPEG or held sample after the cutoff latches
        //◆   Warrants:   Use the represented sample point, including for Held. Strictly trailing is intentionally
        //◆               Closed. Unordered is Closed with cutoff uncertainty only; an ordered earlier sample continues.
        //◆               First latch judges the waiting candidate and preserves all admitted sequences. Old image time
        //◆               and image freshness do not decide membership.
        //◆ BoundInference:
        //◆   From:       Provider degradation
        //◆   Warrants:   Merge eligible reports into Provider/Ordinary without a JPEG slot, sequence or sink offer.
        //◆               After cutoff, exclude only a source-complete loss envelope ordered wholly after it. Retain
        //◆               established count, extent and receipt. Notification time does not supply extent; partial,
        //◆               unknown, crossing or unordered extent may matter.
        //◆ BoundInference:
        //◆   From:       Eligible JPEG or held arrival
        //◆   Warrants:   Malformed encoded shape contributes one ordinary loss without a reason flag. An upper decoded
        //◆               byte count above the bound contributes Oversize; equality is allowed. Use the represented
        //◆               point. Otherwise Buffered keeps one candidate. Arrival performs no decode or JPEG parse and
        //◆               grants no sequence or sink offer.
        //◆ Invariant:    Cross-session supersedes contribute Full loss at the replaced candidate's point. Charge
        //◆               each missed earlier point once, at the replaced candidate's represented point, when
        //◆               the pending claim cannot serve it. The claim can serve its own due point even if late.
        //◆               Oversampling and a quiet page give no loss.
        //◆               Cutoff ends the last interval immediately without adding a missed point.
        //◆ Invariant:    Closing cadence inference uses the associated producing clock and actual comparable cutoff.
        //◆               Missing clock association preserves established Full charges and reports UnorderedCutoff
        //◆               with unestablished count and source instead of claiming another lost frame.
        //◆ Duty:
        //◆   Actor:      Delivery activity
        //◆   Do:         Claim one due candidate per cadence point, decode it outside the gate, and admit and offer its
        //◆               sequence once. Recheck cutoff on admission. Invalid decode or dimensions give ordinary
        //◆               loss without a reason flag, oversize bytes or dimensions give Oversize, and a full
        //◆               selected slot gives Full. Each uses the sample's represented point. Trailing and
        //◆               unordered outcomes retain the cutoff rules above. Select an eligible final repaint
        //◆               at cutoff without manufacturing a repeat.
        //◆ Invariant:    The waiting candidate and selected JPEG occupy at most two queue slots. A separately accounted
        //◆               decode claim prevents sealing until answered. RetireFrames carries final summaries. The sink
        //◆               receives JPEGs only and sees no call after Retired.
        IngressAnswer Enqueue(FrameEvent frame);

        //◆ Duty:
        //◆   Actor:      Provider
        //◆   Do:         Reserve before registering SDK callbacks. A refused reservation prevents registration. End an
        //◆               accepted reservation once, after setup, callbacks and disposal actually join.
        bool BeginSubscription();
        void EndSubscription();
    }

}
