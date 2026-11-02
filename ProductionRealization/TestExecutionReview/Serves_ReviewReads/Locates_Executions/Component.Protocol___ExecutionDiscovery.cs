//◆ Match validated activations to explicit execution and external occurrence selection.
//◆ Best-known arts: read-only composition; bounded keyset pagination.
//◇ Minimal sufficiency: ordinary folders plus Record header reads replace the former catalogue.
using System;
using System.Threading;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;
namespace Mega.TestExecutionReview.Serves_ReviewReads.Locates_Executions
{
    internal sealed class ExecutionDiscovery : ILocateExecutions, IReviewRetirement
    {
        public ExecutionDiscovery(StorageRoot readRoot, IExecutionFolders folders, IRecordRead record, IReviewRead review,
            ReviewReadLimits limits)
        { throw new NotImplementedException(); }
        public LocateAnswer LocateExecutions(LocateRequest request, CancellationToken cancellation)
        { throw new NotImplementedException(); }
        public ReaderCloseAnswer Retire(MonotonicCut cut, CancellationToken cancellation)
        { throw new NotImplementedException(); }
    }
}
