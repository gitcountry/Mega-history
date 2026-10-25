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
        //   a later epoch: it neither blocks nor satisfies this. An inventory read that succeeds and finds no inventory
        //   record is an observed absence, not an unread record: Owed(HandoffNotBound). Cleanup counts when the live
        //   host or a later writer recorded it Observed. Unknown or failed cleanup stays Owed; anything unread or
        //   expected-but-missing is Unavailable, never Settled. Settled(NeverActivated) instead when the binding's
        //   activation reads definitively Absent and IHostObservation observes the request's exact OriginalHost Exited
        //   (an alive or unknown host is Owed(OriginalHostNotExited); no host named is Owed): no freeze can still land,
        //   so nothing is owed.
        SettlementAnswer ReadSettlement(SettlementRequest request, CancellationToken cancellation);
    }
}
