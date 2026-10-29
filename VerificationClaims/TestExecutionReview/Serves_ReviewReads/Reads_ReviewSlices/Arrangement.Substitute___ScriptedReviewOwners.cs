// ◆ Per-case source summaries/rows and recorded public calls, without deriving the subject's filter or relations.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;
using Mega.TestExecutionReview.Serves_ReviewReads;
using Mega.TestExecutionReview.Serves_ReviewReads.Derives_ExecutionReadiness;

namespace Mega.Tests.TestExecutionReview.Serves_ReviewReads.Reads_ReviewSlices
{
    internal sealed class SeenCall
    {
        internal SeenCall(string read, MonotonicCut cut, CancellationToken token) { Read = read; Cut = cut; Token = token; }
        internal string Read { get; }
        internal MonotonicCut Cut { get; }
        internal CancellationToken Token { get; }
    }

    // [Constraint] All arrays are finite TEST INPUT. The subject receives only current public summary/page values.
    //   Captured old-prefix versions are case-local immutable input, never a second production reader/ledger or
    //   resource proof. A missing scripted operation throws; Silence explicitly models an owner answering nothing.
    internal sealed class ScriptedReviewOwners : IExecutionRead, IEvidenceRead, IPublicationRead, IReadinessObservation
    {
        private sealed class HistoryVersion
        {
            internal ReadExecutionResult Answer;
            internal ImmutableArray<CommandFact> Commands;
            internal ImmutableArray<LifecycleFact> Events;
        }
        private sealed class InventoryVersion
        {
            internal EvidenceAnswer Answer;
            internal ImmutableArray<ItemSummary> Items;
            internal ImmutableArray<JobSummary> Jobs;
            internal ImmutableArray<EvidenceGap> Gaps;
            internal ReviewItemRows Uses;
        }
        private readonly List<string> _calls = new List<string>();
        private readonly List<SeenCall> _seen = new List<SeenCall>();
        private readonly HashSet<string> _silent = new HashSet<string>();
        private readonly Dictionary<string, HistoryVersion> _histories = new Dictionary<string, HistoryVersion>();
        private readonly Dictionary<string, InventoryVersion> _inventories = new Dictionary<string, InventoryVersion>();
        private readonly ReviewItemRows _uses;
        internal ScriptedReviewOwners(ReviewItemRows uses) { _uses = uses; }
        internal ReadExecutionResult History { get; set; }
        internal EvidenceAnswer Evidence { get; set; }
        internal PublicationAnswer Publication { get; set; }
        internal FoundationAnswer Foundation { get; set; }
        internal ImmutableArray<CommandFact> Commands = ImmutableArray<CommandFact>.Empty;
        internal ImmutableArray<LifecycleFact> Events = ImmutableArray<LifecycleFact>.Empty;
        internal ImmutableArray<ItemSummary> Items = ImmutableArray<ItemSummary>.Empty;
        internal ImmutableArray<JobSummary> Jobs = ImmutableArray<JobSummary>.Empty;
        internal ImmutableArray<EvidenceGap> Gaps = ImmutableArray<EvidenceGap>.Empty;
        internal ImmutableArray<TimelineEntry> Timeline = ImmutableArray<TimelineEntry>.Empty;
        internal ImmutableArray<IndexEntry> Index = ImmutableArray<IndexEntry>.Empty;
        internal ImmutableArray<SealedJob> PublishedJobs = ImmutableArray<SealedJob>.Empty;
        internal ImmutableArray<TriggerFact> Triggers = ImmutableArray<TriggerFact>.Empty;
        internal ImmutableArray<EvidenceGap> PublishedGaps = ImmutableArray<EvidenceGap>.Empty;
        internal ImmutableArray<string> Coverage = ImmutableArray<string>.Empty;
        internal ImmutableArray<EvidenceReference> FailureItems = default(ImmutableArray<EvidenceReference>);
        internal SeriesAnswer InventorySeries { get; set; }
        internal SeriesAnswer PublishedSeries { get; set; }
        internal PayloadAnswer InventoryPayload { get; set; }
        internal PayloadAnswer PublishedPayload { get; set; }
        internal Readiness Derived { get; set; }
        internal ReadSeriesRequest InventorySeriesRequest { get; private set; }
        internal ReadSeriesRequest PublishedSeriesRequest { get; private set; }
        internal PayloadRequest PublishedPayloadRequest { get; private set; }
        internal readonly List<ExecutionReadCursor> ReleasedHistory = new List<ExecutionReadCursor>();
        internal readonly List<EvidenceReadCursor> ReleasedInventory = new List<EvidenceReadCursor>();
        internal readonly List<PublicationReadCursor> ReleasedPublication = new List<PublicationReadCursor>();
        internal Action<SeenCall> OnRead { get; set; }
        internal Func<ReadPublicationPageRequest, PublicationPageAnswer> PublicationPageOverride { get; set; }
        internal string[] Calls { get { return _calls.ToArray(); } }
        internal SeenCall[] Seen { get { return _seen.ToArray(); } }
        internal void Silence(string read) { _silent.Add(read); }
        internal void ForgetCapturedPrefixes() { _histories.Clear(); _inventories.Clear(); }
        internal void Capture()
        {
            if (History != null && History.Status == ReadExecutionStatus.Ready && History.Page != null)
            {
                string key = History.Page.Pin.TailDigest;
                if (!_histories.ContainsKey(key)) _histories.Add(key, new HistoryVersion { Answer = History, Commands = Commands, Events = Events });
            }
            if (Evidence != null && Evidence.Status == EvidenceReadStatus.Ready && Evidence.Page != null)
            {
                string key = Evidence.Page.Pin.TailDigest;
                if (!_inventories.ContainsKey(key)) _inventories.Add(key, new InventoryVersion { Answer = Evidence, Items = Items, Jobs = Jobs, Gaps = Gaps, Uses = _uses.Capture() });
            }
        }
        private T Answer<T>(string name, T answer, MonotonicCut cut, CancellationToken cancellation) where T : class
        {
            _calls.Add(name);
            var seen = new SeenCall(name, cut, cancellation); _seen.Add(seen);
            if (OnRead != null) OnRead(seen);
            if (_silent.Contains(name)) return null;
            if (answer == null) throw new InvalidOperationException(name + " was not scripted for this case");
            return answer;
        }
        public ReadinessObservation Observe(Mega.TestExecution.Enforces_SingleExecutionWriter.ExecutionBinding binding,
            MonotonicCut cut, CancellationToken cancellation)
        {
            Readiness derived = Answer("readiness", Derived, cut, cancellation);
            return derived == null ? null : new ReadinessObservation(History, Evidence, Publication,
                ImmutableArray<PendingJob>.Empty, derived);
        }
        public ReadExecutionResult ReadExecution(ReadExecutionRequest request, CancellationToken cancellation)
        {
            ReadExecutionResult scripted = Answer("history", History, request.Cut, cancellation);
            if (scripted == null) return null;
            HistoryVersion version;
            if (request.Expectation != null && request.Expectation.ExactPin != null)
            {
                if (!_histories.TryGetValue(request.Expectation.ExactPin.TailDigest, out version))
                    return new ReadExecutionResult(ReadExecutionStatus.Unavailable, ReadUnavailableReason.ExpectedRecordMissing, RefusalExplanation.None);
                scripted = version.Answer;
            }
            else version = scripted.Status == ReadExecutionStatus.Ready ? _histories[scripted.Page.Pin.TailDigest] : null;
            if (scripted.Status != ReadExecutionStatus.Ready || request.Selection.Kind == ExecutionReadKind.Summary) return scripted;
            int from = request.Continuation == null ? 0 : int.Parse(request.Continuation.Token.Substring(2), CultureInfo.InvariantCulture);
            if (request.Selection.Kind == ExecutionReadKind.CommandsPage)
            {
                ImmutableArray<CommandFact> rows = Page(version.Commands, from, request.PageBudget.MaxItems);
                bool more = !version.Commands.IsDefault && from + rows.Length < version.Commands.Length;
                return new ReadExecutionResult(new ExecutionReadPage(scripted.Page.Pin, request.Selection,
                    new CommandReadPage(rows, more ? ExecutionPageEnd.More : ExecutionPageEnd.Complete,
                        more ? new ExecutionReadCursor("h:" + (from + rows.Length)) : null)));
            }
            if (request.Selection.Kind == ExecutionReadKind.LifecyclePage)
            {
                ImmutableArray<LifecycleFact> rows = Page(version.Events, from, request.PageBudget.MaxItems);
                bool more = !version.Events.IsDefault && from + rows.Length < version.Events.Length;
                return new ReadExecutionResult(new ExecutionReadPage(scripted.Page.Pin, request.Selection,
                    new LifecycleReadPage(rows, more ? ExecutionPageEnd.More : ExecutionPageEnd.Complete,
                        more ? new ExecutionReadCursor("h:" + (from + rows.Length)) : null)));
            }
            throw new InvalidOperationException("unscripted history selection");
        }
        public void ReleaseRead(ExecutionReadCursor cursor) { ReleasedHistory.Add(cursor); }
        public EvidenceAnswer ReadEvidence(ReadEvidenceRequest request, CancellationToken cancellation)
        {
            EvidenceAnswer scripted = Answer("evidence", Evidence, request.Cut, cancellation);
            if (scripted == null) return null;
            InventoryVersion version;
            if (request.Expected != null && request.Expected.ExactPin != null)
            {
                if (!_inventories.TryGetValue(request.Expected.ExactPin.TailDigest, out version))
                    return new EvidenceAnswer(EvidenceReadStatus.Unavailable, null, null, null, SourceReadIssue.ExpectedDataMissing);
                scripted = version.Answer;
            }
            else version = scripted.Status == EvidenceReadStatus.Ready ? _inventories[scripted.Page.Pin.TailDigest] : null;
            if (scripted.Status != EvidenceReadStatus.Ready || request.Selection.Kind == EvidenceReadKind.Summary) return scripted;
            long from = request.FromIndex;
            int max = request.PageBudget.MaxItems;
            EvidenceReadPage page;
            if (request.Selection.Kind == EvidenceReadKind.ItemsPage || request.Selection.Kind == EvidenceReadKind.Item)
            {
                ImmutableArray<ItemSummary> all = version.Items;
                if (request.Selection.Kind == EvidenceReadKind.Item)
                {
                    var exact = new List<ItemSummary>();
                    foreach (ItemSummary item in all) if (item != null && Same(item.Item, request.Selection.Item)) exact.Add(item);
                    all = exact.ToImmutableArray();
                }
                ImmutableArray<ItemSummary> rows = Page(all, from, max);
                bool more = !all.IsDefault && from + rows.Length < all.Length;
                page = new EvidenceReadPage(scripted.Page.Pin, request.Selection, from, rows,
                    more ? SourcePageEnd.More : SourcePageEnd.Complete, more ? new EvidenceReadCursor("i:" + (from + rows.Length)) : null);
            }
            else if (request.Selection.Kind == EvidenceReadKind.JobsPage)
            {
                var rows = Page(version.Jobs, from, max); bool more = !version.Jobs.IsDefault && from + rows.Length < version.Jobs.Length;
                page = new EvidenceReadPage(scripted.Page.Pin, request.Selection, from, rows,
                    more ? SourcePageEnd.More : SourcePageEnd.Complete, more ? new EvidenceReadCursor("j:" + (from + rows.Length)) : null);
            }
            else if (request.Selection.Kind == EvidenceReadKind.GapsPage)
            {
                var rows = Page(version.Gaps, from, max); bool more = !version.Gaps.IsDefault && from + rows.Length < version.Gaps.Length;
                page = new EvidenceReadPage(scripted.Page.Pin, request.Selection, from, rows,
                    more ? SourcePageEnd.More : SourcePageEnd.Complete, more ? new EvidenceReadCursor("g:" + (from + rows.Length)) : null);
            }
            else if (request.Selection.Kind == EvidenceReadKind.ItemUsesPage)
            {
                var all = version.Uses.Get(request.Selection.Item); var rows = Page(all, from, max);
                bool more = !all.IsDefault && from + rows.Length < all.Length;
                page = new EvidenceReadPage(scripted.Page.Pin, request.Selection, from, rows,
                    more ? SourcePageEnd.More : SourcePageEnd.Complete, more ? new EvidenceReadCursor("u:" + (from + rows.Length)) : null);
            }
            else throw new InvalidOperationException("unscripted inventory selection");
            return new EvidenceAnswer(EvidenceReadStatus.Ready, page, null, null, SourceReadIssue.None);
        }
        public void ReleaseEvidenceRead(EvidenceReadCursor cursor) { ReleasedInventory.Add(cursor); }
        public PayloadAnswer ReadPayload(PayloadRequest request, CancellationToken cancellation) { return Answer("payload", InventoryPayload, request.Cut, cancellation); }
        public SourceAnswer OpenSource(OpenSourceRequest request, CancellationToken cancellation) { throw new InvalidOperationException("review never opens the sealed source"); }
        public SourcePageAnswer ReadSourcePage(ReadSourcePageRequest request, CancellationToken cancellation) { throw new InvalidOperationException("review never opens the sealed source"); }
        public void ReleaseSourceRead(SourceReadCursor cursor) { throw new InvalidOperationException("review never opens the sealed source"); }
        public PublicationAnswer ReadPublication(ReadPublicationRequest request, CancellationToken cancellation) { return Answer("publication", Publication, request.Cut, cancellation); }
        public FoundationAnswer ReadFoundation(ReadPublicationRequest request, CancellationToken cancellation) { return Answer("foundation", Foundation, request.Cut, cancellation); }
        public PublicationPageAnswer ReadPublicationPage(ReadPublicationPageRequest request, CancellationToken cancellation)
        {
            if (request.List == PublishedReviewList.FailureItems)
            {
                PublicationAnswer failure = Answer("publication-page", Publication, request.Cut, cancellation);
                if (failure == null) return null;
                if (PublicationPageOverride != null)
                { PublicationPageAnswer replacement = PublicationPageOverride(request); if (replacement != null) return replacement; }
                if (FailureItems.IsDefault) return new PublicationPageAnswer(PublicationPageStatus.Missing, null, null, PublicationReadIssue.None);
                var refs = Page(FailureItems, request.FromIndex, request.PageBudget.MaxItems);
                return new PublicationPageAnswer(PublicationPageStatus.Page, new PublicationPage(failure.Failure,
                    request.FromIndex, refs, End(FailureItems, request.FromIndex, refs.Length),
                    Cursor(FailureItems, request.FromIndex, refs.Length)), null, PublicationReadIssue.None);
            }
            FoundationAnswer header = Answer("publication-page", Foundation, request.Cut, cancellation);
            if (header == null) return null;
            if (PublicationPageOverride != null)
            { PublicationPageAnswer replacement = PublicationPageOverride(request); if (replacement != null) return replacement; }
            if (header.Status != PublicationReadStatus.Found) return new PublicationPageAnswer(PublicationPageStatus.Unavailable, null, null, PublicationReadIssue.Storage);
            if (request.List == PublishedReviewList.CoverageLimits && Coverage.IsDefault)
                return new PublicationPageAnswer(PublicationPageStatus.Missing, null, null, PublicationReadIssue.None);
            PublicationRef original = header.Header.Publication;
            long from = request.FromIndex;
            int max = request.PageBudget.MaxItems;
            PublicationPage page;
            switch (request.List)
            {
                case PublishedReviewList.Timeline: { var rows = Page(Timeline, from, max); page = new PublicationPage(original, from, rows, End(Timeline, from, rows.Length), Cursor(Timeline, from, rows.Length)); break; }
                case PublishedReviewList.Index: { var rows = Page(Index, from, max); page = new PublicationPage(original, from, rows, End(Index, from, rows.Length), Cursor(Index, from, rows.Length)); break; }
                case PublishedReviewList.Jobs: { var rows = Page(PublishedJobs, from, max); page = new PublicationPage(original, from, rows, End(PublishedJobs, from, rows.Length), Cursor(PublishedJobs, from, rows.Length)); break; }
                case PublishedReviewList.Triggers: { var rows = Page(Triggers, from, max); page = new PublicationPage(original, from, rows, End(Triggers, from, rows.Length), Cursor(Triggers, from, rows.Length)); break; }
                case PublishedReviewList.Gaps: { var rows = Page(PublishedGaps, from, max); page = new PublicationPage(original, from, rows, End(PublishedGaps, from, rows.Length), Cursor(PublishedGaps, from, rows.Length)); break; }
                case PublishedReviewList.CoverageLimits: { var rows = Page(Coverage, from, max); page = new PublicationPage(original, from, rows, End(Coverage, from, rows.Length), Cursor(Coverage, from, rows.Length)); break; }
                case PublishedReviewList.FailureItems: { var rows = Page(FailureItems, from, max); page = new PublicationPage(Publication.Failure, from, rows, End(FailureItems, from, rows.Length), Cursor(FailureItems, from, rows.Length)); break; }
                case PublishedReviewList.ItemUses:
                { var all = _uses.Get(request.ParentItem); if (all.IsDefault) return new PublicationPageAnswer(PublicationPageStatus.Missing, null, null, PublicationReadIssue.None);
                  var rows = Page(all, from, max); page = new PublicationPage(original, request.ParentItem, from, rows, End(all, from, rows.Length), Cursor(all, from, rows.Length)); break; }
                default: throw new InvalidOperationException("unscripted publication list");
            }
            return new PublicationPageAnswer(PublicationPageStatus.Page, page, null, PublicationReadIssue.None);
        }
        public void ReleasePublicationRead(PublicationReadCursor cursor) { ReleasedPublication.Add(cursor); }
        public SeriesAnswer ReadSeries(ReadSeriesRequest request, CancellationToken cancellation)
        { InventorySeriesRequest = request; return Answer("series", InventorySeries, request.Cut, cancellation); }
        public SeriesAnswer ReadPublishedSeries(ReadSeriesRequest request, CancellationToken cancellation)
        { PublishedSeriesRequest = request; return Answer("published-series", PublishedSeries, request.Cut, cancellation); }
        public PayloadAnswer ReadPublishedPayload(PayloadRequest request, CancellationToken cancellation)
        { PublishedPayloadRequest = request; return Answer("published-payload", PublishedPayload, request.Cut, cancellation); }
        private static ImmutableArray<T> Page<T>(ImmutableArray<T> all, long from, int max)
        {
            if (all.IsDefault) return default(ImmutableArray<T>);
            int count = from >= all.Length ? 0 : (int)Math.Min(max, all.Length - from);
            var page = new T[count]; for (int at = 0; at < count; at++) page[at] = all[(int)from + at];
            return ImmutableArray.Create(page);
        }
        private static PublicationPageEnd End<T>(ImmutableArray<T> all, long from, int count)
        { return !all.IsDefault && from + count < all.Length ? PublicationPageEnd.More : PublicationPageEnd.Complete; }
        private static PublicationReadCursor Cursor<T>(ImmutableArray<T> all, long from, int count)
        { return End(all, from, count) == PublicationPageEnd.More ? new PublicationReadCursor("p:" + (from + count)) : null; }
        private static bool Same(EvidenceReference a, EvidenceReference b)
        {
            if (a == null || b == null || a.ExecutionId == null || b.ExecutionId == null || a.ExecutionId.Length != b.ExecutionId.Length) return false;
            for (int at = 0; at < a.ExecutionId.Length; at++)
            {
                char x = a.ExecutionId[at], y = b.ExecutionId[at];
                if (x >= 'A' && x <= 'Z') x = (char)(x + 32);
                if (y >= 'A' && y <= 'Z') y = (char)(y + 32);
                if (x != y) return false;
            }
            return a.ItemId == b.ItemId && a.InventoryRevision == b.InventoryRevision && a.Generation == b.Generation &&
                a.Length == b.Length && a.Sha256 == b.Sha256;
        }
    }
}
