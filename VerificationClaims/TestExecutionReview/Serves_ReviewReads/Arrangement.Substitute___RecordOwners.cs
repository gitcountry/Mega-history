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
        internal OwnerState(ReadExecutionResult history, EvidenceAnswer evidence, PublicationAnswer publication, FoundationAnswer foundation) { History = history; Evidence = evidence; Publication = publication; Foundation = foundation; }
        internal ReadExecutionResult History { get; }
        internal EvidenceAnswer Evidence { get; }
        internal PublicationAnswer Publication { get; }
        internal FoundationAnswer Foundation { get; }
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

        public ReadExecutionResult ReadExecution(ReadExecutionRequest request, CancellationToken cancellation) { return _states[request.Binding.ExecutionId].History; }
        public EvidenceAnswer ReadEvidence(ReadEvidenceRequest request, CancellationToken cancellation) { return _states[request.Binding.ExecutionId].Evidence; }
        public PublicationAnswer ReadPublication(ReadPublicationRequest request, CancellationToken cancellation) { return _states[request.Binding.ExecutionId].Publication; }

        public FoundationAnswer ReadFoundation(ReadPublicationRequest request, CancellationToken cancellation)
        {
            FoundationAnswer foundation = _states[request.Binding.ExecutionId].Foundation;
            if (foundation == null) throw new InvalidOperationException("no foundation scripted for " + request.Binding.ExecutionId);
            return foundation;
        }

        public ReadActivationResult ReadActivation(ReadActivationRequest request, CancellationToken cancellation) { throw new InvalidOperationException("not on a review read path"); }
        public SeriesAnswer ReadSeries(ReadSeriesRequest request, CancellationToken cancellation) { throw new InvalidOperationException("not scripted for the box cases"); }
        public SourceAnswer OpenSource(OpenSourceRequest request, CancellationToken cancellation) { throw new InvalidOperationException("not on a review read path"); }
        public PayloadAnswer ReadPayload(PayloadRequest request, CancellationToken cancellation) { throw new InvalidOperationException("not scripted for the box cases"); }
        public SeriesAnswer ReadPublishedSeries(ReadSeriesRequest request, CancellationToken cancellation) { throw new InvalidOperationException("not scripted for the box cases"); }
        public PayloadAnswer ReadPublishedPayload(PayloadRequest request, CancellationToken cancellation) { throw new InvalidOperationException("not scripted for the box cases"); }
    }
}
