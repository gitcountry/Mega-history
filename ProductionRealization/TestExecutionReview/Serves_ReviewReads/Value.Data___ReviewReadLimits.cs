//◆ Configured read concurrency, source page and output bounds without logical object-size charging.

namespace Mega.TestExecutionReview.Serves_ReviewReads
{
    public sealed class ReviewReadLimits
    {
        public ReviewReadLimits(
            int maximumConcurrentReads,
            int maximumFoldEntries,
            int maximumPageItems,
            long maximumPageBytes,
            int sourcePageFacts,
            long sourcePageBytes)
        {
            MaximumConcurrentReads = maximumConcurrentReads;
            MaximumFoldEntries = maximumFoldEntries;
            MaximumPageItems = maximumPageItems;
            MaximumPageBytes = maximumPageBytes;
            SourcePageFacts = sourcePageFacts;
            SourcePageBytes = sourcePageBytes;
        }
        public int MaximumConcurrentReads { get; }
        public int MaximumFoldEntries { get; }
        public int MaximumPageItems { get; }
        //◆ Bounds one admitted page's own source reads. Replaying a fixed prefix to reach a continuation is not
        //◆ charged against it, so this bound cannot cap how far a course can page.
        public long MaximumPageBytes { get; }
        public int SourcePageFacts { get; }
        public long SourcePageBytes { get; }
    }
}
