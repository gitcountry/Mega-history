//◆ Scope:        Construct read-only review and the pure evidence assessment on the current fact sources.
//◆ Best-known arts: explicit composition; least authority.
//◇ Minimal sufficiency: no publication store, generic query engine or duplicated policy owner.
using System;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;
namespace Mega.TestExecutionReview.Serves_ReviewReads
{
    public sealed class ReviewReadsOffer
    {
        public ReviewReadsOffer(ILocateExecutions locate, IReviewRead review, IFinalWait wait,
            IEvidenceCompleteness completeness, ImmutableArray<IReviewRetirement> retirements)
        {
            Locate = locate;
            Review = review;
            Wait = wait;
            Completeness = completeness;
            Retirements = retirements;
        }
        public ILocateExecutions Locate { get; }
        public IReviewRead Review { get; }
        public IFinalWait Wait { get; }
        public IEvidenceCompleteness Completeness { get; }
        public ImmutableArray<IReviewRetirement> Retirements { get; }
    }
    public static class ReviewReadsBox
    {
        //◆ Scope:        Give Worker the pure assessment without constructing native review-read or pause owners.
        public static IEvidenceCompleteness CreateCompleteness()
        {
            IEvidenceCompleteness completeness;
            IReadinessRules readiness;
            Derives_ExecutionReadiness.UnitFactory.Create(out completeness, out readiness);
            return completeness;
        }
        //◆ Scope:
        //◆   Owns:       Compose reads over Record's reader and carry the three unit retirements to the caller.
        //◆   Excludes:   File I/O and active work during construction.
        public static ReviewReadsOffer Create(StorageRoot readRoot, IRecordRead record, ReviewReadLimits limits, TimeProvider time)
        {
            IEvidenceCompleteness completeness;
            IReadinessRules readiness;
            Derives_ExecutionReadiness.UnitFactory.Create(out completeness, out readiness);
            IReviewRead review;
            IReviewRetirement reviewRetirement;
            Reads_ReviewSlices.UnitFactory.Create(readRoot, record, completeness, readiness, limits, time,
                out review, out reviewRetirement);
            ILocateExecutions locate;
            IReviewRetirement locateRetirement;
            Locates_Executions.UnitFactory.Create(readRoot, record, review, limits, time, out locate, out locateRetirement);
            IFinalWait wait;
            IReviewRetirement waitRetirement;
            Waits_ForFinalReadiness.UnitFactory.Create(review, time, out wait, out waitRetirement);
            return new ReviewReadsOffer(locate, review, wait, completeness,
                ImmutableArray.Create(reviewRetirement, locateRetirement, waitRetirement));
        }
    }
}
