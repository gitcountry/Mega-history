// ◆ The stream's delivery activity, received by ScreencastFrameStream from this unit's composition.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames
{
    internal interface IFrameDelivery
    {
        // [Constraint] starts this stream's one delivery activity for `sink` within `bounds`: Started; AlreadyStarted
        //   (the bound sink is unchanged); Stopped once Stop has answered Stopped. The activity is the only caller of
        //   the sink: one frame at a time, never re-entrantly, and never while the queue's lock is held (it takes a
        //   frame, then calls the sink outside the State).
        FrameDeliveryStart Start(IFrameSink sink, FrameBounds bounds);

        // [Constraint] a non-blocking wake of the delivery activity after an accepted frame; it never calls the sink
        //   and never waits.
        void Notify();

        // [Constraint] called after the queue is closed. Delivers the frames admitted before the close, then ends and
        //   joins the activity within the caller's own cut and token: Joined with the delivered count; otherwise not
        //   joined with the count so far, while a sink call or the drain still acts. No sink call starts after a Joined
        //   answer. The caller's cut is never replaced.
        FrameDeliveryStop Stop(MonotonicCut cut, CancellationToken cancellation);
    }
}
