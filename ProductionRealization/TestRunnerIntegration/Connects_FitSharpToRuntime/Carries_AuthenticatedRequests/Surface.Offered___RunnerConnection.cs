//◆ Scope:        Owns accepted connection activities and exposes their actual join.
//◆ Best-known arts: structured concurrency; bounded queues.
//◇ Minimal sufficiency: one reader, dispatcher and writer; no activity per request.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests
{
    internal interface IRunnerConnection
    {
        //◆ Precondition: Call Start once, after Accept on this transport confirmed the exact authenticated peer.

        //◆ Duty:
        //◆   Actor:      Runner connection.
        //◆   Do:         Reserve setup before workers can appear. Admit no request until the reader, dispatcher and
        //◆               writer publish startup. Failed start closes admission and leaves partial work for Stop. Stop
        //◆               during setup prevents late admission or restart.

        //◆ Invariant:    The reader uses the connection token and timestamps bounded frames on the supplied clock.
        //◆               Dispatch calls onRequest with that frame and receipt one at a time. Refused or
        //◆               already-answered requests are never dispatched. A dispatch still acting after its answer keeps
        //◆               later requests Busy.

        //◆ Duty:
        //◆   When:       Retire, definitive transport loss, failed write or peer send-queue overrun.
        //◆   Actor:      Runner connection.
        //◆   Do:         Call onLoss once even with dispatch still acting.

        //◆ Duty:
        //◆   When:       An answer is queued.
        //◆   Actor:      Connection writer.
        //◆   Do:         Write under that answer's cut without holding the memory lock and record the result.
        ConnectionStart Start(Action<ChannelFrame, long> onRequest, Action<ConnectionLoss> onLoss);

        //◆ Duty:
        //◆   When:       TryAnswerFirst returns First.
        //◆   Actor:      The answer producer.
        //◆   Do:         Notify the writer outside the request-state lock. The notification may come from any thread.

        //◆ Invariant:    The notification advances the wake generation without writing, starting work or waiting. A
        //◆               wake with no queued answer, before Start or after Stop, is harmless.
        void NotifyReplyQueued();

        //◆ Duty:
        //◆   Actor:      Runner connection.
        //◆   Do:         Close admission, cancel the connection token and call transport Close within the caller's cut
        //◆               and token. Join setup and activities while the cut holds. Retain every resource through its
        //◆               last use. A later Stop uses its own cut.

        //◆ Invariant:    Transport cancellation registration only notifies. No memory lock spans a callback, Cancel,
        //◆               Close or disposal. A stop inside an owned callback cannot report its own final join.

        //◆ Meaning:
        //◆   From:       Joined.
        //◆   Warrants:   Setup, activities, cancellation and control calls ended, transport Close confirmed Closed, and
        //◆               final source disposal completed once.

        //◆ Meaning:
        //◆   From:       A stop with named acting work.
        //◆   Warrants:   Setup, Reader, Dispatch, Writer, Transport or Cancellation remains owned, including a dispatch
        //◆               inside onRequest or unfinished source disposal.
        ConnectionStop Stop(MonotonicCut cut, CancellationToken cancellation);
    }
}
