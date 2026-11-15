//◆ Scope: Observe the original live host release from its exact Commands handoff prefix.
using System.Threading;

namespace Mega.TestExecution.Settles_ExecutionObligations
{
    public interface ILiveHandoff
    {
        //◆ ReadSettlement [REQ-017, REQ-034]
        //◆ BoundInference:
        //◆   From:       Discharged.
        //◆   Warrants:   Writer exclusion on the bound Commands prefix, and a handoff there naming that extent's
        //◆               first accepted terminal by its full basis and the activation's own host, which is the exact
        //◆               original host (PID and birth) asked about. Any terminal reported for the activation is that
        //◆               accepted one. The host was positively Exited or NotPresent, or it still lives and the
        //◆               handoff is the acknowledged activation's live one with observed foreground cleanup.
        //◆               Exclusion is an observation of that read, never a lease.
        //◆   LeavesOpen: Whether a later writer will append at the origin.
        //◆ BoundInference:
        //◆   From:       NeverActivated
        //◆   Warrants:   There was no activation expectation. The exact host was observed Exited and a readable source
        //◆               had no activation. NotPresent is not an exit observation. A missing source cannot establish no
        //◆               activation.
        //◆ Invariant:    Exactly one named blocker travels with an unsettled answer.
        //◆ BoundInference:
        //◆   From:       OriginWriterBusy.
        //◆   Warrants:   A writer now holds the exact origin after that host was observed gone, or after a terminal
        //◆               became durable in the bound extent.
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
