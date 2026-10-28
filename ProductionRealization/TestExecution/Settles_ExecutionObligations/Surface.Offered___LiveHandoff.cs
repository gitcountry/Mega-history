// ◆ The live release conditions read from durable facts.
using System.Threading;

namespace Mega.TestExecution.Settles_ExecutionObligations
{
    public interface ILiveHandoff
    {
        // [Constraint] OfferLiveHandoff [REQ-017, REQ-034, REQ-009]: Bind the handoff only when the terminal is
        //   durable, command recording closed, cleanup observed and delivery settled, each read from durable facts;
        //   pass the request's TemporaryFramesRemoved so an unremoved temporary directory becomes a durable cleanup
        //   duty; never wait for seal, video or that cleanup.
        LiveHandoffAnswer OfferLiveHandoff(LiveHandoffRequest request, CancellationToken cancellation);

        // [Constraint] ReadSettlement [REQ-017, REQ-034]: Answer Settled for an exact earlier execution only when its
        //   live obligation is durably discharged: the terminal (the expected one, when named) is durable, its command
        //   recording closed, cleanup recorded Observed and the handoff bound for that terminal, each read from durable
        //   facts, and the tenure of the epoch that bound the handoff has ended (ReadTenure), so none of its write
        //   tails can still act; this is what the ordinary Released reply also establishes. A later background grant is
        //   a later epoch: it neither blocks nor satisfies this. An unpinned inventory read that positively finds no
        //   inventory record establishes only that the handoff is not bound: Owed(HandoffNotBound), never that accepted
        //   work is empty. Cleanup counts when the live host or a later writer recorded it Observed. Unknown or failed
        //   cleanup stays Owed; anything unread, and a reported or otherwise known record that cannot be found, is
        //   Unavailable, never Settled. An activation is expected when the request acknowledges it or names a reported
        //   terminal; an expected activation that is missing is Unavailable. Settled(NeverActivated) instead only with
        //   neither expectation, when IHostObservation establishes that the request's exact OriginalHost can write
        //   nothing further, by observing it Exited or NotPresent (an alive or unknown host, a standing naming another
        //   identity, or no host named is Owed(OriginalHostMayStillWrite)), and a history read made after that
        //   observation finds the activation definitively Absent: no freeze can still land, so nothing is owed.
        //   NotPresent is used for that one judgement only and never as an exit, exit code, occurrence or cause.
        SettlementAnswer ReadSettlement(SettlementRequest request, CancellationToken cancellation);
    }
}
