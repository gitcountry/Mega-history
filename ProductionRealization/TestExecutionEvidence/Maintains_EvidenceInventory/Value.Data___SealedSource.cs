// ◆ Qualified sealed-source headers and bounded rows, including original embedded legacy sources.
using System;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory
{
    public sealed class SealedSourceEncoding
    {
        private SealedSourceEncoding() { }
        public const int PinnedManifest = 7;
        public const int PinnedInventoryFrame = 8;
    }

    public enum SealedExecutionStorage { PinnedHistory, LegacyEmbedded }

    // [Constraint] only the execution header actually retained by manifest encodings1–6. No activation, closure or ER
    //   end offset/tail digest is invented from its revision, external references, terminal or embedded row counts.
    public sealed class LegacySealedExecutionHeader
    {
        public LegacySealedExecutionHeader(long historyRevision, ExternalReferences externalReferences,
            TerminalSnapshot terminal)
        { HistoryRevision = historyRevision; ExternalReferences = externalReferences; Terminal = terminal; }
        public long HistoryRevision { get; }
        public ExternalReferences ExternalReferences { get; }
        public TerminalSnapshot Terminal { get; }
    }

    // [Constraint] exactly one storage arm. PinnedHistory carries the verified summary of its exact pin; LegacyEmbedded
    //   retains only its original header and obtains rows from the sealed inventory, without requiring an ER root.
    public sealed class SealedExecution
    {
        public SealedExecution(ExecutionHistoryPin pin, ExecutionSummary summary)
        { Storage = SealedExecutionStorage.PinnedHistory; Pin = pin; Summary = summary; }
        public SealedExecution(LegacySealedExecutionHeader legacy)
        { Storage = SealedExecutionStorage.LegacyEmbedded; Legacy = legacy; }
        public SealedExecutionStorage Storage { get; }
        public ExecutionHistoryPin Pin { get; }
        public ExecutionSummary Summary { get; }
        public LegacySealedExecutionHeader Legacy { get; }
    }

    // [Constraint] identity authenticated by the inventory owner, not caller authority. ManifestEncoding is the
    //   original digest encoding (1–6 embedded, 7 pinned); Binding is verified from the inventory frame, never inferred
    //   from ER.
    public sealed class SealedSourceReference
    {
        public SealedSourceReference(ExecutionBinding binding, string manifestDigest, long inventoryRevision,
            int manifestEncoding)
        { Binding = binding; ManifestDigest = manifestDigest; InventoryRevision = inventoryRevision;
            ManifestEncoding = manifestEncoding; }
        public ExecutionBinding Binding { get; }
        public string ManifestDigest { get; }
        public long InventoryRevision { get; }
        public int ManifestEncoding { get; }
    }

    // [Constraint] counts of source rows, not command high water or distinct sequence count. Null preserves a missing
    //   or unestablished ledger; zero means established present Empty. No count manufactures row content or absence.
    public sealed class SealedSourceCounts
    {
        public SealedSourceCounts(long? commands, long? lifecycle, long? entries, long? jobs, long? triggers, long? gaps)
        { Commands = commands; Lifecycle = lifecycle; Entries = entries; Jobs = jobs; Triggers = triggers; Gaps = gaps; }
        public long? Commands { get; }
        public long? Lifecycle { get; }
        public long? Entries { get; }
        public long? Jobs { get; }
        public long? Triggers { get; }
        public long? Gaps { get; }
    }

    // [Constraint] immutable descriptor, not storage for ledgers. The original manifest digest binds all rows/header
    //   under its original encoding; no later cleanup, read or version change restamps it. New seals bind the exact
    //   ER pin/summary; legacy seals retain their embedded source and original missing-field interpretations.
    public sealed class SourceManifest
    {
        public SourceManifest(SealedSourceReference reference, SealedSourceCounts counts,
            FrozenPolicyResolution policy, SampleSeriesReference series, Completeness completeness,
            SealedExecution execution)
        { Reference = reference; Counts = counts; Policy = policy; Series = series; Completeness = completeness;
            Execution = execution; }
        public SealedSourceReference Reference { get; }
        public SealedSourceCounts Counts { get; }
        // [Constraint] frozen policy unchanged, including non-Resolved kind/reason; never resolved again on read.
        public FrozenPolicyResolution Policy { get; }
        public SampleSeriesReference Series { get; }
        public Completeness Completeness { get; }
        public SealedExecution Execution { get; }
    }

    // [Constraint] positive encoded-input bytes examined per call, including repeated passes. A quantum too small
    //   for admitted progress is Unavailable(WorkBudget), not a partial successful answer.
    public sealed class SourceReadWorkBudget
    {
        public SourceReadWorkBudget(long maxInputBytes) { MaxInputBytes = maxInputBytes; }
        public long MaxInputBytes { get; }
    }

    // [Constraint] positive whole-row/output-encoding bounds; no partial row fits a quota. A row that cannot fit is
    //   Unavailable(PageBudget), not truncated or missing. Owner decoded-state capacity independently remains binding.
    public sealed class SourceReadPageBudget
    {
        public SourceReadPageBudget(int maxItems, long maxPayloadBytes)
        { MaxItems = maxItems; MaxPayloadBytes = maxPayloadBytes; }
        public int MaxItems { get; }
        public long MaxPayloadBytes { get; }
    }

    // [Constraint] positive owner admission, independent of writer state; caller budgets only narrow it. Owner
    //   construction refuses limits unable to reserve one full per-read allowance plus fixed owner accounting.
    //   This does not guarantee that every row or native/provider graph fits the chosen allowance. Accounted
    //   bytes include rows/output/derived state. Lifetime begins on the owner's monotonic clock and is not renewed by
    //   polling. Account live and sealed reads together. Remove expired admissions before each new admission decision;
    //   expired entries alone never cause ReaderCapacity. Clock expiry ends usability; derived bytes are reclaimed on
    //   completion/Release/sweep/eviction within these bounds, without a timer or exact-GC promise. Concrete decoded
    //   accounting/legacy progress need body-level proof, not encoded-size inference.
    public sealed class SourceReadAdmissionLimits
    {
        public SourceReadAdmissionLimits(int maxReads, long maxStateBytesPerRead, long maxStateBytesTotal,
            long maxDecodedRowBytes, TimeSpan lifetime)
        { MaxReads = maxReads; MaxStateBytesPerRead = maxStateBytesPerRead; MaxStateBytesTotal = maxStateBytesTotal;
            MaxDecodedRowBytes = maxDecodedRowBytes; Lifetime = lifetime; }
        public int MaxReads { get; }
        public long MaxStateBytesPerRead { get; }
        public long MaxStateBytesTotal { get; }
        public long MaxDecodedRowBytes { get; }
        public TimeSpan Lifetime { get; }
    }

    // [Constraint] value token for trusted owner state, bound to operation/source/list/position/page limits; no
    //   handle. Release/eviction/lease expiry/owner restart makes it stale, never absent. No cross-process progress is
    //   promised.
    public sealed class SourceReadCursor
    {
        public SourceReadCursor(string token) { Token = token; }
        public string Token { get; }
    }

    // [Constraint] no selected facts. Admitted progress advances offset within a pass, then CompletedPasses before
    //   restarting offset; a quantum is not a new Cut, and a new call cannot extend the original admitted lifetime.
    public sealed class SourceReadProgress
    {
        public SourceReadProgress(long completedPasses, long nextInputOffset, SourceReadCursor continuation)
        { CompletedPasses = completedPasses; NextInputOffset = nextInputOffset; Continuation = continuation; }
        public long CompletedPasses { get; }
        public long NextInputOffset { get; }
        public SourceReadCursor Continuation { get; }
    }

    public sealed class OpenSourceRequest
    {
        public OpenSourceRequest(ExecutionBinding binding, string manifestDigest, SourceReadWorkBudget workBudget,
            SourceReadCursor continuation, MonotonicCut cut)
        { Binding = binding; ManifestDigest = manifestDigest; WorkBudget = workBudget; Continuation = continuation;
            Cut = cut; }
        public ExecutionBinding Binding { get; }
        public string ManifestDigest { get; }
        public SourceReadWorkBudget WorkBudget { get; }
        public SourceReadCursor Continuation { get; }
        public MonotonicCut Cut { get; }
    }

    public enum SourceStatus { Opened, NotSealed, Unavailable, Refused, Expired, Cancelled, Scanning, StaleContinuation }
    public enum SourceReadIssue
    {
        None, Storage, ExpectedDataMissing, DigestMismatch, ReaderCapacity, PageBudget, WorkBudget,
        Invalid, Foreign, Corrupt, IncompatibleFormat
    }

    // [Constraint] Manifest only when Opened; Progress only when Scanning or retained on Expired/Cancelled, without
    //   usable facts. Invalid request/cursor-field mismatch is Refused; unknown token is StaleContinuation.
    public sealed class SourceAnswer
    {
        public SourceAnswer(SourceStatus status, SourceManifest manifest, SourceReadProgress progress,
            SourceReadIssue issue)
        { Status = status; Manifest = manifest; Progress = progress; Issue = issue; }
        public SourceStatus Status { get; }
        public SourceManifest Manifest { get; }
        public SourceReadProgress Progress { get; }
        public SourceReadIssue Issue { get; }
    }

    public enum SealedSourceList { Commands, Lifecycle, Entries, Jobs, Triggers, Gaps, ItemUses }
    public enum SourcePageEnd { More, Complete }

    public sealed class ReadSourcePageRequest
    {
        public ReadSourcePageRequest(SealedSourceReference source, SealedSourceList list, long fromIndex,
            SourceReadPageBudget pageBudget, SourceReadWorkBudget workBudget, SourceReadCursor continuation,
            MonotonicCut cut)
        { Source = source; List = list; FromIndex = fromIndex; PageBudget = pageBudget; WorkBudget = workBudget;
            Continuation = continuation; Cut = cut; }
        public ReadSourcePageRequest(SealedSourceReference source, EvidenceReference parentItem, long fromIndex,
            SourceReadPageBudget pageBudget, SourceReadWorkBudget workBudget, SourceReadCursor continuation,
            MonotonicCut cut)
        { Source = source; List = SealedSourceList.ItemUses; ParentItem = parentItem; FromIndex = fromIndex;
            PageBudget = pageBudget; WorkBudget = workBudget; Continuation = continuation; Cut = cut; }
        public SealedSourceReference Source { get; }
        public SealedSourceList List { get; }
        // [Constraint] required only for ItemUses: the full qualified parent, never an ItemId-only match. FromIndex
        //   then names its original use ordinal, bound to this exact sealed source; no sorting or deduplication.
        public EvidenceReference ParentItem { get; }
        // [Constraint] original query start, unchanged with a continuation; the returned page names its advancing
        //   ordinal.
        public long FromIndex { get; }
        public SourceReadPageBudget PageBudget { get; }
        public SourceReadWorkBudget WorkBudget { get; }
        public SourceReadCursor Continuation { get; }
        public MonotonicCut Cut { get; }
    }

    // [Constraint] only the named array arm is present; default in an unselected arm is not an empty source ledger.
    //   Rows keep source order/content, including legacy unknowns. More has a cursor; Complete has none. Commands
    //   retain known-key first-encounter/latest replacement; lifecycle preserves every append, including repeated ids.
    public sealed class SealedSourcePage
    {
        public SealedSourcePage(SealedSourceReference source, long fromIndex, ImmutableArray<CommandFact> commands,
            SourcePageEnd end, SourceReadCursor continuation)
        { Source = source; FromIndex = fromIndex; List = SealedSourceList.Commands; Commands = commands;
            End = end; Continuation = continuation; }
        public SealedSourcePage(SealedSourceReference source, long fromIndex, ImmutableArray<LifecycleFact> lifecycle,
            SourcePageEnd end, SourceReadCursor continuation)
        { Source = source; FromIndex = fromIndex; List = SealedSourceList.Lifecycle; Lifecycle = lifecycle;
            End = end; Continuation = continuation; }
        public SealedSourcePage(SealedSourceReference source, long fromIndex, ImmutableArray<ManifestEntry> entries,
            SourcePageEnd end, SourceReadCursor continuation)
        { Source = source; FromIndex = fromIndex; List = SealedSourceList.Entries; Entries = entries;
            End = end; Continuation = continuation; }
        public SealedSourcePage(SealedSourceReference source, long fromIndex, ImmutableArray<SealedJob> jobs,
            SourcePageEnd end, SourceReadCursor continuation)
        { Source = source; FromIndex = fromIndex; List = SealedSourceList.Jobs; Jobs = jobs;
            End = end; Continuation = continuation; }
        public SealedSourcePage(SealedSourceReference source, long fromIndex, ImmutableArray<TriggerFact> triggers,
            SourcePageEnd end, SourceReadCursor continuation)
        { Source = source; FromIndex = fromIndex; List = SealedSourceList.Triggers; Triggers = triggers;
            End = end; Continuation = continuation; }
        public SealedSourcePage(SealedSourceReference source, long fromIndex, ImmutableArray<EvidenceGap> gaps,
            SourcePageEnd end, SourceReadCursor continuation)
        { Source = source; FromIndex = fromIndex; List = SealedSourceList.Gaps; Gaps = gaps;
            End = end; Continuation = continuation; }
        public SealedSourcePage(SealedSourceReference source, EvidenceReference parentItem, long fromIndex,
            ImmutableArray<ItemUse> itemUses, SourcePageEnd end, SourceReadCursor continuation)
        { Source = source; ParentItem = parentItem; FromIndex = fromIndex; List = SealedSourceList.ItemUses;
            ItemUses = itemUses; End = end; Continuation = continuation; }
        public SealedSourceReference Source { get; }
        public SealedSourceList List { get; }
        public EvidenceReference ParentItem { get; }
        public long FromIndex { get; }
        public SourcePageEnd End { get; }
        public SourceReadCursor Continuation { get; }
        public ImmutableArray<CommandFact> Commands { get; }
        public ImmutableArray<LifecycleFact> Lifecycle { get; }
        public ImmutableArray<ManifestEntry> Entries { get; }
        public ImmutableArray<SealedJob> Jobs { get; }
        // [Constraint] the qualifying trigger ledger frozen from original facts/policy, including triggers with no
        //   footage; never reconstructed from evidence acceptance or a later history prefix.
        public ImmutableArray<TriggerFact> Triggers { get; }
        public ImmutableArray<EvidenceGap> Gaps { get; }
        public ImmutableArray<ItemUse> ItemUses { get; }
    }

    // [Constraint] Missing is an established missing ledger, never an unreadable/unqualified source or inferred zero.
    public enum SourcePageStatus { Page, Missing, Scanning, Unavailable, Refused, Expired, Cancelled, StaleContinuation }

    // [Constraint] Page only for Page status; progress-only retention follows SourceAnswer, never selected facts.
    public sealed class SourcePageAnswer
    {
        public SourcePageAnswer(SourcePageStatus status, SealedSourcePage page, SourceReadProgress progress,
            SourceReadIssue issue)
        { Status = status; Page = page; Progress = progress; Issue = issue; }
        public SourcePageStatus Status { get; }
        public SealedSourcePage Page { get; }
        public SourceReadProgress Progress { get; }
        public SourceReadIssue Issue { get; }
    }
}
