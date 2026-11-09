//◆ Scope: Observe the original live host release from its exact Commands handoff prefix.
//◆ Best-known arts: read-only settlement; exact process identity; observation distinct from durability.
//◇ Minimal sufficiency: Commands and the exact host suffice; no Evidence, epoch or ownership lock.
using System.Threading;

namespace Mega.TestExecution.Settles_ExecutionObligations
{
    public interface ILiveHandoff
    {
        //◆ ReadSettlement [REQ-017, REQ-034]
        //◆ BoundInference:
        //◆   From:       Discharged
        //◆   Warrants:   The valid origin handoff names the expected durable terminal. The exact original host was
        //◆               Exited or NotPresent, and the origin writer was excluded at this Commands prefix. Unknown or
        //◆               Alive cannot discharge. The observation grants no lease.
        //◆   LeavesOpen: Whether a later writer will append at the origin.
        //◆ BoundInference:
        //◆   From:       NeverActivated
        //◆   Warrants:   There was no activation expectation. The exact host was observed Exited and a readable source
        //◆               had no activation. NotPresent is not an exit observation. A missing source cannot establish no
        //◆               activation.
        //◆ Scope:
        //◆   Covers:     original live source release and handoff only.
        //◆   Excludes:   foreground cleanup, terminal delivery, evidence completeness, background completion and
        //◆               whole-execution settlement; each stays with its actual owner. Settled is never read as
        //◆               all work done.
        //◆ Duty:
        //◆   When:       before it opens.
        //◆   Actor:      a receiving gate.
        //◆   Do:         add its own release prerequisites to this answer. This answer does not make it wait
        //◆               for deferrable evidence materialization or finalization; what else it requires is its
        //◆               own rule.
        SettlementAnswer ReadSettlement(SettlementRequest request, CancellationToken cancellation);
    }
}
