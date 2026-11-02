//◆ Own bounded delivery from browser ingress to the selected frame sink.
//◆ Best-known arts: bounded producer/consumer flow; structured lifetime.
//◇ Minimal sufficiency: one delivery activity needs no event framework.

namespace Mega.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames
{
    internal interface IFrameDelivery
    {
        //◆ starts this stream's one delivery activity for `sink` within `bounds`: Started; AlreadyStarted
        //◆  (the bound sink is unchanged); Stopped once Stop has answered Joined. The activity is the only caller of
        //◆  the sink: one frame at a time, never re-entrantly, and never while the queue's lock is held (it takes a
        //◆  frame, then calls the sink outside the State).
        FrameDeliveryStart Start(IFrameSink sink, FrameBounds bounds);

        //◆ a non-blocking wake of the delivery activity after an accepted frame; it never calls the sink
        //◆  and never waits.
        void Notify();

        //◆ a nonblocking request and status, called after the queue is closed: the first call asks the
        //◆  activity to deliver the frames admitted before the close and then end; every call returns at once with
        //◆  current standing, never waiting for a sink call or the drain. Joined with the delivered count once the
        //◆  activity has ended and no sink call acts; otherwise not joined with the count so far. The activity
        //◆  progresses by itself; no sink call starts after a Joined answer.
        FrameDeliveryStop Stop();

        //◆ a nonblocking read of the offers whose sink call has returned so far; it never waits, never
        //◆  requests anything and never decreases.
        long ReadDelivered();
    }
}
