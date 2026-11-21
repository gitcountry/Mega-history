//◆ Scope: Construct bounded discovery with Record's own header reader.
using System;
using Mega.TestExecution.Keeps_ExecutionFacts;
namespace Mega.TestExecutionReview.Serves_ReviewReads.Locates_Executions
{
    public static class UnitFactory
    {
        public static void Create(IRecordRead record, IReviewRead review, ReviewReadLimits limits, TimeProvider time,
            out ILocateExecutions locate, out IReviewRetirement retirement)
        {
            ExecutionDiscovery discovery = new ExecutionDiscovery(new ExecutionFolders(time), record, review, limits);
            locate = discovery;
            retirement = discovery;
        }
    }
}
