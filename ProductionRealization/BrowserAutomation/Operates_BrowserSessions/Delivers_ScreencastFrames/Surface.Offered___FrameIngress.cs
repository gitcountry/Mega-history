//◆ Scope:        Admit bounded screencast frames at one cadence and disclose typed loss.
//◆ Best-known arts: bounded admission; latest-sample selection; ownership transfer.
//◇ Minimal sufficiency: one ingress queue never reports dropped frames as captured.
namespace Mega.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames
{
    public interface IFrameIngress
    {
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
        //◆ Meaning:
        //◆   From:       JPEG or held sample after the cutoff latches
        //◆   Warrants:   Use the represented sample point, including for Held. Strictly trailing is intentional Closed.
        //◆               Unordered is Closed with cutoff uncertainty only. Ordered earlier continues. The first latch
        //◆               judges the waiting candidate and preserves every admitted sequence.
        //◆   Excludes:   Old image time, a required fresh image or removal of already admitted frames.
        //◆ Meaning:
        //◆   From:       Provider degradation
        //◆   Warrants:   Merge eligible reports into Provider/Ordinary without a JPEG slot, sequence or sink offer.
        //◆               After cutoff, exclude only a source-complete loss envelope ordered wholly after it. Retain
        //◆               established count, extent and receipt facts.
        //◆   Excludes:   Notification time as loss extent. A partial, unknown, crossing or unordered extent may matter.
        //◆ Meaning:
        //◆   From:       Eligible JPEG or held arrival
        //◆   Warrants:   Empty, missing or ragged encoded text is Invalid; an upper decoded byte count above the bound
        //◆               is Oversize. Each contributes one ordinary loss at the represented point. Exactly the bound is
        //◆               allowed. Otherwise Buffered keeps one unadmitted candidate.
        //◆   Excludes:   Decoding, JPEG parsing, a sequence or a sink offer at arrival.
        //◆ Invariant:    A superseded candidate contributes Full ordinary loss at its own represented point only if
        //◆               replaced by another session or left behind a pending cadence point. Charge each witnessed
        //◆               missed point once. A late claim can serve its own due point. Oversampling and a quiet page are
        //◆               not losses. The cutoff ends the last interval immediately, with no missed point added;
        //◆               cross-session supersedes still count.
        //◆ Duty:
        //◆   Actor:      Delivery activity
        //◆   Do:         Claim one due candidate per cadence point, decode it outside the gate, and admit and offer its
        //◆               sequence once. Recheck cutoff on admission. Invalid decode or dimensions, oversize bytes or
        //◆               dimensions, and full selected slot disclose one sample’s loss. Trailing and unordered cutoff
        //◆               outcomes retain the cutoff rules above. At cutoff, select an eligible final repaint without
        //◆               manufacturing a repeat.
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
