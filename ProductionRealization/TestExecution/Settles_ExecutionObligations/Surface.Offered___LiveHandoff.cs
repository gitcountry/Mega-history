//◆ Observe the original live host release from its exact Commands handoff prefix.
//◆ Best-known arts: read-only settlement; exact process identity; observation distinct from durability.
//◇ Minimal sufficiency: Commands and the exact host suffice; no Evidence, epoch or ownership lock.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecution.Settles_ExecutionObligations
{
    public interface ILiveHandoff
    {
        //◆ ReadSettlement [REQ-017, REQ-034]: Discharged requires all of a valid handoff read at the origin with
        //◆  a durable terminal basis whose identity is positively the expected one, the origin's own writer
        //◆  exclusion on the exact Commands prefix this answer bound, and the exact original host (PID and birth)
        //◆  observed positively Exited or NotPresent. Unknown or Alive is insufficient, and the exclusion is one
        //◆  transient origin observation, never a lease: no answer promises the origin can never be written again.
        //◆ NeverActivated additionally requires no activation expectation at all, an actually observed Exited
        //◆  host and a readable source holding no activation row. NotPresent is never a death and never a
        //◆  never-activated witness, and an absent source is no proof that no activation existed.
        //◆ Excludes: it settles original live source release and handoff only. It establishes no foreground
        //◆  cleanup, terminal delivery, evidence completeness, background completion or whole-execution
        //◆  settlement; each stays with its actual owner, and a receiving gate combines those obligations with
        //◆  this answer before it opens. Settled is never read as all work done.
        SettlementAnswer ReadSettlement(SettlementRequest request, CancellationToken cancellation);
    }
}
