// ◆ Pure derivation of the review foundation from exact source facts.
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;

namespace Mega.TestExecutionReview.Publishes_SealedReviewBundles.Derives_ReviewFoundation
{
    public interface IProjectionRules
    {
        // [Constraint] a pure function of the immutable sealed manifest alone (its entries, uses, payload states, jobs,
        //   trigger ledger, frozen policy resolution, gaps, completeness, series and frozen execution facts); the same
        //   manifest always gives the same foundation and digest.
        ReviewFoundation Derive(SourceManifest source);
    }
}
