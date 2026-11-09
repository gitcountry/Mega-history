//◆ Scope:        Own bounded delivery from browser ingress to the selected sink.
//◆ Best-known arts: bounded producer/consumer flow; structured lifetime.
//◇ Minimal sufficiency: one delivery activity needs no event framework.

namespace Mega.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames
{
    internal interface IFrameDelivery
    {
        //◆ Meaning:
        //◆   From:       Start
        //◆   Warrants:   Started binds this sink and bounds. AlreadyStarted keeps the original sink. Stopped follows a
        //◆               joined stop.
        //◆ Invariant:    Only the delivery activity calls the sink, one frame at a time, outside the queue gate.
        FrameDeliveryStart Start(IFrameSink sink, FrameBounds bounds);

        //◆ Meaning:
        //◆   From:       Notify
        //◆   Warrants:   A nonblocking wake for pending delivery work.
        //◆   Excludes:   An inline sink call.
        void Notify();

        //◆ Precondition:
        //◆   Requires:   The queue is closed.
        //◆   By:         Caller
        //◆ Duty:
        //◆   Actor:      Delivery activity
        //◆   Do:         After the first stop request, drain admitted frames and end independently. Return current
        //◆               standing without waiting for the sink or the drain.
        //◆ Meaning:
        //◆   From:       Joined
        //◆   Warrants:   The activity ended, no sink call can start and the delivered count is final. Other answers
        //◆               carry the count so far.
        FrameDeliveryStop Stop();

        //◆ Meaning:
        //◆   From:       ReadDelivered
        //◆   Warrants:   Read the monotonically increasing number of completed offer attempts without waiting.
        //◆   Excludes:   A stop request or a join.
        long ReadDelivered();
    }
}
