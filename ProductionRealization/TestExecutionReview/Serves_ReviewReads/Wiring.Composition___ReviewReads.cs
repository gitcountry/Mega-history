//◆ Scope: Construct read-only review and the pure evidence assessment on the current fact sources.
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
        //◆ Scope: Compose foreign catalogue reads without a data root, or reuse native Record reads when supplied.
        public static void CreateCatalogue(StorageRoot readRoot, IRecordRead record, ReviewReadLimits limits,
            TimeProvider time, out ITestCatalogueRead catalogue, out ImmutableArray<IReviewRetirement> retirements)
        {
            ReviewReadsOffer native = readRoot == null || record == null ? null : Create(readRoot, record, limits, time);
            IReviewRetirement catalogueRetirement;
            Reads_TestCatalogue.UnitFactory.Create(readRoot, native == null ? null : native.Locate,
                native == null ? null : native.Review, time, out catalogue, out catalogueRetirement);
            retirements = native == null ? ImmutableArray.Create(catalogueRetirement)
                : ImmutableArray.Create(native.Retirements[0], native.Retirements[1], native.Retirements[2], catalogueRetirement);
        }

        //◆ Scope:        Give Worker the pure assessment without constructing native review-read or pause owners.
        public static IEvidenceCompleteness CreateCompleteness()
        {
            IEvidenceCompleteness completeness;
            IReadinessRules readiness;
            Derives_ExecutionReadiness.UnitFactory.Create(out completeness, out readiness);
            return completeness;
        }
        //◆ Scope:
        //◆   Covers:     Compose reads over Record's reader and carry the three unit retirements to the caller.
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
            Locates_Executions.UnitFactory.Create(record, review, limits, time, out locate, out locateRetirement);
            IFinalWait wait;
            IReviewRetirement waitRetirement;
            Waits_ForFinalReadiness.UnitFactory.Create(review, time, out wait, out waitRetirement);
            return new ReviewReadsOffer(locate, review, wait, completeness,
                ImmutableArray.Create(reviewRetirement, locateRetirement, waitRetirement));
        }
    }
}
