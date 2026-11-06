//◆ Admit bounded screencast frames at one cadence and disclose typed loss.
//◆ Best-known arts: bounded admission; latest-sample selection; ownership transfer.
//◇ Minimal sufficiency: one ingress queue never reports dropped frames as captured.
namespace Mega.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames
{
    public interface IFrameIngress
    {
        //◆ Precondition: called only from provider callbacks of a page this box subscribed, or from that
        //◆  provider's own subscribe attempt for such a page reporting an unconfirmed start (which has no sample
        //◆  and may hold no reservation yet); it hands over an encoded sample the caller no longer owns or reads,
        //◆  never blocks, never decodes and never calls the sink.
        //◆ Order, under one short gate, reading the encoded sample's length and never its bytes:
        //◆  1 Never bound, not yet activated or foreign execution => NotStarted, refusal only. Fully closed => Closed,
        //◆    final summaries unchanged.
        //◆  2 An event kind other than Frame, HeldFrame or Degradation => Invalid, refusal only: no loss, timing or
        //◆    kind is guessed for it.
        //◆  3 Closing JPEG/Held: compare its represented point (FrameOffer.Source convention), never the old image
        //◆    time. Strictly after cutoff => Closed, intentional trailing, no loss. Unordered => Closed and
        //◆    Ingress/Cutoff only. Ordered before cutoff continues normal admission. No fresh-image requirement is
        //◆    invented for a Held sample. The latch never removes or relabels an already Accepted JPEG: every
        //◆    admitted Sequence still drains, and the one waiting candidate is judged by this same rule at the latch.
        //◆  4 Closing provider Degradation: Closed only if Loss.SourceComplete and ObservedOrder places its WHOLE
        //◆    comparable loss envelope strictly after cutoff. Never decide from notification Source/receipt.
        //◆    Earlier/crossing/partial/unknown/unordered reports continue; they may disclose relevant requested loss
        //◆    despite a late notification.
        //◆  5 Eligible JPEG/Held with a missing or empty encoded sample, or one whose length is not a whole base64
        //◆    quad => Invalid (length and profile shape only, no decode and no JPEG parsing), an Ingress/Ordinary loss
        //◆    at its represented point adding no reason flag; a decoded byte count beyond the declared bound =>
        //◆    Oversize, exactly at the bound admitted; both Ingress/Ordinary at that represented point.
        //◆  6 Every other eligible JPEG/Held becomes the one unadmitted candidate => Buffered: retained, not yet
        //◆    Accepted, with no Sequence, no mark and no sink offer until a selection admits it. It supersedes a
        //◆    candidate still waiting, which is then discarded. That discard is a Full Ingress/Ordinary loss at the
        //◆    superseded sample's own represented point in two cases: it samples another session (its own owed place
        //◆    is gone whatever the schedule), or a cadence point is MISSING, meaning one left behind the point the
        //◆    still pending claim can serve - that claim serves its own due point late, and late is not missing.
        //◆    Each missing point is charged ONCE, however many further repaints replace each other inside it,
        //◆    because one point has one owed place and one sample can hold it. Every other supersede is
        //◆    oversampling: no loss and no gap. The count therefore follows the missing points this queue really
        //◆    saw superseded, never the repaint rate, and a source that stopped repainting is charged nothing. The
        //◆    closing latch shortens the final interval so its waiting candidate is selectable at once, leaving no
        //◆    point behind and nothing charged, while a cross-session supersede inside it still is.
        //◆  7 Eligible typed provider Degradation => Accepted, merge Provider/Ordinary even while a candidate waits,
        //◆    preserving actual count/extent/receipt facts; no JPEG slot, Sequence or sink offer. Unknown source stays
        //◆    unestablished.
        //◆ Selection then admits one buffered candidate per cadence point, inside this box: the delivery
        //◆  activity claims the sample the queue reports due, decodes exactly that sample outside the queue's gate and
        //◆  admits it, which takes the next Sequence and offers it once to the sink. A trailing or unordered sample
        //◆  against a cutoff latched meanwhile is Closed as in step 3; a sample whose text cannot be decoded or whose
        //◆  pixel size is nonpositive is Invalid; a byte count or pixel size beyond the declared bounds is Oversize;
        //◆  no free selected slot is Full. Each is that one sample's own Ingress/Ordinary loss at its represented
        //◆  point, never a second loss for a sample already counted at arrival, and never an admitted Sequence that
        //◆  does not drain. The capture cutoff ends the last interval, so a quiet page's final repaint is still
        //◆  selected, with its own receipt as Source and no periodic duplicate.
        //◆ The queue holds at most two JPEG samples, the one buffered candidate and the one selected frame;
        //◆  a claimed sample under decode is accounted separately and withholds the queue's seal until it is admitted
        //◆  or refused. Provider reports merge without a JPEG slot, even late, unless their COMPLETE loss extent is
        //◆  wholly after cutoff; notification time is never that extent. Final summaries travel in RetireFrames, never
        //◆  a sink Degradation. No callback reaches the sink after actual Retired.
        IngressAnswer Enqueue(FrameEvent frame);

        //◆ reserve before registering any SDK callback; false after closing means register nothing. An
        //◆  admitted reservation is ended exactly once only after pending registration, all callbacks and disposal
        //◆  really joined.
        bool BeginSubscription();
        void EndSubscription();
    }

}
