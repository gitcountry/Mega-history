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
    //   cut, answered with the catalog's own status, TraversalComplete, continuation and DamagedKeys unchanged, so a
    //   Partial page is disclosed with each damaged key and an empty page claims no absence unless the catalog says
    //   TraversalComplete. Each listed item then
    //   gets its own qualified readiness observation under the same cut through
    //   IReadinessObservation, in listing order. Its acquisition honors that cut and withdrawal, and its Expired or
    //   Cancelled answer is never read as a fact it did not establish (a failed history read derives
    //   Unavailable(ReadFailed)). An item without a binding, or a missing readiness observation, is Unavailable(ReadFailed).
    internal sealed class ExecutionDiscovery : ILocateExecutions
    {
        private readonly IInvocationRead _invocations;
        private readonly IReadinessObservation _readiness;
        private readonly ReviewReadLimits _limits;
        private readonly LocationAdmission _admission;

        internal ExecutionDiscovery(IInvocationRead invocations, IReadinessObservation readiness, ReviewReadLimits limits)
        {
            if (limits == null || limits.MaxConcurrentReads < 1 || limits.MaxRetainedBytesPerRead < 1 ||
                limits.MaxPageItems < 1 || limits.CatalogTransferBytes < 1 || limits.ReadinessTransferBytes < 1)
                throw new ArgumentException("positive matching location profile required", nameof(limits));
            _invocations = invocations; _readiness = readiness; _limits = limits;
            _admission = new LocationAdmission(limits.MaxConcurrentReads);
        }

        public LocateAnswer LocateExecutions(LocateRequest request, CancellationToken cancellation)
        {
            if (request == null) return Empty(LocateStatus.Refused);
            if (!Fits(request.MaxItems) || !_admission.TryEnter()) return Empty(LocateStatus.Unavailable);
            try { return LocateAdmitted(request, cancellation); }
            finally { _admission.Leave(); }
        }

        // [Constraint] keep the complete catalog page and all returned readiness graphs, plus both output-array
        //   copies/wrappers. Reservation exit transfers caller ownership; it does not reclaim those immutable graphs.
        private bool Fits(int count)
        {
            if (count < 1) return true;
            if (count > _limits.MaxPageItems) return false;
            long remaining = _limits.MaxRetainedBytesPerRead - 8192;
            if (remaining < _limits.CatalogTransferBytes) return false;
            remaining -= _limits.CatalogTransferBytes;
            return remaining / count >= _limits.ReadinessTransferBytes &&
                remaining / count - _limits.ReadinessTransferBytes >= 128;
        }

        private LocateAnswer LocateAdmitted(LocateRequest request, CancellationToken cancellation)
        {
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
            if (count > request.MaxItems || !Fits(count)) return Empty(LocateStatus.Unavailable);
            var located = new LocatedExecution[count];
            for (int i = 0; i < count; i++)
            {
                CatalogItem item = page.Items[i];
                located[i] = new LocatedExecution(item, Observe(item, request.Cut, cancellation));
            }
            return new LocateAnswer(page.Status == EnumerateStatus.Partial ? LocateStatus.Partial : LocateStatus.Page, ImmutableArray.Create(located), page.TraversalComplete, page.Continuation, page.DamagedKeys);
        }

        private Readiness Observe(CatalogItem item, MonotonicCut cut, CancellationToken cancellation)
        {
            if (item == null || item.Binding == null) return Unavailable("catalog item without a binding");
            ReadinessObservation observed = _readiness.Observe(item.Binding, cut, cancellation);
            return observed == null || observed.Readiness == null ? Unavailable("readiness acquisition answered nothing") : observed.Readiness;
        }
        private static LocateAnswer Empty(LocateStatus status)
        {
            return new LocateAnswer(status, ImmutableArray.Create<LocatedExecution>(), false, null, ImmutableArray<string>.Empty);
        }

        private static Readiness Unavailable(string what)
        {
            return new Readiness(ReadinessKind.Unavailable, ImmutableArray.Create<PendingWorkReason>(), ImmutableArray.Create<PendingJob>(), null, ReadinessUnavailable.ReadFailed, what);
        }
    }
}
