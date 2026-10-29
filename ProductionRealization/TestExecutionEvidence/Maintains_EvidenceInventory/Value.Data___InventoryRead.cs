// ◆ Bounded live inventory selections at one validated prefix, without a whole snapshot or use list.
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory
{
    public sealed class InventoryReadPin
    {
        public InventoryReadPin(ExecutionBinding binding, long revision, long committedEndOffset, string tailDigest)
        { Binding = binding; Revision = revision; CommittedEndOffset = committedEndOffset; TailDigest = tailDigest; }
        public ExecutionBinding Binding { get; }
        public long Revision { get; }
        public long CommittedEndOffset { get; }
        public string TailDigest { get; }
    }

    // [Constraint] supplied expectations apply together; null ExactPin/MinimumRevision0 imposes no such expectation.
    //   An exact pin reads that immutable prefix, never a newer substitute or authority to mutate it.
    public sealed class InventoryReadExpectation
    {
        public InventoryReadExpectation(InventoryReadPin exactPin, long minimumRevision)
        { ExactPin = exactPin; MinimumRevision = minimumRevision; }
        public InventoryReadPin ExactPin { get; }
        public long MinimumRevision { get; }
    }

    public enum EvidenceReadKind
    {
        Summary, Job, Item, JobCleanup, ProducersPage, ItemsPage, GapsPage, JobsPage, OpenCleanupPage, ItemUsesPage
    }

    // [Constraint] only the named arm's key is populated. Job/Item match the full qualified reference, with execution
    //   id's ASCII-case rule and other fields exact; no same-id borrowing. JobCleanup selects that job's one scratch
    //   duty, including Done. ItemUsesPage names that full parent's uses in original ordinal order, not a role query.
    public sealed class EvidenceReadSelection
    {
        private EvidenceReadSelection(EvidenceReadKind kind, JobRef job, EvidenceReference item)
        { Kind = kind; Job = job; Item = item; }
        public EvidenceReadKind Kind { get; }
        public JobRef Job { get; }
        public EvidenceReference Item { get; }
        public static EvidenceReadSelection ForSummary()
        { return new EvidenceReadSelection(EvidenceReadKind.Summary, null, null); }
        public static EvidenceReadSelection ForJob(JobRef job)
        { return new EvidenceReadSelection(EvidenceReadKind.Job, job, null); }
        public static EvidenceReadSelection ForItem(EvidenceReference item)
        { return new EvidenceReadSelection(EvidenceReadKind.Item, null, item); }
        public static EvidenceReadSelection ForJobCleanup(JobRef job)
        { return new EvidenceReadSelection(EvidenceReadKind.JobCleanup, job, null); }
        public static EvidenceReadSelection ForProducers()
        { return new EvidenceReadSelection(EvidenceReadKind.ProducersPage, null, null); }
        public static EvidenceReadSelection ForItems()
        { return new EvidenceReadSelection(EvidenceReadKind.ItemsPage, null, null); }
        public static EvidenceReadSelection ForGaps()
        { return new EvidenceReadSelection(EvidenceReadKind.GapsPage, null, null); }
        public static EvidenceReadSelection ForJobs()
        { return new EvidenceReadSelection(EvidenceReadKind.JobsPage, null, null); }
        public static EvidenceReadSelection ForOpenCleanup()
        { return new EvidenceReadSelection(EvidenceReadKind.OpenCleanupPage, null, null); }
        public static EvidenceReadSelection ForItemUses(EvidenceReference item)
        { return new EvidenceReadSelection(EvidenceReadKind.ItemUsesPage, null, item); }
    }

    // [Constraint] complete selected-prefix knowledge, never high water/request lengths. Null is unestablished, not
    //   zero or clean census. PendingJobs counts Pending/Processing; OpenCleanup includes every !Done duty after seal.
    public sealed class EvidenceReadCounts
    {
        public EvidenceReadCounts(long? producers, long? items, long? gaps, long? jobs, long? pendingJobs,
            long? openCleanup)
        { Producers = producers; Items = items; Gaps = gaps; Jobs = jobs; PendingJobs = pendingJobs;
            OpenCleanup = openCleanup; }
        public long? Producers { get; }
        public long? Items { get; }
        public long? Gaps { get; }
        public long? Jobs { get; }
        public long? PendingJobs { get; }
        public long? OpenCleanup { get; }
    }

    public sealed class EvidenceSummary
    {
        public EvidenceSummary(EvidenceStage stage, SampleSeriesReference series, Handoff handoff,
            string sealedManifestDigest, Completeness completeness, EvidenceReadCounts counts)
        { Stage = stage; Series = series; Handoff = handoff; SealedManifestDigest = sealedManifestDigest;
            Completeness = completeness; Counts = counts; }
        public EvidenceStage Stage { get; }
        public SampleSeriesReference Series { get; }
        public Handoff Handoff { get; }
        public string SealedManifestDigest { get; }
        public Completeness Completeness { get; }
        public EvidenceReadCounts Counts { get; }
    }

    // [Constraint] owner-memory token only, bound to operation/binding/pin/selection/position/page limits. No native
    //   handle/effect authority. Release/eviction/clock expiry/restart makes it stale; no fresh-process resume promise.
    //   Admission/physical reclamation follows the shared owner-wide SourceReadAdmissionLimits, not a timer or GC cut.
    public sealed class EvidenceReadCursor
    {
        public EvidenceReadCursor(string token) { Token = token; }
        public string Token { get; }
    }

    // [Constraint] no selected facts. Offset advances within a pass, CompletedPasses before restarting offset;
    //   per-call budgets/cuts never extend the original admitted lifetime.
    public sealed class EvidenceReadProgress
    {
        public EvidenceReadProgress(long completedPasses, long nextInputOffset, EvidenceReadCursor continuation)
        { CompletedPasses = completedPasses; NextInputOffset = nextInputOffset; Continuation = continuation; }
        public long CompletedPasses { get; }
        public long NextInputOffset { get; }
        public EvidenceReadCursor Continuation { get; }
    }

    // [Constraint] nonnegative FromIndex is0 for Summary/exact rows, otherwise the original row/use ordinal. Null
    //   Continuation begins a read; known-token fields must match, except each call's WorkBudget/Cut. Invalid/missing
    //   required fields are Refused(Invalid); unknown tokens stale. Limits only narrow owner-wide read admission.
    public sealed class ReadEvidenceRequest
    {
        public ReadEvidenceRequest(ExecutionBinding binding, InventoryReadExpectation expected,
            EvidenceReadSelection selection, long fromIndex, SourceReadPageBudget pageBudget,
            SourceReadWorkBudget workBudget, EvidenceReadCursor continuation, MonotonicCut cut)
        { Binding = binding; Expected = expected; Selection = selection; FromIndex = fromIndex;
            PageBudget = pageBudget; WorkBudget = workBudget; Continuation = continuation; Cut = cut; }
        public ExecutionBinding Binding { get; }
        public InventoryReadExpectation Expected { get; }
        public EvidenceReadSelection Selection { get; }
        // [Constraint] original traversal start, retained unchanged while a cursor is used.
        public long FromIndex { get; }
        public SourceReadPageBudget PageBudget { get; }
        public SourceReadWorkBudget WorkBudget { get; }
        public EvidenceReadCursor Continuation { get; }
        public MonotonicCut Cut { get; }
    }

    // [Constraint] exactly the selected payload arm is present. Known keys retain first-encounter/latest-row
    //   replacement; gaps retain accepted append order. OpenCleanup filters !Done without reordering; ItemUses keeps
    //   the qualified parent's original ordinal order. More requires a cursor, Complete none; no full use list hides
    //   in an item header. Exact Job/Item/JobCleanup selects one full row and Complete, Summary has no array.
    public sealed class EvidenceReadPage
    {
        public EvidenceReadPage(InventoryReadPin pin, EvidenceReadSelection selection, EvidenceSummary summary)
        { Pin = pin; Selection = selection; Summary = summary; End = SourcePageEnd.Complete; }
        public EvidenceReadPage(InventoryReadPin pin, EvidenceReadSelection selection, long fromIndex,
            ImmutableArray<ProducerSummary> producers, SourcePageEnd end, EvidenceReadCursor continuation)
        { Pin = pin; Selection = selection; FromIndex = fromIndex; Producers = producers; End = end;
            Continuation = continuation; }
        public EvidenceReadPage(InventoryReadPin pin, EvidenceReadSelection selection, long fromIndex,
            ImmutableArray<ItemSummary> items, SourcePageEnd end, EvidenceReadCursor continuation)
        { Pin = pin; Selection = selection; FromIndex = fromIndex; Items = items; End = end;
            Continuation = continuation; }
        public EvidenceReadPage(InventoryReadPin pin, EvidenceReadSelection selection, long fromIndex,
            ImmutableArray<EvidenceGap> gaps, SourcePageEnd end, EvidenceReadCursor continuation)
        { Pin = pin; Selection = selection; FromIndex = fromIndex; Gaps = gaps; End = end;
            Continuation = continuation; }
        public EvidenceReadPage(InventoryReadPin pin, EvidenceReadSelection selection, long fromIndex,
            ImmutableArray<JobSummary> jobs, SourcePageEnd end, EvidenceReadCursor continuation)
        { Pin = pin; Selection = selection; FromIndex = fromIndex; Jobs = jobs; End = end;
            Continuation = continuation; }
        public EvidenceReadPage(InventoryReadPin pin, EvidenceReadSelection selection, long fromIndex,
            ImmutableArray<CleanupDuty> cleanup, SourcePageEnd end, EvidenceReadCursor continuation)
        { Pin = pin; Selection = selection; FromIndex = fromIndex; Cleanup = cleanup; End = end;
            Continuation = continuation; }
        public EvidenceReadPage(InventoryReadPin pin, EvidenceReadSelection selection, long fromIndex,
            ImmutableArray<ItemUse> itemUses, SourcePageEnd end, EvidenceReadCursor continuation)
        { Pin = pin; Selection = selection; FromIndex = fromIndex; ItemUses = itemUses; End = end;
            Continuation = continuation; }
        public InventoryReadPin Pin { get; }
        public EvidenceReadSelection Selection { get; }
        // [Constraint] start of this page's current unfiltered source interval, possibly before its first returned
        //   OpenCleanup row. The cursor carries the next position; never infer it from filtered row count.
        public long FromIndex { get; }
        public SourcePageEnd End { get; }
        public EvidenceReadCursor Continuation { get; }
        public EvidenceSummary Summary { get; }
        public ImmutableArray<ProducerSummary> Producers { get; }
        public ImmutableArray<ItemSummary> Items { get; }
        public ImmutableArray<EvidenceGap> Gaps { get; }
        public ImmutableArray<JobSummary> Jobs { get; }
        public ImmutableArray<CleanupDuty> Cleanup { get; }
        public ImmutableArray<ItemUse> ItemUses { get; }
    }

    public enum EvidenceSelectionIssue { None, KeyUnavailable }

    // [Constraint] a fully validated conclusion, not selected rows. Missing scratch duty can be established absence;
    //   a keyless legacy set that prevents a truthful answer is Unknown, never invented empty/absence.
    public sealed class EvidenceReadConclusion
    {
        public EvidenceReadConclusion(InventoryReadPin pin, EvidenceReadSelection selection, EvidenceSelectionIssue issue)
        { Pin = pin; Selection = selection; Issue = issue; }
        public InventoryReadPin Pin { get; }
        public EvidenceReadSelection Selection { get; }
        public EvidenceSelectionIssue Issue { get; }
    }

    public enum EvidenceReadStatus
    {
        Ready, Absent, SelectionAbsent, SelectionUnknown, Changing, Unavailable, Refused, Expired, Cancelled,
        Scanning, StaleContinuation
    }

    // [Constraint] Page only for Ready, Conclusion only for SelectionAbsent/Unknown; Progress only for Scanning or
    //   retained on Expired/Cancelled. Unread/corrupt/incompatible data is not Absent; temporary ReaderCapacity is
    //   Unavailable, never a permanent Refused. Values supplied by a caller never authenticate a retained fact.
    public sealed class EvidenceAnswer
    {
        public EvidenceAnswer(EvidenceReadStatus status, EvidenceReadPage page, EvidenceReadConclusion conclusion,
            EvidenceReadProgress progress, SourceReadIssue issue)
        { Status = status; Page = page; Conclusion = conclusion; Progress = progress; Issue = issue; }
        public EvidenceReadStatus Status { get; }
        public EvidenceReadPage Page { get; }
        public EvidenceReadConclusion Conclusion { get; }
        public EvidenceReadProgress Progress { get; }
        public SourceReadIssue Issue { get; }
    }
}
