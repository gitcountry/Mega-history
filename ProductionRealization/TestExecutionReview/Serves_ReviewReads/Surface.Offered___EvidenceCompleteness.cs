//◆ Scope: Assess promised evidence coverage from compact accepted facts and the frozen policy.

namespace Mega.TestExecutionReview.Serves_ReviewReads
{
    public interface IEvidenceCompleteness
    {
        //◆ Invariant:    Missing inputs stay unknown. Assessment is callable before finalization and requires resource
        //◆               observations for every execution. Finalized can settle pending materialization into missing.
        //◆ Invariant:    Optional evidence leaves automation outcome unchanged.
        CompletenessAssessment Assess(CompletenessFacts facts);
    }
}
