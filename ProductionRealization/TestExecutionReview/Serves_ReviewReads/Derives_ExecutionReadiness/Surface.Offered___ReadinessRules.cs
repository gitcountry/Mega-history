//◆ Pure readiness derivation from the three owners' read answers.
using System.Collections.Immutable;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;

namespace Mega.TestExecutionReview.Serves_ReviewReads.Derives_ExecutionReadiness
{
    public interface IReadinessRules
    {
        //◆ in this order: Published when the publication reads Found (the bundle stays readable after its
        //◆  source is gone); FinalizationFailed when it reads Failed; ActivationAbsent when the history reads
        //◆  definitively Absent for an indexed invocation (unresolved, never terminal); Running before a terminal; with
        //◆  a terminal, an Incomplete publication is Unavailable(PublicationIncomplete) and any other unreadable one
        //◆  Unavailable(ReadFailed); then a frozen policy that is Invalid, Incompatible or Unavailable is
        //◆  Unavailable(PolicyResolutionFailed) (NoConfiguredCoverage is not a failure); with a terminal and the
        //◆  inventory present, TerminalPendingWork (including zero jobs and before handoff) with every pending reason
        //◆  and each pending job's own reason; with a terminal and the inventory absent (no publication record, which
        //◆  would have taken precedence above), Unavailable(AcceptanceUnknown), never HandoffNotBound (the handoff's
        //◆  only record is that inventory) and never ExpectedRecordMissing on the strength of the frozen activation,
        //◆  which pins only the history; Unavailable(ReadFailed) for a failed read; Unavailable(ExpectedRecordMissing)
        //◆  only for a record its own surviving reference pins: the history under a frozen activation, a payload under
        //◆  a sealed entry (each pin: ReadinessUnavailable).
        //◆ Ready inputs contain qualified summaries only. PendingJobs is the complete ordered set at
        //◆  that inventory pin, with the qualified pending count unchanged; default or disagreement is unreadable,
        //◆  never empty. This rule performs no read, clock observation or acquisition.
        Readiness Derive(ReadExecutionResult history, EvidenceAnswer evidence, PublicationAnswer publication,
            ImmutableArray<PendingJob> pendingJobs);
    }
}
