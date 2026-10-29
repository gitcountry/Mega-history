// ◆ Pure derivation of the review foundation from exact source facts.
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using System.Collections.Immutable;

namespace Mega.TestExecutionReview.Publishes_SealedReviewBundles.Derives_ReviewFoundation
{
    public interface IProjectionRules
    {
        // [Constraint] OrderRun: a permutation of one admitted bounded run; no source row is changed or discarded.
        //   Keys are actual command Admission.Revision/lifecycle Revision, command first, then source ordinal. Equal
        //   keys retain input order. The publisher applies the same comparison while merging every staged run.
        ImmutableArray<int> OrderRun(ImmutableArray<TimelineOrderKey> keys, int maxItems);
        int CompareTimelineOrder(TimelineOrderKey first, TimelineOrderKey second);
        // [Constraint] ProjectSpine: copy the qualified source header's original terminal, references, series, policy
        //   and completeness. No outcome election, invented legacy pin or ledger materialization; absent required
        //   header fields are rejected rather than completed. Callers stream the original qualified ledgers.
        ExecutionSpine ProjectSpine(SourceManifest source);
        // [Constraint] Success exactly for a Succeeded terminal; Failed/Interrupted stay FailureOrInterruption.
        ContentKind SelectContent(Mega.TestExecution.Maintains_ExecutionRecord.TerminalSnapshot terminal);
        // [Constraint] null exactly for Resolved; every other frozen kind retains its original disclosure.
        string PolicyLimit(Mega.TestExecution.Maintains_ExecutionRecord.FrozenPolicyResolution policy);
        // [Constraint] Preserve the gap's kind, source, requirement and represented interval, including unknown time.
        string GapLimit(EvidenceGap gap);

    }
}
