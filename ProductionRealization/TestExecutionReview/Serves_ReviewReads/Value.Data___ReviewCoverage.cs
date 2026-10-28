// ◆ Qualified coverage text pages for the existing complete overview wire representation.
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecutionReview.Serves_ReviewReads
{
    // [Constraint] Digests are expectations from the published overview, not qualification or read authority. Every
    //   call requalifies the same original source/foundation; an index is only a position within that list. Positive
    //   row and encoded-byte bounds admit whole strings only. The original Cut governs all internal source calls.
    public sealed class ReadReviewCoverageRequest
    {
        public ReadReviewCoverageRequest(ExecutionBinding binding, string sourceManifestDigest,
            string foundationDigest, long fromIndex, int maxItems, long maxPayloadBytes, MonotonicCut cut)
        { Binding = binding; SourceManifestDigest = sourceManifestDigest; FoundationDigest = foundationDigest;
            FromIndex = fromIndex; MaxItems = maxItems; MaxPayloadBytes = maxPayloadBytes; Cut = cut; }
        public ExecutionBinding Binding { get; }
        public string SourceManifestDigest { get; }
        public string FoundationDigest { get; }
        public long FromIndex { get; }
        public int MaxItems { get; }
        public long MaxPayloadBytes { get; }
        public MonotonicCut Cut { get; }
    }

    public enum ReviewCoverageStatus { Page, Missing, Absent, Unavailable, Expired, Cancelled, Refused }

    // [Constraint] Page contains qualified complete strings in original order, with present Empty at an established
    //   end. Total is the qualified count; NextIndex null establishes enumeration complete. A present NextIndex is
    //   strictly greater than FromIndex; an empty nonterminal page is not progress. A whole string that cannot fit is
    //   temporary Unavailable, never a truncated value or permanent cap. Missing preserves an originally encoded
    //   missing list, with no count or usable strings. Non-page statuses carry no usable text.
    //   The exact digests bind repeated fresh-process calls; they are never an owner-local continuation token.
    public sealed class ReviewCoveragePage
    {
        public ReviewCoveragePage(ReviewCoverageStatus status, string sourceManifestDigest, string foundationDigest,
            long fromIndex, long? total, ImmutableArray<string> coverageLimits, long? nextIndex)
        { Status = status; SourceManifestDigest = sourceManifestDigest; FoundationDigest = foundationDigest;
            FromIndex = fromIndex; Total = total; CoverageLimits = coverageLimits; NextIndex = nextIndex; }
        public ReviewCoverageStatus Status { get; }
        public string SourceManifestDigest { get; }
        public string FoundationDigest { get; }
        public long FromIndex { get; }
        public long? Total { get; }
        public ImmutableArray<string> CoverageLimits { get; }
        public long? NextIndex { get; }
    }
}
