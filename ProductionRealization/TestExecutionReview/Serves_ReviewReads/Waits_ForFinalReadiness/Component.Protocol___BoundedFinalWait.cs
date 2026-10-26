// ◆ Bounded polling of readiness for a selection; never mutates anything.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;
using Mega.TestExecutionReview.Serves_ReviewReads.Derives_ExecutionReadiness;

namespace Mega.TestExecutionReview.Serves_ReviewReads.Waits_ForFinalReadiness
{
    // [Constraint] Protocol: one MonotonicCut, stamped at entry from Budget, bounds every read and pause. Each round
    //   observes every unsettled binding in selection order, checking the cut first: catalog membership until
    //   established (then kept), then history, inventory and publication reads derived by IReadinessRules. A Published
    //   or FinalizationFailed readiness is kept and never re-read, so a later failed read cannot degrade it. The wait
    //   ends after a round in which every binding is settled or one is NotIndexed (the exit is then 2 whatever else
    //   happens), or when the cut lapses or the caller withdraws; otherwise it pauses min(Poll, remainder).
    // [Constraint] a binding not yet observed when the wait ends keeps Unavailable(ReadFailed); so a zero Budget reads
    //   nothing and a non-empty selection answers 3. A caller withdrawal ends the wait like the cut: unresolved, never
    //   Ready. A request outside PRODUCT's accepted final-wait range (Budget 0 to 86400 s, Poll 50 to 10000 ms), with a
    //   default selection, or with a binding lacking its root, execution id or activation id is exit 2, nothing read.
    // [Constraint] membership: EnumerateExecutions on the binding's root selected by its execution id, paged until an
    //   item has this exact binding (Listed) or a clean Page ends the traversal TraversalComplete without one
    //   (NotIndexed). Any other end (Partial to the end, a page with no continuation that is not complete, Refused,
    //   Unavailable, Expired, Cancelled) is unestablished: Unavailable(ReadFailed),
    //   retried next round, never NotIndexed. PageBytes is at least the catalog's minimum page budget (one maximal
    //   entry), below which it refuses.
    internal sealed class BoundedFinalWait : IFinalWait
    {
        private static readonly TimeSpan MaxBudget = TimeSpan.FromSeconds(86400);
        private static readonly TimeSpan MinPoll = TimeSpan.FromMilliseconds(50);
        private static readonly TimeSpan MaxPoll = TimeSpan.FromMilliseconds(10000);
        private const int PageItems = 128;
        private const long PageBytes = 1024 * 1024;

        private readonly IInvocationRead _invocations;
        private readonly IExecutionRead _history;
        private readonly IEvidenceRead _evidence;
        private readonly IPublicationRead _publication;
        private readonly IReadinessRules _readiness;
        private readonly IPollPause _pause;
        private readonly TimeProvider _time;

        internal BoundedFinalWait(IInvocationRead invocations, IExecutionRead history, IEvidenceRead evidence, IPublicationRead publication, IReadinessRules readiness, IPollPause pause, TimeProvider time)
        {
            _invocations = invocations;
            _history = history;
            _evidence = evidence;
            _publication = publication;
            _readiness = readiness;
            _pause = pause;
            _time = time;
        }

        public FinalWaitAnswer WaitForFinalization(FinalWaitRequest request, CancellationToken cancellation)
        {
            if (!Admissible(request)) return new FinalWaitAnswer(FinalWaitExit.InvalidOrReportFailure, ImmutableArray.Create<Readiness>());
            ImmutableArray<ExecutionBinding> selection = request.Selection;
            if (selection.Length == 0) return new FinalWaitAnswer(FinalWaitExit.Ready, ImmutableArray.Create<Readiness>());

            var cut = new MonotonicCut(_time.GetTimestamp(), request.Budget);
            var readiness = new Readiness[selection.Length];
            var listed = new bool[selection.Length];
            for (int i = 0; i < readiness.Length; i++)
                readiness[i] = Unavailable("not observed before the wait ended");

            while (true)
            {
                for (int i = 0; i < selection.Length; i++)
                {
                    if (Settled(readiness[i].Kind)) continue;
                    if (Ended(cut, cancellation)) break;
                    if (!listed[i])
                    {
                        Membership membership = Locate(selection[i], cut, cancellation);
                        if (membership == Membership.NotListed)
                        {
                            readiness[i] = new Readiness(ReadinessKind.NotIndexed, ImmutableArray.Create<PendingWorkReason>(), ImmutableArray.Create<PendingJob>(), null, ReadinessUnavailable.None, "");
                            continue;
                        }
                        if (membership == Membership.Unestablished)
                        {
                            readiness[i] = Unavailable("catalog membership not established");
                            continue;
                        }
                        listed[i] = true;
                    }
                    readiness[i] = Observe(selection[i], cut, cancellation);
                }

                bool open = false;
                bool notIndexed = false;
                for (int i = 0; i < readiness.Length; i++)
                {
                    if (readiness[i].Kind == ReadinessKind.NotIndexed) notIndexed = true;
                    else if (!Settled(readiness[i].Kind)) open = true;
                }
                if (!open || notIndexed || Ended(cut, cancellation)) return Answer(readiness);
                _pause.Pause(cut, request.Poll, cancellation);
            }
        }

        private enum Membership { Listed, NotListed, Unestablished }

        private Membership Locate(ExecutionBinding binding, MonotonicCut cut, CancellationToken cancellation)
        {
            var selector = new ExecutionSelector(binding.ExecutionId, null);
            CatalogContinuation continuation = null;
            while (true)
            {
                EnumerateResult page = _invocations.EnumerateExecutions(new EnumerateRequest(binding.Root, selector, PageItems, PageBytes, continuation, cut), cancellation);
                if (page == null || (page.Status != EnumerateStatus.Page && page.Status != EnumerateStatus.Partial)) return Membership.Unestablished;
                if (!page.Items.IsDefault)
                    foreach (CatalogItem item in page.Items)
                        if (item != null && SameBinding(item.Binding, binding)) return Membership.Listed;
                if (page.Status == EnumerateStatus.Page && page.TraversalComplete) return Membership.NotListed;
                if (page.Continuation == null || Ended(cut, cancellation)) return Membership.Unestablished;
                continuation = page.Continuation;
            }
        }

        private Readiness Observe(ExecutionBinding binding, MonotonicCut cut, CancellationToken cancellation)
        {
            ReadExecutionResult history = _history.ReadExecution(new ReadExecutionRequest(binding, 0, "", cut), cancellation);
            EvidenceAnswer evidence = _evidence.ReadEvidence(new ReadEvidenceRequest(binding, null, cut), cancellation);
            PublicationAnswer publication = _publication.ReadPublication(new ReadPublicationRequest(binding, cut), cancellation);
            if (history == null || evidence == null || publication == null) return Unavailable("a record owner answered nothing");
            return _readiness.Derive(history, evidence, publication);
        }

        private bool Ended(MonotonicCut cut, CancellationToken cancellation)
        {
            return cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested) != CutEnd.None;
        }

        private static bool Admissible(FinalWaitRequest request)
        {
            if (request == null || request.Selection.IsDefault) return false;
            if (request.Budget < TimeSpan.Zero || request.Budget > MaxBudget || request.Poll < MinPoll || request.Poll > MaxPoll) return false;
            foreach (ExecutionBinding binding in request.Selection)
                if (binding == null || binding.Root == null || string.IsNullOrEmpty(binding.ExecutionId) || string.IsNullOrEmpty(binding.ActivationId)) return false;
            return true;
        }

        private static bool Settled(ReadinessKind kind)
        {
            return kind == ReadinessKind.Published || kind == ReadinessKind.FinalizationFailed || kind == ReadinessKind.NotIndexed;
        }

        private static bool SameBinding(ExecutionBinding listed, ExecutionBinding selected)
        {
            if (listed == null || listed.Root == null) return false;
            return string.Equals(listed.Root.Identity, selected.Root.Identity) && string.Equals(listed.ExecutionId, selected.ExecutionId, StringComparison.OrdinalIgnoreCase) && string.Equals(listed.ActivationId, selected.ActivationId);
        }

        private static FinalWaitAnswer Answer(Readiness[] readiness)
        {
            bool notIndexed = false;
            bool failed = false;
            bool unresolved = false;
            for (int i = 0; i < readiness.Length; i++)
            {
                ReadinessKind kind = readiness[i].Kind;
                if (kind == ReadinessKind.NotIndexed) notIndexed = true;
                else if (kind == ReadinessKind.FinalizationFailed) failed = true;
                else if (kind != ReadinessKind.Published) unresolved = true;
            }
            FinalWaitExit exit = notIndexed ? FinalWaitExit.InvalidOrReportFailure : failed ? FinalWaitExit.TerminalFailedOrIncomplete : unresolved ? FinalWaitExit.DeadlineUnresolved : FinalWaitExit.Ready;
            return new FinalWaitAnswer(exit, ImmutableArray.Create(readiness));
        }

        private static Readiness Unavailable(string what)
        {
            return new Readiness(ReadinessKind.Unavailable, ImmutableArray.Create<PendingWorkReason>(), ImmutableArray.Create<PendingJob>(), null, ReadinessUnavailable.ReadFailed, what);
        }
    }
}
