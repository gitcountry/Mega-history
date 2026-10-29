// ◆ Qualified original publication-failure item pages for existing readiness output.
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;

namespace Mega.TestExecutionReview.Serves_ReviewReads
{
    // [Constraint] Failure is the compact recorded parent supplied as an expectation, not proof. Every read qualifies
    //   that original record's identity/format/length/digest and reason/source binding; no live inventory replacement.
    //   FromIndex is its original item ordinal; positive limits admit complete references under the original Cut.
    public sealed class ReadReviewFailureItemsRequest
    {
        public ReadReviewFailureItemsRequest(ExecutionBinding binding, PublicationFailure failure, long fromIndex,
            int maxItems, long maxPayloadBytes, MonotonicCut cut)
        { Binding = binding; Failure = failure; FromIndex = fromIndex; MaxItems = maxItems;
            MaxPayloadBytes = maxPayloadBytes; Cut = cut; }
        public ExecutionBinding Binding { get; }
        public PublicationFailure Failure { get; }
        public long FromIndex { get; }
        public int MaxItems { get; }
        public long MaxPayloadBytes { get; }
        public MonotonicCut Cut { get; }
    }

    public enum ReviewFailureItemsStatus { Page, Missing, Absent, Unavailable, Expired, Cancelled, Refused }

    // [Constraint] Page alone carries qualified complete references in original order; a complete end is present
    //   Empty with NextIndex null. A present NextIndex strictly advances FromIndex, never an empty nonterminal spin.
    //   Missing is an original encoded missing list, with no total/items; unreadable or unestablished is Unavailable.
    //   Page-fit pressure is temporary Unavailable, never truncation, permanent refusal or an invented zero count.
    //   Failure echoes the qualified ORIGINAL record, never the caller's expectation. Its ItemCount and Total agree,
    //   both null when complete enumeration was not retained; a caller-supplied zero establishes no count.
    public sealed class ReviewFailureItemsPage
    {
        public ReviewFailureItemsPage(ReviewFailureItemsStatus status, PublicationFailure failure, long fromIndex,
            long? total, ImmutableArray<EvidenceReference> items, long? nextIndex)
        { Status = status; Failure = failure; FromIndex = fromIndex; Total = total; Items = items; NextIndex = nextIndex; }
        public ReviewFailureItemsStatus Status { get; }
        public PublicationFailure Failure { get; }
        public long FromIndex { get; }
        public long? Total { get; }
        public ImmutableArray<EvidenceReference> Items { get; }
        public long? NextIndex { get; }
    }
}
