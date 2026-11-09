//◆ Scope:        Configured read concurrency, source page and output bounds without logical object-size charging.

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
        //◆ Meaning:
        //◆   From:       MaximumPageBytes.
        //◆   Warrants:   This bounds newly scanned ground for one admitted page. A replay to reach a fixed continuation
        //◆               remains under the original cut and spends no page allowance.
        //◆   Excludes:   A cap on how far the course may page.
        public long MaximumPageBytes { get; }
        public int SourcePageFacts { get; }
        public long SourcePageBytes { get; }
    }
}
