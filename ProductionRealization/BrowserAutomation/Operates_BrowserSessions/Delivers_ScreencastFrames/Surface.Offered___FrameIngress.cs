//◆ Admit bounded screencast frames and disclose typed loss.
//◆ Best-known arts: bounded admission; ownership transfer.
//◇ Minimal sufficiency: one ingress queue never reports dropped frames as captured.
namespace Mega.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames
{
    public interface IFrameIngress
    {
        //◆ Precondition: called only from provider callbacks of a page this box subscribed; never blocks
        //◆  and never calls the sink. Apply IngressAnswer's classification/order. The queue holds at most two JPEGs;
        //◆  Full/Oversize and a malformed sample's Invalid are actual Ingress Ordinary losses, while
        //◆  pre-bind/foreign/unknown-kind/known trailing refusal is not lost requested evidence. Provider reports merge
        //◆  without a JPEG slot, even late, unless their COMPLETE loss extent is wholly after cutoff; notification time
        //◆  is never that extent. Final summaries travel in RetireFrames, never a sink Degradation. No callback reaches
        //◆  the sink after actual Retired.
        IngressAnswer Enqueue(FrameEvent frame);
        //◆ reserve before registering any SDK callback; false after closing means register nothing. An
        //◆  admitted reservation is ended exactly once only after pending registration, all callbacks and disposal
        //◆  really joined.
        bool BeginSubscription();
        void EndSubscription();
    }

}
