//◆ Actual row, fold, page, dispatch-window and output capacities; no estimated CLR memory graph.
using Mega.TestExecutionReview.Serves_ReviewReads;
namespace Mega.TestExecution.Runs_RuntimeCommands
{
    internal sealed class RuntimeResourceProfile
    {
        public RuntimeResourceProfile(
            long maximumRowBytes,
            ReviewReadLimits review,
            int dispatchWindowItems,
            int outputBufferBytes,
            long maximumOutputBytes)
        {
            MaximumRowBytes = maximumRowBytes;
            Review = review;
            DispatchWindowItems = dispatchWindowItems;
            OutputBufferBytes = outputBufferBytes;
            MaximumOutputBytes = maximumOutputBytes;
        }
        public long MaximumRowBytes { get; }
        public ReviewReadLimits Review { get; }
        public int DispatchWindowItems { get; }
        public int OutputBufferBytes { get; }
        public long MaximumOutputBytes { get; }
    }
}
