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
        { throw new NotImplementedException(); }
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
        { throw new NotImplementedException(); }
        public static ReviewReadsOffer Create(StorageRoot readRoot, IRecordRead record, ReviewReadLimits limits, TimeProvider time)
        { throw new NotImplementedException(); }
    }
}
