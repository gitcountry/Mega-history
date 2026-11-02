//◆ Construct source-bound reads with one native payload owner.
//◆ Best-known arts: explicit composition; interface segregation.
//◇ Minimal sufficiency: existing pure assessment is received once rather than recreated for each view.
using System;
using System.Threading;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;
namespace Mega.TestExecutionReview.Serves_ReviewReads.Reads_ReviewSlices
{
    public static class UnitFactory
    {
        public static void Create(StorageRoot readRoot, IRecordRead record, IEvidenceCompleteness completeness, IReadinessRules readiness,
            ReviewReadLimits limits, TimeProvider time, out IReviewRead review, out IReviewRetirement retirement)
        {
            //◆ One payload owner and one admission owner per unit: the read and its retirement are the same instance,
            //◆ so closing admission and joining the retained custody cannot drift apart. The admission owner reads
            //◆ its own concurrency term; wiring calls no operation and weighs no limit.
            ReviewRetrieval retrieval = new ReviewRetrieval(readRoot, record, new QualifiedPayloadFiles(time),
                new ReadAdmission(limits), completeness, readiness, limits);
            review = retrieval;
            retirement = retrieval;
        }
    }
}
