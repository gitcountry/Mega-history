// ◆ Pages the catalog and attaches each execution's derived readiness.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;
using Mega.TestExecutionReview.Serves_ReviewReads.Derives_ExecutionReadiness;

namespace Mega.TestExecutionReview.Serves_ReviewReads.Locates_Executions
{
    // [Constraint] Protocol: one EnumerateExecutions page with the request's root, selector, limits, continuation and
    //   cut, answered with the catalog's own status, TraversalComplete and continuation unchanged, so a Partial page is
    //   disclosed and an empty page claims no absence unless the catalog says TraversalComplete. Each listed item then
    //   gets readiness from its own binding's history, inventory and publication reads under the same cut, through
    //   IReadinessRules, in listing order; each owner checks that cut and the withdrawal itself, and its Expired or
    //   Cancelled answer is never read as a fact it did not establish (a failed history read derives
    //   Unavailable(ReadFailed)). An item without a binding, or an owner answering nothing, is Unavailable(ReadFailed).
    internal sealed class ExecutionDiscovery : ILocateExecutions
    {
        private readonly IInvocationRead _invocations;
        private readonly IExecutionRead _history;
        private readonly IEvidenceRead _evidence;
        private readonly IPublicationRead _publication;
        private readonly IReadinessRules _readiness;

        internal ExecutionDiscovery(IInvocationRead invocations, IExecutionRead history, IEvidenceRead evidence, IPublicationRead publication, IReadinessRules readiness)
        {
            _invocations = invocations;
            _history = history;
            _evidence = evidence;
            _publication = publication;
            _readiness = readiness;
        }

        public LocateAnswer LocateExecutions(LocateRequest request, CancellationToken cancellation)
        {
            if (request == null) return Empty(LocateStatus.Refused);
            EnumerateResult page = _invocations.EnumerateExecutions(new EnumerateRequest(request.Root, request.Selector, request.MaxItems, request.MaxBytes, request.Continuation, request.Cut), cancellation);
            if (page == null) return Empty(LocateStatus.Unavailable);
            switch (page.Status)
            {
                case EnumerateStatus.Page:
                case EnumerateStatus.Partial:
                    break;
                case EnumerateStatus.Refused: return Empty(LocateStatus.Refused);
                case EnumerateStatus.Expired: return Empty(LocateStatus.Expired);
                case EnumerateStatus.Cancelled: return Empty(LocateStatus.Cancelled);
                default: return Empty(LocateStatus.Unavailable);
            }

            int count = page.Items.IsDefault ? 0 : page.Items.Length;
            var located = new LocatedExecution[count];
            for (int i = 0; i < count; i++)
            {
                CatalogItem item = page.Items[i];
                located[i] = new LocatedExecution(item, Observe(item, request.Cut, cancellation));
            }
            return new LocateAnswer(page.Status == EnumerateStatus.Partial ? LocateStatus.Partial : LocateStatus.Page, ImmutableArray.Create(located), page.TraversalComplete, page.Continuation);
        }

        private Readiness Observe(CatalogItem item, MonotonicCut cut, CancellationToken cancellation)
        {
            if (item == null || item.Binding == null) return Unavailable("catalog item without a binding");
            ReadExecutionResult history = _history.ReadExecution(new ReadExecutionRequest(item.Binding, 0, "", cut), cancellation);
            EvidenceAnswer evidence = _evidence.ReadEvidence(new ReadEvidenceRequest(item.Binding, null, cut), cancellation);
            PublicationAnswer publication = _publication.ReadPublication(new ReadPublicationRequest(item.Binding, cut), cancellation);
            if (history == null || evidence == null || publication == null) return Unavailable("a record owner answered nothing");
            return _readiness.Derive(history, evidence, publication);
        }

        private static LocateAnswer Empty(LocateStatus status)
        {
            return new LocateAnswer(status, ImmutableArray.Create<LocatedExecution>(), false, null);
        }

        private static Readiness Unavailable(string what)
        {
            return new Readiness(ReadinessKind.Unavailable, ImmutableArray.Create<PendingWorkReason>(), ImmutableArray.Create<PendingJob>(), null, ReadinessUnavailable.ReadFailed, what);
        }
    }
}
