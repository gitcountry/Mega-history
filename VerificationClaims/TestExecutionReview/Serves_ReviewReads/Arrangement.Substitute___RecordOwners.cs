// ◆ Record owners for the box cases: a catalog listing every scripted binding, and each binding's history, inventory
//   and publication answers, plus a published foundation where one is scripted.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;

namespace Mega.Tests.TestExecutionReview.Serves_ReviewReads
{
    internal sealed class OwnerState
    {
        internal OwnerState(ReadExecutionResult history, EvidenceAnswer evidence, PublicationAnswer publication, FoundationAnswer foundation,
            ImmutableArray<TimelineEntry> timeline = default(ImmutableArray<TimelineEntry>))
        { History = history; Evidence = evidence; Publication = publication; Foundation = foundation; Timeline = timeline; }
        internal ReadExecutionResult History { get; }
        internal EvidenceAnswer Evidence { get; }
        internal PublicationAnswer Publication { get; }
        internal FoundationAnswer Foundation { get; }
        internal ImmutableArray<TimelineEntry> Timeline { get; }
    }

    // [Constraint] answers are by execution id, ignoring case as the owners do; a read the box must never make throws.
    internal sealed class RecordOwners : IInvocationRead, IExecutionRead, IEvidenceRead, IPublicationRead
    {
        private readonly List<ExecutionBinding> _listed = new List<ExecutionBinding>();
        private readonly Dictionary<string, OwnerState> _states = new Dictionary<string, OwnerState>(StringComparer.OrdinalIgnoreCase);

        internal void Add(ExecutionBinding binding, OwnerState state)
        {
            _listed.Add(binding);
            _states[binding.ExecutionId] = state;
        }

        public EnumerateResult EnumerateExecutions(EnumerateRequest request, CancellationToken cancellation)
        {
            var items = new List<CatalogItem>();
            foreach (ExecutionBinding binding in _listed)
                if (request.Selector == null || request.Selector.ExecutionId == null || string.Equals(binding.ExecutionId, request.Selector.ExecutionId, StringComparison.OrdinalIgnoreCase))
                    items.Add(new CatalogItem(binding, null));
            return new EnumerateResult(EnumerateStatus.Page, items.ToImmutableArray(), true, null, ImmutableArray<string>.Empty);
        }

        public ReadExecutionResult ReadExecution(ReadExecutionRequest request, CancellationToken cancellation)
        {
            if (request.Selection.Kind != ExecutionReadKind.Summary) throw new InvalidOperationException("only compact history scripted");
            return _states[request.Binding.ExecutionId].History;
        }
        public void ReleaseRead(ExecutionReadCursor cursor) { }
        public EvidenceAnswer ReadEvidence(ReadEvidenceRequest request, CancellationToken cancellation)
        {
            EvidenceAnswer answer = _states[request.Binding.ExecutionId].Evidence;
            if (answer.Status != EvidenceReadStatus.Ready || request.Selection.Kind == EvidenceReadKind.Summary) return answer;
            if (request.Selection.Kind != EvidenceReadKind.JobsPage) throw new InvalidOperationException("only empty jobs scripted");
            return new EvidenceAnswer(EvidenceReadStatus.Ready, new EvidenceReadPage(answer.Page.Pin, request.Selection,
                request.FromIndex, ImmutableArray<JobSummary>.Empty, SourcePageEnd.Complete, null), null, null, SourceReadIssue.None);
        }
        public void ReleaseEvidenceRead(EvidenceReadCursor cursor) { }
        public PublicationAnswer ReadPublication(ReadPublicationRequest request, CancellationToken cancellation) { return _states[request.Binding.ExecutionId].Publication; }

        public FoundationAnswer ReadFoundation(ReadPublicationRequest request, CancellationToken cancellation)
        {
            FoundationAnswer foundation = _states[request.Binding.ExecutionId].Foundation;
            if (foundation == null) throw new InvalidOperationException("no foundation scripted for " + request.Binding.ExecutionId);
            return foundation;
        }

        public PublicationPageAnswer ReadPublicationPage(ReadPublicationPageRequest request, CancellationToken cancellation)
        {
            OwnerState state = _states[request.Binding.ExecutionId];
            PublicationRef source = state.Publication.Publication;
            PublicationPage page;
            switch (request.List)
            {
                case PublishedReviewList.Timeline:
                    int start = (int)Math.Min(request.FromIndex, state.Timeline.Length);
                    var timeline = ImmutableArray.Create(state.Timeline, start, state.Timeline.Length - start);
                    if (timeline.Length > request.PageBudget.MaxItems) throw new InvalidOperationException("fixture page budget too small");
                    page = new PublicationPage(source, request.FromIndex, timeline, PublicationPageEnd.Complete, null); break;
                case PublishedReviewList.Index:
                    page = new PublicationPage(source, request.FromIndex, ImmutableArray<IndexEntry>.Empty, PublicationPageEnd.Complete, null); break;
                case PublishedReviewList.Jobs:
                    page = new PublicationPage(source, request.FromIndex, ImmutableArray<SealedJob>.Empty, PublicationPageEnd.Complete, null); break;
                case PublishedReviewList.Triggers:
                    page = new PublicationPage(source, request.FromIndex, ImmutableArray<TriggerFact>.Empty, PublicationPageEnd.Complete, null); break;
                case PublishedReviewList.Gaps:
                    page = new PublicationPage(source, request.FromIndex, ImmutableArray<EvidenceGap>.Empty, PublicationPageEnd.Complete, null); break;
                default: throw new InvalidOperationException("unselected fixture list");
            }
            return new PublicationPageAnswer(PublicationPageStatus.Page, page, null, PublicationReadIssue.None);
        }
        public void ReleasePublicationRead(PublicationReadCursor cursor) { }

        public ReadActivationResult ReadActivation(ReadActivationRequest request, CancellationToken cancellation) { throw new InvalidOperationException("not on a review read path"); }
        public SeriesAnswer ReadSeries(ReadSeriesRequest request, CancellationToken cancellation) { throw new InvalidOperationException("not scripted for the box cases"); }
        public SourceAnswer OpenSource(OpenSourceRequest request, CancellationToken cancellation) { throw new InvalidOperationException("not on a review read path"); }
        public SourcePageAnswer ReadSourcePage(ReadSourcePageRequest request, CancellationToken cancellation) { throw new InvalidOperationException("not on a review read path"); }
        public void ReleaseSourceRead(SourceReadCursor cursor) { throw new InvalidOperationException("not on a review read path"); }
        public PayloadAnswer ReadPayload(PayloadRequest request, CancellationToken cancellation) { throw new InvalidOperationException("not scripted for the box cases"); }
        public SeriesAnswer ReadPublishedSeries(ReadSeriesRequest request, CancellationToken cancellation) { throw new InvalidOperationException("not scripted for the box cases"); }
        public PayloadAnswer ReadPublishedPayload(PayloadRequest request, CancellationToken cancellation) { throw new InvalidOperationException("not scripted for the box cases"); }
    }
}
