// ◆ The shared worker's whole run: Waiter and Run exclusions, kicked-first reconciliation, census and idle exit.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Computes_ValueDigests;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;

namespace Mega.TestExecution.Settles_ExecutionObligations.Dispatches_OwedWork
{
    // [Constraint] Owns the caller-thread Run/Waiter activity, finite catalog windows and observed sweep counts.
    //   Kicked work is attempted first; initial held routes come from the recovery owner and retain finite service
    //   markers through this sweep even after clearing. Full root/activation identity is exact; execution ASCII case
    //   is equivalent. Catalog order instead uses only the producer's folded ExecutionId, with strictly advancing
    //   physical continuations; damaged windows may advance beyond their last returned good item.
    //   The one original kick can ride later already-required sweeps after an unsettled or failed attempt; routing
    //   never supplies Keep. Its actual answer or complete owner snapshot decides clearance, and matching owner
    //   service can return it to call-owned routing if no held route remains. No other binding enters that slot.
    // [Constraint] Run is polled in 250 ms intervals under WaiterBound. A slice closes Waiter before fresh whole
    //   discovery; Partial/unread discovery or product work retakes Waiter, preserving every coalesced kick's duty.
    //   Holding Run, a positive Pending/Busy/pressure result or incomplete discovery brings a 5 s backoff. After a
    //   complete sweep and held-route service, Refused/null/throw with no positive retry reason answers Unavailable;
    //   durable duty stays owed. No refusal history, pending membership, expiry, eviction or permanent service.
    // [Constraint] Idle requires a complete no-product sweep, IdleBound, then another whole fresh no-product sweep.
    //   Cleanup alone and genuinely held routes alone do not keep the worker alive. The final observation still
    //   services held routes, but does not repeat ordinary auxiliary cleanup. Every lock closes in finally, and each
    //   inventory/publication cursor is released after its original read cut, including cancellation and faults.
    // [Constraint] Window items are mandatory positive composition input; page bytes remain 1 MiB. Each catalog,
    //   inventory/publication read and exclusion attempt has its own 30 s cut; each reconciliation gets exactly its
    //   requested positive finite budget. No new effect starts after phase cancellation. Native retirement remains
    //   the Entry's obligation after this loop returns; neither a count nor Idle confirms native release.
    internal sealed class DispatchLoop : IWorkDispatch
    {
        private readonly int _windowItems;
        private const long CensusPageBytes = 1L << 20;
        private static readonly TimeSpan ReadBudget = TimeSpan.FromSeconds(30);
        private static readonly TimeSpan PendingBackoff = TimeSpan.FromSeconds(5);
        private static readonly TimeSpan RunPoll = TimeSpan.FromMilliseconds(250);

        private readonly IRecovery _recovery;
        private readonly IInvocationRead _invocations;
        private readonly IEvidenceRead _evidence;
        private readonly IPublicationRead _publication;
        private readonly IDispatchExclusion _exclusion;
        private readonly TimeProvider _time;
        private readonly DispatchRun _run;
        private readonly CensusTally _census;
        private readonly SourceReadPageBudget _inventoryPageBudget;
        private readonly SourceReadWorkBudget _inventoryWorkBudget;
        private readonly PublicationReadWorkBudget _publicationWorkBudget;

        internal DispatchLoop(IRecovery recovery, IInvocationRead invocations, IEvidenceRead evidence, IPublicationRead publication, IDispatchExclusion exclusion, DispatchRun run, CensusTally census, TimeProvider time, SourceReadPageBudget inventoryPageBudget, SourceReadWorkBudget inventoryWorkBudget, PublicationReadWorkBudget publicationWorkBudget, int dispatchWindowItems)
        {
            _windowItems = dispatchWindowItems;
            _run = run;
            _census = census;
            _recovery = recovery;
            _invocations = invocations;
            _evidence = evidence;
            _publication = publication;
            _exclusion = exclusion;
            _time = time;
            _inventoryPageBudget = inventoryPageBudget;
            _inventoryWorkBudget = inventoryWorkBudget;
            _publicationWorkBudget = publicationWorkBudget;
        }

        public DispatchSummary RunDispatch(RunDispatchRequest request, CancellationToken cancellation)
        {
            if (request == null || request.Root == null || _windowItems <= 0 || !PositiveFinite(request.ReconciliationBudget) || !PositiveFinite(request.WaiterBound) || request.IdleBound < TimeSpan.Zero)
                return new DispatchSummary(DispatchExit.Unavailable, 0, null);
            DispatchRun run = _run;
            run.Begin();
            DispatchHold waiter = null, held = null;
            try
            {
                while (true)
                {
                    if (cancellation.IsCancellationRequested) return Summary(DispatchExit.Cancelled, run);
                    DispatchHold taken = _exclusion.TryTake(DispatchLock.Waiter, Cut(ReadBudget), cancellation);
                    if (taken.Status == DispatchHoldStatus.Busy) return Summary(DispatchExit.WaiterAlreadyPresent, run);
                    if (taken.Status != DispatchHoldStatus.Held) return Summary(cancellation.IsCancellationRequested ? DispatchExit.Cancelled : DispatchExit.Unavailable, run);
                    waiter = taken;

                    bool cancelled;
                    held = TakeRun(request.WaiterBound, cancellation, out cancelled);
                    Close(ref waiter);
                    if (cancelled) return Summary(DispatchExit.Cancelled, run);
                    if (held == null)
                    {
                        ExecutionBinding ignored;
                        CensusTally census = Survey(request, run, false, false, null, out ignored, cancellation);
                        if (census.Cancelled) return Summary(DispatchExit.Cancelled, run);
                        if (census.ProductOwed || !census.Complete) continue;
                        return Summary(DispatchExit.WaiterBoundElapsed, run);
                    }

                    DispatchExit exit = Work(request, run, cancellation);
                    Close(ref held);
                    return Summary(exit, run);
                }
            }
            finally
            {
                Close(ref waiter);
                Close(ref held);
            }
        }

        // [Constraint] closes the hold once, if one is held, and forgets it.
        private void Close(ref DispatchHold hold)
        {
            if (hold == null) return;
            DispatchHold closing = hold;
            hold = null;
            _exclusion.Close(closing);
        }

        private DispatchExit Work(RunDispatchRequest request, DispatchRun run, CancellationToken cancellation)
        {
            bool final = false;
            ExecutionBinding kicked = request.Kicked;
            while (true)
            {
                if (cancellation.IsCancellationRequested) return DispatchExit.Cancelled;
                ExecutionBinding nextKicked;
                CensusTally census = Survey(request, run, true, final, kicked, out nextKicked, cancellation);
                kicked = nextKicked;
                if (census.Cancelled) return DispatchExit.Cancelled;
                if (!census.Complete || census.Keep)
                {
                    final = false;
                    if (!Sleep(PendingBackoff, cancellation)) return DispatchExit.Cancelled;
                    continue;
                }
                if (census.Failed) return DispatchExit.Unavailable;
                if (census.ProductOwed)
                {
                    if (!final && !Sleep(PendingBackoff, cancellation)) return DispatchExit.Cancelled;
                    final = false;
                    continue;
                }
                if (final) return DispatchExit.Idle;
                if (!Sleep(request.IdleBound, cancellation)) return DispatchExit.Cancelled;
                final = true;
            }
        }

        private bool Reconcile(ExecutionBinding binding, TimeSpan budget, DispatchRun run, CensusTally census, bool product, CancellationToken cancellation)
        {
            run.RecordAttempt();
            ReconcileAnswer answer = null;
            bool failed = false;
            try { answer = _recovery.ReconcileExecution(new ReconcileRequest(binding, Cut(budget)), cancellation); }
            catch (Exception) { failed = true; }
            if (answer == null) failed = true;
            bool refused = !failed && answer.Status == ReconcileStatus.Refused;
            bool keeps = !failed && Keeps(answer);
            bool releaseDuty = !failed && answer.Status == ReconcileStatus.Pending && Contains(answer.Pending, ReconcilePending.ReleaseOwed);
            if (failed || refused) census.Fail();
            if (keeps) census.Retry();
            ImmutableArray<ExecutionBinding> routes = ReadRoutes(census);
            string key = Key(binding);
            bool retained = false;
            for (int i = 0; !routes.IsDefault && i < routes.Length; i++) if (Key(routes[i]) == key) retained = true;
            if (routes.IsDefault) census.UnknownPending();
            if (keeps || retained || releaseDuty || (failed || refused) && product) census.CountPending(key);
            else if (failed || refused) census.UnknownPending();
            return !retained && (keeps || failed || refused);
        }

        private ImmutableArray<ExecutionBinding> ReadRoutes(CensusTally census)
        {
            ImmutableArray<ExecutionBinding> routes;
            try { routes = _recovery.ReadRetainedBindings(); }
            catch (Exception) { census.Unclean(); return default(ImmutableArray<ExecutionBinding>); }
            if (routes.IsDefault) { census.Unclean(); return routes; }
            census.BeginRouteObservation();
            for (int i = 0; i < routes.Length; i++)
            {
                if (routes[i] == null) { census.Unclean(); return default(ImmutableArray<ExecutionBinding>); }
                if (!census.ObserveRoute(Key(routes[i]))) { census.Unclean(); return default(ImmutableArray<ExecutionBinding>); }
            }
            return routes;
        }

        private static bool Keeps(ReconcileAnswer answer)
        {
            switch (answer.Status)
            {
                case ReconcileStatus.Settled:
                case ReconcileStatus.Refused:
                    return false;
                case ReconcileStatus.Pending:
                    if (answer.Pending.IsDefault) return true;
                    for (int i = 0; i < answer.Pending.Length; i++)
                    {
                        if (answer.Pending[i] != ReconcilePending.CleanupOwed && answer.Pending[i] != ReconcilePending.ReleaseOwed) return true;
                    }
                    return false;
                default:
                    return true;
            }
        }

        private CensusTally Survey(RunDispatchRequest request, DispatchRun run, bool acting, bool final, ExecutionBinding kicked, out ExecutionBinding retryKicked, CancellationToken cancellation)
        {
            retryKicked = kicked;
            CensusTally census = _census;
            census.Begin();
            run.BeginSweep();
            ImmutableArray<ExecutionBinding> held = acting ? ReadRoutes(census) : ImmutableArray<ExecutionBinding>.Empty;
            if (!acting || held.IsDefault) census.UnknownPending();
            if (acting)
            {
                for (int i = 0; !held.IsDefault && i < held.Length; i++) census.RememberService(Key(held[i]));
                if (kicked != null)
                {
                    census.RememberService(Key(kicked));
                    if (cancellation.IsCancellationRequested) census.Cancel();
                    else retryKicked = Reconcile(kicked, request.ReconciliationBudget, run, census, false, cancellation) ? kicked : null;
                }
                for (int i = 0; !held.IsDefault && i < held.Length && !census.Cancelled; i++)
                {
                    if (kicked != null && Key(kicked) == Key(held[i])) continue;
                    if (cancellation.IsCancellationRequested) census.Cancel();
                    else
                    {
                        bool retry = Reconcile(held[i], request.ReconciliationBudget, run, census, false, cancellation);
                        if (request.Kicked != null && Key(held[i]) == Key(request.Kicked)) retryKicked = retry ? request.Kicked : null;
                    }
                }
            }
            CatalogContinuation continuation = null;
            string boundary = null, lastGood = null;
            while (!census.Cancelled)
            {
                if (cancellation.IsCancellationRequested) { census.Cancel(); break; }
                EnumerateResult page = _invocations.EnumerateExecutions(new EnumerateRequest(request.Root, null, _windowItems, CensusPageBytes, continuation, Cut(ReadBudget)), cancellation);
                if (cancellation.IsCancellationRequested || page != null && page.Status == EnumerateStatus.Cancelled) { census.Cancel(); break; }
                if (page == null || page.Status != EnumerateStatus.Page && page.Status != EnumerateStatus.Partial) { census.Unclean(); break; }
                if (page.Status == EnumerateStatus.Partial) census.Unclean();
                if (page.Continuation != null && !page.Continuation.CleanSoFar) census.Unclean();
                ImmutableArray<CatalogItem> items = page.Items;
                if (items.IsDefault || items.Length > _windowItems) { census.Unclean(); break; }
                for (int i = 0; i < items.Length; i++)
                {
                    if (cancellation.IsCancellationRequested) { census.Cancel(); break; }
                    ExecutionBinding binding = items[i] == null ? null : items[i].Binding;
                    string catalogKey = binding == null ? null : FoldExecutionId(binding.ExecutionId);
                    if (string.IsNullOrEmpty(catalogKey) || boundary != null && CompareKeys(catalogKey, boundary) <= 0
                        || lastGood != null && CompareKeys(catalogKey, lastGood) <= 0) { census.Unclean(); continue; }
                    lastGood = catalogKey;
                    bool product;
                    bool selected = Classify(binding, census, cancellation, out product);
                    if (census.Cancelled) break;
                    string key = Key(binding);
                    if (census.WasServiced(key))
                    {
                        if (product) census.CountPending(key);
                    }
                    else if (selected && acting && !final)
                    {
                        bool retry = Reconcile(binding, request.ReconciliationBudget, run, census, product, cancellation);
                        if (request.Kicked != null && key == Key(request.Kicked)) retryKicked = retry ? request.Kicked : null;
                    }
                    else if (product) census.CountPending(key);
                }
                if (census.Cancelled) break;
                CatalogContinuation next = page.Continuation;
                if (next == null)
                {
                    if (!page.TraversalComplete) census.Unclean();
                    break;
                }
                if (string.IsNullOrEmpty(next.AfterKey) || boundary != null && CompareKeys(next.AfterKey, boundary) <= 0
                    || lastGood != null && CompareKeys(next.AfterKey, lastGood) < 0
                    || next.Root == null || !string.Equals(next.Root.Identity, request.Root.Identity) || next.Selector != null
                    || next.MaxItems != _windowItems || next.MaxBytes != CensusPageBytes || !next.FromStart)
                { census.Unclean(); break; }
                boundary = next.AfterKey;
                continuation = next;
            }
            run.FinishSweep(census.Complete ? census.Pending : null);
            return census;
        }

        private bool Classify(ExecutionBinding binding, CensusTally census, CancellationToken cancellation, out bool product)
        {
            product = false;
            EvidenceAnswer read = ReadInventorySummary(binding, cancellation);
            if (read == null) { census.Unclean(); return false; }
            if (read.Status == EvidenceReadStatus.Cancelled) { census.Cancel(); return false; }
            if (read.Status == EvidenceReadStatus.Absent) return false;
            if (read.Status != EvidenceReadStatus.Ready || read.Page == null || read.Page.Summary == null) { census.Unclean(); return false; }
            EvidenceSummary snapshot = read.Page.Summary;
            if (snapshot.Counts == null || !snapshot.Counts.OpenCleanup.HasValue || snapshot.Counts.OpenCleanup < 0) census.Unclean();
            bool cleanup = snapshot.Counts != null && snapshot.Counts.OpenCleanup > 0;
            product = ProductOwed(binding, snapshot, census, cancellation);
            if (product) census.Owe();
            return product || cleanup;
        }
        private bool ProductOwed(ExecutionBinding binding, EvidenceSummary snapshot, CensusTally census, CancellationToken cancellation)
        {
            Handoff handoff = snapshot.Handoff;
            if (handoff == null) return false;
            bool owed = snapshot.Counts != null && snapshot.Counts.PendingJobs > 0;
            if (snapshot.Counts == null || !snapshot.Counts.PendingJobs.HasValue || snapshot.Counts.PendingJobs < 0) census.Unclean();
            if (string.IsNullOrEmpty(snapshot.SealedManifestDigest)) return true;
            PublicationAnswer published = ReadPublication(binding, cancellation);
            if (published == null) { census.Unclean(); return owed; }
            if (published.Status == PublicationReadStatus.Cancelled) { census.Cancel(); return false; }
            if (published.Status == PublicationReadStatus.Absent || published.Status == PublicationReadStatus.Incomplete) return true;
            bool established = published.Status == PublicationReadStatus.Found && published.Publication != null
                && string.Equals(published.Publication.ManifestDigest, snapshot.SealedManifestDigest)
                || published.Status == PublicationReadStatus.Failed && published.Failure != null
                && string.Equals(published.Failure.ManifestDigest, snapshot.SealedManifestDigest);
            if (!established) census.Unclean();
            return owed;
        }

        private EvidenceAnswer ReadInventorySummary(ExecutionBinding binding, CancellationToken cancellation)
        {
            MonotonicCut cut = Cut(ReadBudget);
            EvidenceReadCursor cursor = null;
            long passes = -1, offset = -1;
            try
            {
                while (true)
                {
                    CutEnd end = EndRead(cut, cancellation);
                    if (end != CutEnd.None) return new EvidenceAnswer(end == CutEnd.Withdrawn ? EvidenceReadStatus.Cancelled : EvidenceReadStatus.Expired, null, null, null, SourceReadIssue.None);
                    EvidenceAnswer read = _evidence.ReadEvidence(new ReadEvidenceRequest(binding, null, EvidenceReadSelection.ForSummary(), 0,
                        _inventoryPageBudget, _inventoryWorkBudget, cursor, cut), cancellation);
                    EvidenceReadProgress progress = read == null ? null : read.Progress;
                    if (progress != null && progress.Continuation != null) cursor = progress.Continuation;
                    if (read != null && read.Page != null && read.Page.Continuation != null) cursor = read.Page.Continuation;
                    end = EndRead(cut, cancellation);
                    if (end != CutEnd.None) return new EvidenceAnswer(end == CutEnd.Withdrawn ? EvidenceReadStatus.Cancelled : EvidenceReadStatus.Expired, null, null, null, SourceReadIssue.None);
                    if (read == null) return null;
                    if (read.Status == EvidenceReadStatus.Scanning)
                    {
                        if (progress == null || cursor == null || string.IsNullOrEmpty(cursor.Token)
                            || !Progresses(progress.CompletedPasses, progress.NextInputOffset, ref passes, ref offset)) return null;
                        continue;
                    }
                    if (read.Status != EvidenceReadStatus.Ready) return read;
                    EvidenceReadPage page = read.Page;
                    InventoryReadPin pin = page == null ? null : page.Pin;
                    return page != null && page.Summary != null && page.Selection != null && page.Selection.Kind == EvidenceReadKind.Summary
                        && page.End == SourcePageEnd.Complete && page.Continuation == null && pin != null && pin.Binding != null
                        && Key(pin.Binding) == Key(binding) && pin.Revision >= 0 && pin.CommittedEndOffset >= 0 && !string.IsNullOrEmpty(pin.TailDigest) ? read : null;
                }
            }
            finally { if (cursor != null) _evidence.ReleaseEvidenceRead(cursor); }
        }

        private PublicationAnswer ReadPublication(ExecutionBinding binding, CancellationToken cancellation)
        {
            MonotonicCut cut = Cut(ReadBudget);
            PublicationReadCursor cursor = null;
            long passes = -1, offset = -1;
            try
            {
                while (true)
                {
                    CutEnd end = EndRead(cut, cancellation);
                    if (end != CutEnd.None) return new PublicationAnswer(end == CutEnd.Withdrawn ? PublicationReadStatus.Cancelled : PublicationReadStatus.Expired, null, null, null, PublicationReadIssue.None);
                    PublicationAnswer read = _publication.ReadPublication(new ReadPublicationRequest(binding, _publicationWorkBudget, cursor, cut), cancellation);
                    PublicationReadProgress progress = read == null ? null : read.Progress;
                    if (progress != null && progress.Continuation != null) cursor = progress.Continuation;
                    end = EndRead(cut, cancellation);
                    if (end != CutEnd.None) return new PublicationAnswer(end == CutEnd.Withdrawn ? PublicationReadStatus.Cancelled : PublicationReadStatus.Expired, null, null, null, PublicationReadIssue.None);
                    if (read == null || read.Status != PublicationReadStatus.Scanning) return read;
                    if (progress == null || cursor == null || string.IsNullOrEmpty(cursor.Token)
                        || !Progresses(progress.CompletedPasses, progress.NextInputOffset, ref passes, ref offset)) return null;
                }
            }
            finally { if (cursor != null) _publication.ReleasePublicationRead(cursor); }
        }

        private CutEnd EndRead(MonotonicCut cut, CancellationToken cancellation)
        { return cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested); }

        private static bool Progresses(long nextPasses, long nextOffset, ref long passes, ref long offset)
        {
            if (nextPasses < 0 || nextOffset < 0 || nextPasses < passes || nextPasses == passes && nextOffset <= offset) return false;
            passes = nextPasses;
            offset = nextOffset;
            return true;
        }

        private DispatchHold TakeRun(TimeSpan slice, CancellationToken cancellation, out bool cancelled)
        {
            cancelled = false;
            long started = _time.GetTimestamp();
            while (true)
            {
                DispatchHold run = _exclusion.TryTake(DispatchLock.Run, Cut(ReadBudget), cancellation);
                if (run.Status == DispatchHoldStatus.Held) return run;
                if (cancellation.IsCancellationRequested) { cancelled = true; return null; }
                TimeSpan elapsed = _time.GetElapsedTime(started);
                if (elapsed >= slice) return null;
                TimeSpan left = slice - elapsed;
                if (!Sleep(left < RunPoll ? left : RunPoll, cancellation)) { cancelled = true; return null; }
            }
        }

        // [Constraint] a wait on this owner's clock that ends at the delay or at cancellation (false); never a busy
        //   loop. Each arming is clamped to the platform timer range (MonotonicCut.ArmInterval) and re-armed after an
        //   early wake, so no delay, however long, makes the timer creation throw.
        private bool Sleep(TimeSpan delay, CancellationToken cancellation)
        {
            if (cancellation.IsCancellationRequested) return false;
            long started = _time.GetTimestamp();
            while (true)
            {
                TimeSpan elapsed = _time.GetElapsedTime(started);
                if (elapsed >= delay) return true;
                var signal = new ManualResetEventSlim(false);
                using (ITimer timer = _time.CreateTimer(state => ((ManualResetEventSlim)state).Set(), signal, MonotonicCut.ArmInterval(delay - elapsed), Timeout.InfiniteTimeSpan))
                {
                    try { signal.Wait(cancellation); }
                    catch (OperationCanceledException) { return false; }
                }
            }
        }

        private MonotonicCut Cut(TimeSpan budget)
        {
            return new MonotonicCut(_time.GetTimestamp(), budget);
        }

        private static bool PositiveFinite(TimeSpan budget)
        {
            return budget > TimeSpan.Zero && budget != TimeSpan.MaxValue;
        }

        private static bool Contains(ImmutableArray<ReconcilePending> pending, ReconcilePending reason)
        {
            if (pending.IsDefault) return false;
            for (int i = 0; i < pending.Length; i++) if (pending[i] == reason) return true;
            return false;
        }

        private static string Key(ExecutionBinding binding)
        {
            return ValueDigest.Of(ImmutableArray.Create(binding.Root == null ? null : binding.Root.Identity,
                FoldExecutionId(binding.ExecutionId), binding.ActivationId));
        }

        private static int CompareKeys(string first, string second)
        {
            int common = first.Length < second.Length ? first.Length : second.Length;
            for (int i = 0; i < common; i++)
                if (first[i] != second[i]) return first[i] < second[i] ? -1 : 1;
            return first.Length == second.Length ? 0 : first.Length < second.Length ? -1 : 1;
        }
        private static string FoldExecutionId(string executionId)
        {
            if (executionId == null) return null;
            char[] folded = new char[executionId.Length];
            for (int i = 0; i < executionId.Length; i++)
            {
                char c = executionId[i];
                folded[i] = c >= 'A' && c <= 'Z' ? (char)(c + 32) : c;
            }
            return new string(folded);
        }
        private static DispatchSummary Summary(DispatchExit exit, DispatchRun run)
        {
            return new DispatchSummary(exit, run.Reconciled, run.LastSweepPending);
        }
    }
}
