//◆ Project bounded views from one selected fact-prefix pair.
//◆ Best-known arts: sequential folds; least authority; immutable selection.
//◇ Minimal sufficiency: no bundle store, history copies, generic uses or genesis scan for every returned row.
using System;
using System.Threading;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;
namespace Mega.TestExecutionReview.Serves_ReviewReads.Reads_ReviewSlices
{
    internal sealed class ReviewRetrieval : IReviewRead, IReviewRetirement
    {
        public ReviewRetrieval(StorageRoot readRoot, IRecordRead record, IQualifiedPayloadFiles payloads, ReadAdmission admission,
            IEvidenceCompleteness completeness, IReadinessRules readiness, ReviewReadLimits limits)
        { throw new NotImplementedException(); }
        public ReviewAnswer OpenReview(OpenReviewRequest request, CancellationToken cancellation)
        { throw new NotImplementedException(); }
        public ReviewSlice ReadReview(ReadReviewRequest request, CancellationToken cancellation)
        { throw new NotImplementedException(); }
        public ReviewFailureItemsPage ReadFailureItems(ReadReviewFailureItemsRequest request, CancellationToken cancellation)
        { throw new NotImplementedException(); }
        public SeriesAnswer ReadSeries(ReadSeriesRequest request, CancellationToken cancellation)
        { throw new NotImplementedException(); }
        public ReviewEvidenceAnswer ReadEvidence(ReviewEvidenceRequest request, CancellationToken cancellation)
        { throw new NotImplementedException(); }
        public ReaderCloseAnswer Retire(MonotonicCut cut, CancellationToken cancellation)
        { throw new NotImplementedException(); }
    }
}
