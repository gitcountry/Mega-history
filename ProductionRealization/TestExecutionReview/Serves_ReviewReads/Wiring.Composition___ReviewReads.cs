//◆ Construct read-only review and the pure evidence assessment on the current fact sources.
//◆ Best-known arts: explicit composition; least authority.
//◇ Minimal sufficiency: no publication store, generic query engine or duplicated policy owner.
using System;
using System.Threading;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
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
        //◆ Worker receives the pure assessment without constructing any native review-read or pause owner.
        public static IEvidenceCompleteness CreateCompleteness()
        {
            IEvidenceCompleteness completeness;
            IReadinessRules readiness;
            Derives_ExecutionReadiness.UnitFactory.Create(out completeness, out readiness);
            return completeness;
        }
        //◆ One read-only composition over the record's own reader: the pure assessments are built once and handed to
        //◆ every owner that needs them, the review read is built before the two owners that observe through it, and
        //◆ each unit's own retirement is carried out so a caller can join all three without knowing who owns what.
        //◆ This wiring opens no file and starts no activity of its own.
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
