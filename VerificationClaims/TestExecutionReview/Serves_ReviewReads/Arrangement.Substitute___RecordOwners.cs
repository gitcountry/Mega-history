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

    // [Constraint] only OwnerStates' finite closed answers are scripted. Execution ids fold ASCII only; root,
    //   activation and qualified pin/source fields remain exact. An unscripted read fails the arrangement.
    internal sealed class RecordOwners : IInvocationRead, IExecutionRead, IEvidenceRead, IPublicationRead
    {
        // [Constraint] this source profile covers OwnerStates' at-most-three bindings, singleton/empty row arrays
        //   and fixed short strings. It is configuration for these closed substitutes, not a native reader default.
        internal const long TransferBytes = 65536;
        private readonly List<ExecutionBinding> _listed = new List<ExecutionBinding>();
        private readonly List<OwnerState> _states = new List<OwnerState>();

        internal void Add(ExecutionBinding binding, OwnerState state)
        {
            _listed.Add(binding);
            _states.Add(state);
        }

        public EnumerateResult EnumerateExecutions(EnumerateRequest request, CancellationToken cancellation)
        {
            var items = new List<CatalogItem>();
            foreach (ExecutionBinding binding in _listed)
                if (request.Root.Identity == binding.Root.Identity &&
                    (request.Selector == null || request.Selector.ExecutionId == null || ExecutionKey(binding.ExecutionId) == ExecutionKey(request.Selector.ExecutionId)))
                    items.Add(new CatalogItem(binding, null));
            if (request.Continuation != null || request.Selector != null && request.Selector.ExternalReferences != null || items.Count > request.MaxItems)
                throw new InvalidOperationException("catalog request outside the fixture's single closed page");
            items.Sort((left, right) =>
            {
                int execution = StringComparer.Ordinal.Compare(ExecutionKey(left.Binding.ExecutionId), ExecutionKey(right.Binding.ExecutionId));
                return execution != 0 ? execution : StringComparer.Ordinal.Compare(left.Binding.ActivationId, right.Binding.ActivationId);
            });
            return new EnumerateResult(EnumerateStatus.Page, items.ToImmutableArray(), true, null, ImmutableArray<string>.Empty);
        }

        public ReadExecutionResult ReadExecution(ReadExecutionRequest request, CancellationToken cancellation)
        {
            if (request.Selection.Kind != ExecutionReadKind.Summary) throw new InvalidOperationException("only compact history scripted");
            ReadExecutionResult answer = State(request.Binding).History;
            if (answer.Status == ReadExecutionStatus.Ready && request.Expectation != null)
            {
                ExecutionHistoryPin pin = answer.Page.Pin;
                ExecutionHistoryPin exact = request.Expectation.ExactPin;
                if (pin.Revision < request.Expectation.MinimumRevision || exact != null &&
                    (!SameBinding(pin.Binding, exact.Binding) || pin.Revision != exact.Revision ||
                    pin.CommittedEndOffset != exact.CommittedEndOffset || pin.TailDigest != exact.TailDigest) ||
                    !string.IsNullOrEmpty(request.Expectation.TerminalIdentity) &&
                    (answer.Page.Summary.Terminal == null || answer.Page.Summary.Terminal.Identity != request.Expectation.TerminalIdentity))
                    throw new InvalidOperationException("history expectation outside the fixed prefix");
            }
            return answer;
        }
        public void ReleaseRead(ExecutionReadCursor cursor) { }
        public EvidenceAnswer ReadEvidence(ReadEvidenceRequest request, CancellationToken cancellation)
        {
            EvidenceAnswer answer = State(request.Binding).Evidence;
            if (answer.Status == EvidenceReadStatus.Ready && request.Expected != null)
            {
                InventoryReadPin pin = answer.Page.Pin;
                InventoryReadPin exact = request.Expected.ExactPin;
                if (pin.Revision < request.Expected.MinimumRevision || exact != null &&
                    (!SameBinding(pin.Binding, exact.Binding) || pin.Revision != exact.Revision ||
                    pin.CommittedEndOffset != exact.CommittedEndOffset || pin.TailDigest != exact.TailDigest))
                    throw new InvalidOperationException("inventory expectation outside the fixed prefix");
            }
            if (answer.Status != EvidenceReadStatus.Ready || request.Selection.Kind == EvidenceReadKind.Summary) return answer;
            if (request.Selection.Kind != EvidenceReadKind.JobsPage) throw new InvalidOperationException("only empty jobs scripted");
            return new EvidenceAnswer(EvidenceReadStatus.Ready, new EvidenceReadPage(answer.Page.Pin, request.Selection,
                request.FromIndex, ImmutableArray<JobSummary>.Empty, SourcePageEnd.Complete, null), null, null, SourceReadIssue.None);
        }
        public void ReleaseEvidenceRead(EvidenceReadCursor cursor) { }
        public PublicationAnswer ReadPublication(ReadPublicationRequest request, CancellationToken cancellation) { return State(request.Binding).Publication; }

        public FoundationAnswer ReadFoundation(ReadPublicationRequest request, CancellationToken cancellation)
        {
            FoundationAnswer foundation = State(request.Binding).Foundation;
            if (foundation == null) throw new InvalidOperationException("no foundation scripted for " + request.Binding.ExecutionId);
            return foundation;
        }

        public PublicationPageAnswer ReadPublicationPage(ReadPublicationPageRequest request, CancellationToken cancellation)
        {
            OwnerState state = State(request.Binding);
            PublicationRef source = state.Publication.Publication;
            PublicationRef requested = request.Publication;
            if (source == null || requested == null || ExecutionKey(source.ExecutionId) != ExecutionKey(requested.ExecutionId) ||
                source.NamespaceName != requested.NamespaceName || source.ManifestDigest != requested.ManifestDigest ||
                source.FileCount != requested.FileCount || source.BundleEncoding != requested.BundleEncoding ||
                source.FoundationFile.RelativePath != requested.FoundationFile.RelativePath || source.FoundationFile.Length != requested.FoundationFile.Length ||
                source.FoundationFile.Sha256 != requested.FoundationFile.Sha256 || request.Failure != null || request.ParentItem != null)
                throw new InvalidOperationException("publication request outside the fixed qualified source");
            PublicationPage page;
            switch (request.List)
            {
                case PublishedReviewList.Timeline:
                    var timeline = state.Timeline.Slice((int)Math.Min(request.FromIndex, state.Timeline.Length));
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

        private OwnerState State(ExecutionBinding binding)
        {
            for (int i = 0; i < _listed.Count; i++)
                if (SameBinding(_listed[i], binding)) return _states[i];
            throw new InvalidOperationException("record read outside the scripted binding");
        }

        private static bool SameBinding(ExecutionBinding left, ExecutionBinding right)
        {
            return left != null && right != null && left.Root != null && right.Root != null &&
                left.Root.Identity == right.Root.Identity && ExecutionKey(left.ExecutionId) == ExecutionKey(right.ExecutionId) &&
                left.ActivationId == right.ActivationId;
        }

        private static string ExecutionKey(string executionId)
        {
            if (executionId == null) return null;
            var characters = executionId.ToCharArray();
            for (int i = 0; i < characters.Length; i++)
                if (characters[i] >= 'A' && characters[i] <= 'Z') characters[i] = (char)(characters[i] + ('a' - 'A'));
            return new string(characters);
        }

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
