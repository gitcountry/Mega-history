//◆ Scope: Assess promised evidence coverage from compact accepted facts and the frozen policy.

namespace Mega.TestExecutionReview.Serves_ReviewReads
{
    public interface IEvidenceCompleteness
    {
        //◆ Invariant:    Missing inputs stay unknown. Completeness assessment is independent of Finalized and requires
        //◆               resource observations for every execution.
        //◆ Invariant:    Optional evidence leaves automation outcome unchanged.
        CompletenessAssessment Assess(CompletenessFacts facts);
    }
}
