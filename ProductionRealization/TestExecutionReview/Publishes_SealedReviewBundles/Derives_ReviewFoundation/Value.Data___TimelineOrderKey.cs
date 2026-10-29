// ◆ Canonical revision, command-first tie and original source ordinal of one timeline row.
namespace Mega.TestExecutionReview.Publishes_SealedReviewBundles.Derives_ReviewFoundation
{
    public sealed class TimelineOrderKey
    {
        public TimelineOrderKey(long revision, TimelineEntryKind kind, long sourceOrdinal)
        { Revision = revision; Kind = kind; SourceOrdinal = sourceOrdinal; }
        public long Revision { get; }
        public TimelineEntryKind Kind { get; }
        public long SourceOrdinal { get; }
    }
}
