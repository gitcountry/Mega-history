// ◆ Qualified portable review headers and bounded rows, including original legacy bundles and failure records.
using System;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;

namespace Mega.TestExecutionReview.Publishes_SealedReviewBundles
{
    public sealed class PublishedReviewEncoding
    {
        private PublishedReviewEncoding() { }
        public const int PagedBundle = 5;
    }

    // [Constraint] qualified original foundation file and complete file count, not the whole file table. Legacy bundle
    //   encodings1–4 establish execution id/source-manifest/file digests, not an absent activation or ER binding.
    public sealed class PublicationRef
    {
        public PublicationRef(string executionId, string namespaceName, string manifestDigest,
            PublishedFile foundationFile, long fileCount, int bundleEncoding)
        { ExecutionId = executionId; NamespaceName = namespaceName; ManifestDigest = manifestDigest;
            FoundationFile = foundationFile; FileCount = fileCount; BundleEncoding = bundleEncoding; }
        public string ExecutionId { get; }
        public string NamespaceName { get; }
        public string ManifestDigest { get; }
        public PublishedFile FoundationFile { get; }
        public long FileCount { get; }
        public int BundleEncoding { get; }
    }

    // [Constraint] row counts of the qualified representation; null retains a missing/unestablished list, never zero.
    public sealed class PublishedReviewCounts
    {
        public PublishedReviewCounts(long? timeline, long? index, long? jobs, long? triggers, long? gaps,
            long? coverageLimits)
        { Timeline = timeline; Index = index; Jobs = jobs; Triggers = triggers; Gaps = gaps;
            CoverageLimits = coverageLimits; }
        public long? Timeline { get; }
        public long? Index { get; }
        public long? Jobs { get; }
        public long? Triggers { get; }
        public long? Gaps { get; }
        public long? CoverageLimits { get; }
    }

    // [Constraint] no row ledgers. Source/Execution retain the seal's binding/pin only when actually encoded in the
    //   new representation; null for old bundles, whose original source digest/spine remain authoritative as retained.
    public sealed class ReviewHeader
    {
        public ReviewHeader(PublicationRef publication, ContentKind content, ExecutionSpine spine,
            PublishedReviewCounts counts, SealedSourceReference source, SealedExecution execution)
        { Publication = publication; Content = content; Spine = spine; Counts = counts; Source = source;
            Execution = execution; }
        public PublicationRef Publication { get; }
        public ContentKind Content { get; }
        public ExecutionSpine Spine { get; }
        public PublishedReviewCounts Counts { get; }
        public SealedSourceReference Source { get; }
        public SealedExecution Execution { get; }
    }

    // [Constraint] positive encoded-input bytes examined per call, including repeated passes. Too small for admitted
    //   progress is Unavailable(WorkBudget), never partial success.
    public sealed class PublicationReadWorkBudget
    {
        public PublicationReadWorkBudget(long maxInputBytes) { MaxInputBytes = maxInputBytes; }
        public long MaxInputBytes { get; }
    }

    // [Constraint] positive whole-row/output-encoding bounds; no partial row or silent omission fits a quota.
    //   Unavailable(PageBudget) distinguishes a row that cannot fit from Missing; decoded admission still applies.
    public sealed class PublicationReadPageBudget
    {
        public PublicationReadPageBudget(int maxItems, long maxPayloadBytes)
        { MaxItems = maxItems; MaxPayloadBytes = maxPayloadBytes; }
        public int MaxItems { get; }
        public long MaxPayloadBytes { get; }
    }

    // [Constraint] positive owner bounds, never raised by caller budgets. State bytes include headers/rows/derived
    //   output. The finite monotonic lifetime starts at admission, not renewed by polling; actual decoded accounting,
    //   values and legacy healthy progress require body-level proof rather than an encoded-size assertion.
    public sealed class PublicationReadAdmissionLimits
    {
        public PublicationReadAdmissionLimits(int maxReads, long maxStateBytesPerRead, long maxStateBytesTotal,
            long maxDecodedRowBytes, TimeSpan lifetime)
        { MaxReads = maxReads; MaxStateBytesPerRead = maxStateBytesPerRead; MaxStateBytesTotal = maxStateBytesTotal;
            MaxDecodedRowBytes = maxDecodedRowBytes; Lifetime = lifetime; }
        public int MaxReads { get; }
        public long MaxStateBytesPerRead { get; }
        public long MaxStateBytesTotal { get; }
        public long MaxDecodedRowBytes { get; }
        public TimeSpan Lifetime { get; }
    }

    // [Constraint] owner-issued token bound to operation/source/list/position/page limits, never a native handle or
    //   effect right. Release/eviction/lease expiry/restart makes it stale. Fresh CLI processes cannot resume it;
    //   public review continuations keep their own qualified source binding, not this private owner's in-memory
    //   lifetime.
    public sealed class PublicationReadCursor
    {
        public PublicationReadCursor(string token) { Token = token; }
        public string Token { get; }
    }

    // [Constraint] progress only, no usable header/row. Offset advances within a pass, CompletedPasses before restart;
    //   each call's original Cut/cancellation still decides it, and no quantum extends the admitted lifetime.
    public sealed class PublicationReadProgress
    {
        public PublicationReadProgress(long completedPasses, long nextInputOffset, PublicationReadCursor continuation)
        { CompletedPasses = completedPasses; NextInputOffset = nextInputOffset; Continuation = continuation; }
        public long CompletedPasses { get; }
        public long NextInputOffset { get; }
        public PublicationReadCursor Continuation { get; }
    }

    // [Constraint] Binding locates the configured namespace; it never supplies facts absent from legacy bytes.
    //   Null Continuation starts qualification. Positive WorkBudget is per-call; invalid fields are Refused(Invalid),
    //   unknown tokens stale and mismatched known-token fields Refused(Foreign). Constructors establish no facts.
    public sealed class ReadPublicationRequest
    {
        public ReadPublicationRequest(ExecutionBinding binding, PublicationReadWorkBudget workBudget,
            PublicationReadCursor continuation, MonotonicCut cut)
        { Binding = binding; WorkBudget = workBudget; Continuation = continuation; Cut = cut; }
        public ExecutionBinding Binding { get; }
        public PublicationReadWorkBudget WorkBudget { get; }
        public PublicationReadCursor Continuation { get; }
        public MonotonicCut Cut { get; }
    }

    public enum PublicationReadStatus
    {
        Found, Failed, Absent, Incomplete, Unavailable, Expired, Cancelled, Scanning, StaleContinuation, Refused
    }
    public enum PublicationReadIssue
    {
        None, Storage, ExpectedDataMissing, DigestMismatch, ReaderCapacity, PageBudget, WorkBudget,
        Invalid, Foreign, Corrupt, IncompatibleFormat
    }

    // [Constraint] Publication only for Found, qualified Failure only for Failed. Progress only for Scanning or
    //   retained on Expired/Cancelled, without usable facts; corruption never becomes Absent or an empty bundle.
    public sealed class PublicationAnswer
    {
        public PublicationAnswer(PublicationReadStatus status, PublicationRef publication, PublicationFailure failure,
            PublicationReadProgress progress, PublicationReadIssue issue)
        { Status = status; Publication = publication; Failure = failure; Progress = progress; Issue = issue; }
        public PublicationReadStatus Status { get; }
        public PublicationRef Publication { get; }
        public PublicationFailure Failure { get; }
        public PublicationReadProgress Progress { get; }
        public PublicationReadIssue Issue { get; }
    }

    // [Constraint] Header only for Found; progress-only retention follows PublicationAnswer, never a partial header.
    public sealed class FoundationAnswer
    {
        public FoundationAnswer(PublicationReadStatus status, ReviewHeader header, PublicationReadProgress progress,
            PublicationReadIssue issue)
        { Status = status; Header = header; Progress = progress; Issue = issue; }
        public PublicationReadStatus Status { get; }
        public ReviewHeader Header { get; }
        public PublicationReadProgress Progress { get; }
        public PublicationReadIssue Issue { get; }
    }

    public enum PublishedReviewList { Timeline, Index, Jobs, Triggers, Gaps, CoverageLimits, FailureItems, ItemUses }
    public enum PublicationPageEnd { More, Complete }

    // [Constraint] exactly one source arm. FailureItems uses the qualified original failure record, never a foundation;
    //   all other lists use Publication. Page limits/selection are cursor-bound; WorkBudget/Cut remain per-call.
    public sealed class ReadPublicationPageRequest
    {
        public ReadPublicationPageRequest(ExecutionBinding binding, PublicationRef publication,
            PublishedReviewList list, long fromIndex, PublicationReadPageBudget pageBudget,
            PublicationReadWorkBudget workBudget, PublicationReadCursor continuation, MonotonicCut cut)
        { Binding = binding; Publication = publication; List = list; FromIndex = fromIndex; PageBudget = pageBudget;
            WorkBudget = workBudget; Continuation = continuation; Cut = cut; }
        public ReadPublicationPageRequest(ExecutionBinding binding, PublicationFailure failure, long fromIndex,
            PublicationReadPageBudget pageBudget, PublicationReadWorkBudget workBudget,
            PublicationReadCursor continuation, MonotonicCut cut)
        { Binding = binding; Failure = failure; List = PublishedReviewList.FailureItems; FromIndex = fromIndex;
            PageBudget = pageBudget; WorkBudget = workBudget; Continuation = continuation; Cut = cut; }
        public ReadPublicationPageRequest(ExecutionBinding binding, PublicationRef publication,
            EvidenceReference parentItem, long fromIndex, PublicationReadPageBudget pageBudget,
            PublicationReadWorkBudget workBudget, PublicationReadCursor continuation, MonotonicCut cut)
        { Binding = binding; Publication = publication; ParentItem = parentItem; List = PublishedReviewList.ItemUses;
            FromIndex = fromIndex; PageBudget = pageBudget; WorkBudget = workBudget;
            Continuation = continuation; Cut = cut; }
        public ExecutionBinding Binding { get; }
        public PublicationRef Publication { get; }
        public PublicationFailure Failure { get; }
        // [Constraint] set only for ItemUses; the complete sealed item identity and original use ordinal are bound to
        //   this exact qualified publication and to any private continuation, never replaced with a newer item.
        public EvidenceReference ParentItem { get; }
        public PublishedReviewList List { get; }
        public long FromIndex { get; }
        public PublicationReadPageBudget PageBudget { get; }
        public PublicationReadWorkBudget WorkBudget { get; }
        public PublicationReadCursor Continuation { get; }
        public MonotonicCut Cut { get; }
    }

    // [Constraint] only the selected source/array arms are present; unselected default arrays are not empty ledgers.
    //   Original row order/content survives; More has a cursor bound to the NEXT ordinal (FromIndex plus selected
    //   array length), and that length is positive. Scanning resumes its unchanged requested ordinal. Complete has no
    //   cursor. Later pages keep source/parent/page limits/selector and the original lease; no page is a foundation.
    public sealed class PublicationPage
    {
        public PublicationPage(PublicationRef publication, long fromIndex, ImmutableArray<TimelineEntry> timeline,
            PublicationPageEnd end, PublicationReadCursor continuation)
        { Publication = publication; FromIndex = fromIndex; List = PublishedReviewList.Timeline; Timeline = timeline;
            End = end; Continuation = continuation; }
        public PublicationPage(PublicationRef publication, long fromIndex, ImmutableArray<IndexEntry> index,
            PublicationPageEnd end, PublicationReadCursor continuation)
        { Publication = publication; FromIndex = fromIndex; List = PublishedReviewList.Index; Index = index;
            End = end; Continuation = continuation; }
        public PublicationPage(PublicationRef publication, long fromIndex, ImmutableArray<SealedJob> jobs,
            PublicationPageEnd end, PublicationReadCursor continuation)
        { Publication = publication; FromIndex = fromIndex; List = PublishedReviewList.Jobs; Jobs = jobs;
            End = end; Continuation = continuation; }
        public PublicationPage(PublicationRef publication, long fromIndex, ImmutableArray<TriggerFact> triggers,
            PublicationPageEnd end, PublicationReadCursor continuation)
        { Publication = publication; FromIndex = fromIndex; List = PublishedReviewList.Triggers; Triggers = triggers;
            End = end; Continuation = continuation; }
        public PublicationPage(PublicationRef publication, long fromIndex, ImmutableArray<EvidenceGap> gaps,
            PublicationPageEnd end, PublicationReadCursor continuation)
        { Publication = publication; FromIndex = fromIndex; List = PublishedReviewList.Gaps; Gaps = gaps;
            End = end; Continuation = continuation; }
        public PublicationPage(PublicationRef publication, long fromIndex, ImmutableArray<string> coverageLimits,
            PublicationPageEnd end, PublicationReadCursor continuation)
        { Publication = publication; FromIndex = fromIndex; List = PublishedReviewList.CoverageLimits;
            CoverageLimits = coverageLimits; End = end; Continuation = continuation; }
        public PublicationPage(PublicationFailure failure, long fromIndex, ImmutableArray<EvidenceReference> failureItems,
            PublicationPageEnd end, PublicationReadCursor continuation)
        { Failure = failure; FromIndex = fromIndex; List = PublishedReviewList.FailureItems; FailureItems = failureItems;
            End = end; Continuation = continuation; }
        public PublicationPage(PublicationRef publication, EvidenceReference parentItem, long fromIndex,
            ImmutableArray<ItemUse> itemUses, PublicationPageEnd end, PublicationReadCursor continuation)
        { Publication = publication; ParentItem = parentItem; FromIndex = fromIndex; List = PublishedReviewList.ItemUses;
            ItemUses = itemUses; End = end; Continuation = continuation; }
        public PublicationRef Publication { get; }
        public PublicationFailure Failure { get; }
        public EvidenceReference ParentItem { get; }
        public PublishedReviewList List { get; }
        public long FromIndex { get; }
        public PublicationPageEnd End { get; }
        public PublicationReadCursor Continuation { get; }
        public ImmutableArray<TimelineEntry> Timeline { get; }
        public ImmutableArray<IndexEntry> Index { get; }
        // [Constraint] original sealed job links/disposition/output/windows/frames/producer/class and bounded attempt
        //   summary, unchanged; a legacy absent summary remains absent, not no attempts or a reread of live history.
        public ImmutableArray<SealedJob> Jobs { get; }
        // [Constraint] every original qualifying trigger, including no-footage cases and their named footage gap.
        public ImmutableArray<TriggerFact> Triggers { get; }
        public ImmutableArray<EvidenceGap> Gaps { get; }
        // [Constraint] sealed policy kind/reason when non-Resolved, then each gap's kind/source/requirement/interval in
        //   source order; no invented coverage fact. Legacy rows retain their original encoded text/order.
        public ImmutableArray<string> CoverageLimits { get; }
        public ImmutableArray<EvidenceReference> FailureItems { get; }
        // [Constraint] original use rows/order/defaults for ParentItem only; missing and unknown parent summaries
        //   never become an empty list or a positive complete-parent aggregate.
        public ImmutableArray<ItemUse> ItemUses { get; }
    }

    // [Constraint] Missing establishes an encoded missing list, never unreadability or inferred empty membership.
    public enum PublicationPageStatus
    {
        Page, Missing, Absent, Incomplete, Unavailable, Expired, Cancelled, Scanning, StaleContinuation, Refused
    }

    // [Constraint] Page only for Page status; progress-only retention follows PublicationAnswer, never selected rows.
    public sealed class PublicationPageAnswer
    {
        public PublicationPageAnswer(PublicationPageStatus status, PublicationPage page,
            PublicationReadProgress progress, PublicationReadIssue issue)
        { Status = status; Page = page; Progress = progress; Issue = issue; }
        public PublicationPageStatus Status { get; }
        public PublicationPage Page { get; }
        public PublicationReadProgress Progress { get; }
        public PublicationReadIssue Issue { get; }
    }
}
