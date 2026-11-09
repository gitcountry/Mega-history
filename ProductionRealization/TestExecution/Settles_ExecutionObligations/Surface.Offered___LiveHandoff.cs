//◆ Scope: Observe the original live host release from its exact Commands handoff prefix.
//◆ Best-known arts: read-only settlement; exact process identity; observation distinct from durability.
//◇ Minimal sufficiency: Commands and the exact host suffice; no Evidence, epoch or ownership lock.
using System.Threading;

namespace Mega.TestExecution.Settles_ExecutionObligations
{
    public interface ILiveHandoff
    {
        //◆ ReadSettlement [REQ-017, REQ-034]
        //◆ Meaning:
        //◆   From:       Discharged
        //◆   Warrants:   all of a valid handoff read at the origin with a durable terminal basis whose identity
        //◆               is positively the expected one, the origin's own writer exclusion on the exact Commands
        //◆               prefix this answer bound, and the exact original host (PID and birth) observed
        //◆               positively Exited or NotPresent.
        //◆   Excludes:   Unknown or Alive is insufficient, and the exclusion is one transient origin
        //◆               observation, never a lease: no answer promises the origin can never be written again.
        //◆ Meaning:
        //◆   From:       NeverActivated
        //◆   Warrants:   additionally no activation expectation at all, an actually observed Exited host and a
        //◆               readable source holding no activation row.
        //◆   Excludes:   NotPresent is never a death and never a never-activated witness, and an absent source
        //◆               is no proof that no activation existed.
        //◆ Invariant:    Exactly one named blocker travels with an unsettled answer.
        //◆ Meaning:
        //◆   From:       OriginWriterBusy, the only blocker of an unsettled answer a caller may read again.
        //◆   Warrants:   some writer holds the exact origin now, after that host was observed gone, so a
        //◆               caller that reads again reads only on it and within its own existing cut.
        //◆   Excludes:   a handoff, a release or a promise of one. HandoffNotBound, TerminalNotDurable,
        //◆               TerminalMismatch and OriginalHostMayStillWrite answer this execution's durable facts
        //◆               or an unestablished observation, and neither they nor an absent or Unavailable
        //◆               answer is read again here.
        //◆ Scope:
        //◆   Owns:       original live source release and handoff only.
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
