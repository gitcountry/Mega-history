//◆ The single classification of one ingress event; counters, JPEG membership and actual lost evidence are distinct.
namespace Mega.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames
{
    //◆ what each answer means for the sample it answers; the order deciding them, and the loss each records,
    //◆  belong to IFrameIngress:
    //◆  Accepted: admitted evidence. A JPEG sample holds its Sequence and will be offered once to the sink; a
    //◆    provider report is merged into the final summaries. Nothing else is admitted evidence.
    //◆  Buffered: retained as the one candidate for a later selection. It is NOT accepted: no Sequence, no admitted
    //◆    mark, no sink offer, and no loss either, because it is still there.
    //◆  Full, Oversize, Invalid: this sample is gone and that is an actual Ingress loss of requested evidence.
    //◆  Closed, NotStarted: refusal only. Intentional trailing, pre-bind, foreign or unknown-kind samples are not
    //◆    lost requested evidence, and final summaries stay unchanged.
    //◆ Every answer other than Accepted and Buffered, and every superseded candidate, increments Discarded, a
    //◆  diagnostic NOT a loss or coverage count. Buffer refusal after Accepted is TemporaryStorage's loss only;
    //◆  processed Sequence still advances, no second ingress loss.
    public enum IngressAnswer { Accepted, Closed, Full, Oversize, NotStarted, Invalid, Buffered }
}
