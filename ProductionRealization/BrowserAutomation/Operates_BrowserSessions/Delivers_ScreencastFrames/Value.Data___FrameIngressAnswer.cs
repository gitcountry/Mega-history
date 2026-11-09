//◆ Scope: Classify an ingress event separately from the stream’s evidence-loss summaries.
namespace Mega.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames
{
    //◆ BoundInference:
    //◆   From:       Accepted
    //◆   Warrants:   An admitted JPEG has a sequence and reaches the sink once. An accepted provider report merges into
    //◆               the final losses.
    //◆ BoundInference:
    //◆   From:       Buffered
    //◆   Warrants:   One candidate is retained for selection. This arrival has no admitted mark or sink offer and does
    //◆               not itself constitute a loss.
    //◆ BoundInference:
    //◆   From:       Refusal
    //◆   Warrants:   IFrameIngress owns refusal accounting. Unknown-kind Invalid adds no loss; a malformed known sample
    //◆               adds ordinary loss. Closed on unordered cutoff can disclose cutoff uncertainty. Discarded is
    //◆               neither loss total nor coverage. Consumer refusal belongs to TemporaryStorage and still advances
    //◆               processing of the admitted sequence.
    public enum IngressAnswer { Accepted, Closed, Full, Oversize, NotStarted, Invalid, Buffered }
}
