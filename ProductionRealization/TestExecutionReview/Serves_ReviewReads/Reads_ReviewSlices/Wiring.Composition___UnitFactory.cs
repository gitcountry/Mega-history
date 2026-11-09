//◆ Scope:        Construct source-bound reads with one native payload owner.
//◆ Best-known arts: explicit composition; interface segregation.
//◇ Minimal sufficiency: existing pure assessment is received once rather than recreated for each view.
using System;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;
namespace Mega.TestExecutionReview.Serves_ReviewReads.Reads_ReviewSlices
{
    public static class UnitFactory
    {
        public static void Create(StorageRoot readRoot, IRecordRead record, IEvidenceCompleteness completeness, IReadinessRules readiness,
            ReviewReadLimits limits, TimeProvider time, out IReviewRead review, out IReviewRetirement retirement)
        {
            //◆ Invariant:    Read admission and retirement share one payload owner and one admission owner. The
            //◆               admission owner interprets the concurrency term.
            ReviewRetrieval retrieval = new ReviewRetrieval(readRoot, record, new QualifiedPayloadFiles(time),
                new ReadAdmission(limits), completeness, readiness, limits);
            review = retrieval;
            retirement = retrieval;
        }
    }
}
