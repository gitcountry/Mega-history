// ◆ Location, review and final-wait requests and answers.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;

namespace Mega.TestExecutionReview.Serves_ReviewReads
{
    public sealed class LocateRequest
    {
        public LocateRequest(StorageRoot root, ExecutionSelector selector, int maxItems, long maxBytes, CatalogContinuation continuation, MonotonicCut cut)
        { Root = root; Selector = selector; MaxItems = maxItems; MaxBytes = maxBytes; Continuation = continuation; Cut = cut; }
        public StorageRoot Root { get; }
        public ExecutionSelector Selector { get; }
        public int MaxItems { get; }
        public long MaxBytes { get; }
        public CatalogContinuation Continuation { get; }
        public MonotonicCut Cut { get; }
    }

    public sealed class LocatedExecution
    {
        public LocatedExecution(CatalogItem item, Readiness readiness) { Item = item; Readiness = readiness; }
        public CatalogItem Item { get; }
        public Readiness Readiness { get; }
    }

    public enum LocateStatus { Page, Partial, Refused, Unavailable, Expired, Cancelled }

    public sealed class LocateAnswer
    {
        public LocateAnswer(LocateStatus status, ImmutableArray<LocatedExecution> items, bool traversalComplete, CatalogContinuation continuation, ImmutableArray<string> damagedKeys)
        { Status = status; Items = items; TraversalComplete = traversalComplete; Continuation = continuation; DamagedKeys = damagedKeys; }
        public LocateStatus Status { get; }
        public ImmutableArray<LocatedExecution> Items { get; }
        // [Constraint] as EnumerateResult.TraversalComplete; not membership at any instant.
        public bool TraversalComplete { get; }
        public CatalogContinuation Continuation { get; }
        // [Constraint] as EnumerateResult.DamagedKeys: each key of this page the catalog could not read as an
        //   execution.
        public ImmutableArray<string> DamagedKeys { get; }
    }

    public sealed class OpenReviewRequest
    {
        public OpenReviewRequest(ExecutionBinding binding, MonotonicCut cut) { Binding = binding; Cut = cut; }
        public ExecutionBinding Binding { get; }
        public MonotonicCut Cut { get; }
    }

    // [Constraint] a summary of the live record before the seal, never final. Counts.Triggers is 0 here because the
    //   ledger does not exist yet (it is derived once, at the seal), not because the execution has no triggers.
    public sealed class LiveSummary
    {
        public LiveSummary(string executionId, TerminalSnapshot terminal, Completeness completeness, ReviewCounts counts)
        { ExecutionId = executionId; Terminal = terminal; Completeness = completeness; Counts = counts; }
        public string ExecutionId { get; }
        public TerminalSnapshot Terminal { get; }
        public Completeness Completeness { get; }
        public ReviewCounts Counts { get; }
    }

    // [Constraint] how many rows each qualified list holds, so a reader pages them with ReadReview; never the rows
    //   themselves. Null preserves missing or unestablished legacy knowledge, never an invented zero.
    public sealed class ReviewCounts
    {
        public ReviewCounts(long? timeline, long? index, long? jobs, long? triggers, long? gaps) { Timeline = timeline; Index = index; Jobs = jobs; Triggers = triggers; Gaps = gaps; }
        public long? Timeline { get; }
        public long? Index { get; }
        public long? Jobs { get; }
        public long? Triggers { get; }
        public long? Gaps { get; }
    }

    // [Constraint] the compact published overview: the spine (terminal and its typed basis, policy, completeness,
    //   coverage limits, series reference), the counts and the digests that bind it; the rows are read by ReadReview.
    public sealed class ReviewOverview
    {
        public ReviewOverview(ExecutionSpine spine, ReviewCounts counts, string sourceManifestDigest, string foundationDigest) { Spine = spine; Counts = counts; SourceManifestDigest = sourceManifestDigest; FoundationDigest = foundationDigest; }
        public ExecutionSpine Spine { get; }
        public ReviewCounts Counts { get; }
        public string SourceManifestDigest { get; }
        public string FoundationDigest { get; }
    }

    public enum ReviewStatus { Found, Absent, Unavailable, Expired, Cancelled, Refused }

    public sealed class ReviewAnswer
    {
        public ReviewAnswer(ReviewStatus status, Readiness readiness, ReviewOverview overview, LiveSummary live, bool final) { Status = status; Readiness = readiness; Overview = overview; Live = live; Final = final; }
        public ReviewStatus Status { get; }
        public Readiness Readiness { get; }
        public ReviewOverview Overview { get; }
        public LiveSummary Live { get; }
        public bool Final { get; }
    }

    // [Constraint] a conjunction of optional constraints over the REQ-038 index fields; a null or empty list or a null
    //   time constrains nothing, and the sequence range 0 to long.MaxValue constrains nothing. Not a query language and
    //   not a fixed matrix of mandatory filters (REQ-013 O74). A row whose constrained field is unknown is excluded and
    //   counted in UnknownExcluded, never silent; a known non-match is excluded silently. Per list:
    //     Sequence range: timeline command by its Sequence; lifecycle fact and trigger by their Command; index entry by
    //       any use's Command; a row with no command context (every gap) is excluded and counted.
    //     Session: command by its result's (or Uncertain observations') Session; lifecycle fact by its Session;
    //       entry by its occurrence's Session; none known (every trigger and gap) is excluded and counted.
    //     Represented time: command Admission.Started, lifecycle Observed, entry Occurrence.Captured, trigger Observed,
    //       gap From..To overlapping the bounds; no time, another or an unestablished domain is excluded and counted.
    //     Roles, producer, availability, window: index entries only; when any is set, timeline and gaps are empty and
    //       triggers and jobs come only by relation to returned rows.
    //     Trigger ids: those triggers; the entries their jobs pin (window frames, verified output); their jobs; the
    //       timeline commands they name; the gaps named by their FootageGapId or CoverageGapId.
    //     Gaps only: returns the matching Gaps only (a gap names no entry).
    public sealed class ReviewFilter
    {
        public ReviewFilter(long fromSequence, long toSequence, ImmutableArray<ItemRole> roles, bool gapsOnly, Mega.SharedPrimitives.Derives_ObservationTiming.ObservationTime capturedFrom, Mega.SharedPrimitives.Derives_ObservationTiming.ObservationTime capturedTo, ImmutableArray<string> producerIds, ImmutableArray<SealedPayload> availability, ImmutableArray<string> windowIds, ImmutableArray<string> triggerIds, ImmutableArray<string> sessionIds)
        { FromSequence = fromSequence; ToSequence = toSequence; Roles = roles; GapsOnly = gapsOnly; CapturedFrom = capturedFrom; CapturedTo = capturedTo; ProducerIds = producerIds; Availability = availability; WindowIds = windowIds; TriggerIds = triggerIds; SessionIds = sessionIds; }
        public long FromSequence { get; }
        public long ToSequence { get; }
        public ImmutableArray<ItemRole> Roles { get; }
        public bool GapsOnly { get; }
        // [Constraint] the bounds address the stored producing clock domain and its coordinate units, taken from the
        //   data being queried: a stored observation, or a known stored anchor plus an offset in its units. The reading
        //   process's own clock is not an anchor (its domain differs). An entry of another domain, or under a bound
        //   with an unestablished domain, is excluded and counted in UnknownExcluded; no UTC-to-monotonic guess is
        //   made. Bound and row compare on ReceiptTick (the represented point), within one non-empty
        //   ClockDomain.
        public Mega.SharedPrimitives.Derives_ObservationTiming.ObservationTime CapturedFrom { get; }
        public Mega.SharedPrimitives.Derives_ObservationTiming.ObservationTime CapturedTo { get; }
        public ImmutableArray<string> ProducerIds { get; }
        public ImmutableArray<SealedPayload> Availability { get; }
        public ImmutableArray<string> WindowIds { get; }
        public ImmutableArray<string> TriggerIds { get; }
        // [Constraint] the occurrence's session (Occurrence.Session.SessionId); an entry with no known session is
        //   excluded and counted in UnknownExcluded when this is set.
        public ImmutableArray<string> SessionIds { get; }
    }

    public sealed class ReadReviewRequest
    {
        public ReadReviewRequest(ExecutionBinding binding, ReviewFilter filter, int maxItems, string continuation, MonotonicCut cut) { Binding = binding; Filter = filter; MaxItems = maxItems; Continuation = continuation; Cut = cut; }
        public ExecutionBinding Binding { get; }
        public ReviewFilter Filter { get; }
        public int MaxItems { get; }
        public string Continuation { get; }
        public MonotonicCut Cut { get; }
    }

    public sealed class ReviewSlice
    {
        public ReviewSlice(ReviewStatus status, ReviewFilter applied, bool final, ImmutableArray<TimelineEntry> timeline, ImmutableArray<IndexEntry> index, ImmutableArray<SealedJob> jobs, ImmutableArray<TriggerFact> triggers, ImmutableArray<EvidenceGap> gaps, int unknownExcluded, string continuation)
        { Status = status; Applied = applied; Final = final; Timeline = timeline; Index = index; Jobs = jobs; Triggers = triggers; Gaps = gaps; UnknownExcluded = unknownExcluded; Continuation = continuation; }
        public ReviewSlice(ReviewStatus status, ReviewFilter applied, bool final, ImmutableArray<TimelineEntry> timeline,
            ImmutableArray<IndexEntry> index, ImmutableArray<SealedJob> jobs, ImmutableArray<TriggerFact> triggers,
            ImmutableArray<EvidenceGap> gaps, int unknownExcluded, string continuation, ReviewItemSource itemSource)
        { Status = status; Applied = applied; Final = final; Timeline = timeline; Index = index; Jobs = jobs;
            Triggers = triggers; Gaps = gaps; UnknownExcluded = unknownExcluded; Continuation = continuation;
            ItemSource = itemSource; }
        public ReviewStatus Status { get; }
        // [Constraint] the selection actually applied, echoed as data (the disclosed selection); with Continuation it
        //   says this is a bounded slice, never the whole case.
        public ReviewFilter Applied { get; }
        // [Constraint] true when served from the published foundation; false for a live read before publication (not
        //   final).
        public bool Final { get; }
        public ImmutableArray<TimelineEntry> Timeline { get; }
        public ImmutableArray<IndexEntry> Index { get; }
        // [Constraint] for usable index headers, the exact source their complete parent/use summaries came from;
        //   follow-up uses must use this context. It is retrieval context, not another V1 wire field or authority.
        public ReviewItemSource ItemSource { get; }
        // [Constraint] the sealed jobs that pin any returned index entry (or match a trigger constraint), so job,
        //   trigger, window and frame links are traversable from the slice.
        public ImmutableArray<SealedJob> Jobs { get; }
        // [Constraint] the ledger triggers matching the trigger constraint, or relating to a returned command or job; a
        //   trigger with no footage is returned with its FootageGapId, never omitted.
        public ImmutableArray<TriggerFact> Triggers { get; }
        // [Constraint] the gaps matching the filter (all of them for GapsOnly), each with its source, requirement and
        //   interval.
        public ImmutableArray<EvidenceGap> Gaps { get; }
        // [Constraint] entries left out only because a constrained field was unknown for them (no capture time, another
        //   clock domain); counted, never silently treated as matching or as absent.
        public int UnknownExcluded { get; }
        // [Constraint] null when the selection has no further row; it resumes only under the same filter and the same
        //   source: the exact captured immutable ER/EI prefixes or the same qualified publication. Later appends need
        //   a fresh traversal. Another filter/source or obsolete token without those pins is Refused; an unavailable
        //   original prefix stays non-success, never a newer replacement or a falsely complete empty selection.
        public string Continuation { get; }
    }

    public sealed class ReviewEvidenceRequest
    {
        public ReviewEvidenceRequest(ExecutionBinding binding, EvidenceReference item, long offset, long maxBytes, MonotonicCut cut) { Binding = binding; Item = item; Offset = offset; MaxBytes = maxBytes; Cut = cut; }
        public ExecutionBinding Binding { get; }
        public EvidenceReference Item { get; }
        public long Offset { get; }
        public long MaxBytes { get; }
        public MonotonicCut Cut { get; }
    }

    public sealed class ReviewEvidenceAnswer
    {
        public ReviewEvidenceAnswer(PayloadStatus status, ImmutableArray<byte> bytes, string sha256, RetainedDataUnavailableReason unavailable) { Status = status; Bytes = bytes; Sha256 = sha256; Unavailable = unavailable; }
        public PayloadStatus Status { get; }
        public ImmutableArray<byte> Bytes { get; }
        public string Sha256 { get; }
        public RetainedDataUnavailableReason Unavailable { get; }
    }

    public sealed class FinalWaitRequest
    {
        public FinalWaitRequest(ImmutableArray<ExecutionBinding> selection, TimeSpan budget, TimeSpan poll) { Selection = selection; Budget = budget; Poll = poll; }
        public ImmutableArray<ExecutionBinding> Selection { get; }
        public TimeSpan Budget { get; }
        public TimeSpan Poll { get; }
    }

    public enum FinalWaitExit { Ready = 0, TerminalFailedOrIncomplete = 1, InvalidOrReportFailure = 2, DeadlineUnresolved = 3 }

    public sealed class FinalWaitAnswer
    {
        public FinalWaitAnswer(FinalWaitExit exit, ImmutableArray<Readiness> readiness) { Exit = exit; Readiness = readiness; }
        public FinalWaitExit Exit { get; }
        public ImmutableArray<Readiness> Readiness { get; }
    }
}
