//◆ Scope:        Classify an ingress event separately from the stream’s evidence-loss summaries.
namespace Mega.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames
{
    //◆ Meaning:
    //◆   From:       Accepted
    //◆   Warrants:   An admitted JPEG has a sequence and reaches the sink once. An accepted provider report merges into
    //◆               the final losses.
    //◆ Meaning:
    //◆   From:       Buffered
    //◆   Warrants:   One candidate is retained for selection.
    //◆   Excludes:   An admitted mark, sink offer or lost sample.
    //◆ Meaning:
    //◆   From:       Refusal
    //◆   Warrants:   IFrameIngress owns whether a refusal adds a loss. Unknown-kind Invalid adds none; Invalid on a
    //◆               malformed known sample adds ordinary loss. Closed on unordered cutoff comparison can disclose
    //◆               cutoff uncertainty.
    //◆   Excludes:   Discarded as a loss or coverage count. Consumer refusal of an already admitted JPEG belongs to
    //◆               TemporaryStorage; processing its sequence still advances.
    public enum IngressAnswer { Accepted, Closed, Full, Oversize, NotStarted, Invalid, Buffered }
}
