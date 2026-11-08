//◆ Assess promised evidence coverage from compact accepted facts and the frozen policy.
//◆ Best-known arts: functional core; single policy owner; interface segregation.
//◇ Minimal sufficiency: Worker and Review share one calculation with no source I/O or finalization prerequisite.

namespace Mega.TestExecutionReview.Serves_ReviewReads
{
    public interface IEvidenceCompleteness
    {
        //◆ Missing inputs remain unknown; Finalized is deliberately not an input to the assessment used to finalize.
        //◆ Resource observations are required for every execution; optional evidence never changes automation outcome.
        CompletenessAssessment Assess(CompletenessFacts facts);
    }
}
