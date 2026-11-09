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
        //◆   From:       Discharged.
        //◆   Warrants:   A valid origin handoff with the exact durable terminal identity expected, writer
        //◆               exclusion on the bound Commands prefix, and the exact original host (PID and birth)
        //◆               positively Exited or NotPresent. The observation does not open the Evidence stream.
        //◆   LeavesOpen: Future origin writes. The exclusion is a transient observation, never a lease.
        //◆ Meaning:
        //◆   From:       NeverActivated
        //◆   Warrants:   There was no activation expectation. The exact host was observed Exited and a readable source
        //◆               had no activation. NotPresent is not an exit observation. A missing source cannot establish no
        //◆               activation.
        //◆ Invariant:    Exactly one named blocker travels with an unsettled answer.
        //◆ BoundInference:
        //◆   From:       OriginWriterBusy.
        //◆   Warrants:   A writer now holds the exact origin after that host was observed gone.
        //◆   LeavesOpen: Whether later settlement will establish handoff or release.
        //◆ Duty:
        //◆   When:       An unsettled answer names OriginWriterBusy.
        //◆   Actor:      Handoff reader.
        //◆   Do:         Re-read only on this blocker and within the existing cut.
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
