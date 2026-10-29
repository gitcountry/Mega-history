// ◆ Exclusive qualified item-use source and bounded original use pages for existing index output.
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;

namespace Mega.TestExecutionReview.Serves_ReviewReads
{
    public enum ReviewItemSourceKind { Publication, Inventory }

    // [Constraint] exactly one source arm, as captured for the index headers: a qualified original publication or
    //   the live inventory's exact captured pin. Constructors confer no qualification; null/foreign arms are refused.
    public sealed class ReviewItemSource
    {
        public ReviewItemSource(PublicationRef publication)
        { Kind = ReviewItemSourceKind.Publication; Publication = publication; }
        public ReviewItemSource(InventoryReadPin inventory)
        { Kind = ReviewItemSourceKind.Inventory; Inventory = inventory; }
        public ReviewItemSourceKind Kind { get; }
        public PublicationRef Publication { get; }
        public InventoryReadPin Inventory { get; }
    }

    // [Constraint] ParentItem is the complete qualified reference, never a name-only lookup. FromIndex is its
    //   original use ordinal within Source; positive limits admit whole uses and the original Cut governs the call.
    public sealed class ReadReviewItemUsesRequest
    {
        public ReadReviewItemUsesRequest(ExecutionBinding binding, ReviewItemSource source,
            EvidenceReference parentItem, long fromIndex, int maxItems, long maxPayloadBytes, MonotonicCut cut)
        { Binding = binding; Source = source; ParentItem = parentItem; FromIndex = fromIndex;
            MaxItems = maxItems; MaxPayloadBytes = maxPayloadBytes; Cut = cut; }
        public ExecutionBinding Binding { get; }
        public ReviewItemSource Source { get; }
        public EvidenceReference ParentItem { get; }
        public long FromIndex { get; }
        public int MaxItems { get; }
        public long MaxPayloadBytes { get; }
        public MonotonicCut Cut { get; }
    }

    public enum ReviewItemUsesStatus { Page, Missing, Unknown, Absent, Unavailable, Expired, Cancelled, Refused }

    // [Constraint] only Page carries qualified original uses, including null elements. Present Empty at the end is
    //   distinct from encoded Missing and unestablished Unknown. Total is established only when retained/qualified;
    //   NextIndex null means complete, otherwise it strictly advances FromIndex, with no empty nonterminal spin.
    //   Source and complete ParentItem echo the same pin/publication; a changed source is never silently substituted.
    public sealed class ReviewItemUsesPage
    {
        public ReviewItemUsesPage(ReviewItemUsesStatus status, ReviewItemSource source, EvidenceReference parentItem,
            long fromIndex, long? total, ImmutableArray<ItemUse> itemUses, long? nextIndex)
        { Status = status; Source = source; ParentItem = parentItem; FromIndex = fromIndex;
            Total = total; ItemUses = itemUses; NextIndex = nextIndex; }
        public ReviewItemUsesStatus Status { get; }
        public ReviewItemSource Source { get; }
        public EvidenceReference ParentItem { get; }
        public long FromIndex { get; }
        public long? Total { get; }
        public ImmutableArray<ItemUse> ItemUses { get; }
        public long? NextIndex { get; }
    }
}
