// ◆ The shared worker's whole run: Waiter and Run exclusions, kicked-first reconciliation, census and idle exit.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;

namespace Mega.TestExecution.Settles_ExecutionObligations.Dispatches_OwedWork
{
    // [Constraint] Owns: the worker-side protocol over the Run and Waiter locks, run on the entry's thread within
    //   RunDispatch. Start: take Waiter or exit (WaiterAlreadyPresent: the present holder owns this kick's discovery;
    //   this run does not process its kicked execution). Holding Waiter, take Run in WaiterBound slices. When a slice
    //   elapses: close Waiter first, then complete a fresh census; if it lists owed product work or is Partial, start
    //   again from taking Waiter, otherwise exit WaiterBoundElapsed. So the Waiter holder never leaves without
    //   discovering every handoff that coalesced on it. Holding Run: close Waiter; reconcile the kicked execution
    //   (RunDispatchRequest.Kicked) once first, whether or not a handoff names it; then census (an execution whose
    //   handoff names owed product work (Publish is no longer owed once ReadPublication reads Found or Failed), or
    //   whose EvidenceSnapshot.OpenCleanup is not empty, also after seal and publication); reconcile each; repeat after
    //   a bounded backoff while product work is pending or CPU-paused; after a complete clean census with none, wait
    //   the idle bound and census again; with still none, close Run and exit Idle. Each ReconcileRequest carries only
    //   the binding and a cut stamped for it; the reconciliation owns its own Holder. Cleanup still owed after its
    //   attempt in this run does not hold the worker: the next trigger's census selects it again. Every exit, normal,
    //   cancelled or exceptional, closes whatever lock is held, exactly once. A ReconciliationBudget or WaiterBound
    //   that is not positive and finite, or a negative IdleBound, is refused (Unavailable) before any lock is taken;
    //   this loop does not rely on its Entry alone. Single caller: the run and census State are used on the caller's
    //   thread only, so RunDispatch is not reentrant; the census State is begun per pass, the run State per call
    //   (keeping its retained routes).
    // [Constraint] Excludes: decide what work is owed (Maintains_EvidenceInventory), reconcile itself (IRecovery),
    //   launch anything or kill a process.
    // [Constraint] Bound: private mechanical budgets: census pages of 256 items and 1 MiB, each read (a catalog page,
    //   ReadEvidence, ReadPublication) and each lock attempt under its own cut of 30 s stamped when it starts, a 5 s
    //   backoff, and a 250 ms Run poll inside a WaiterBound slice. Every wait ends early at cancellation, and the poll
    //   is clamped to what remains of the slice; every timer arming is clamped to the platform range and re-armed
    //   after an early wake. Each reconciliation attempt gets one cut stamped from ReconciliationBudget at its start.
    //   Pagination follows the catalog continuation to the end; a census with any Partial page, failed, expired or
    //   unread read is never clean and never starts the idle exit.
    // [Constraint] Protocol: answers that keep the worker: Pending with a reason other than CleanupOwed or ReleaseOwed,
    //   and Busy, Unavailable, Expired or Cancelled; they bring the backoff. A binding whose answer carried ReleaseOwed
    //   (owned grant or scope still retained in this process) keeps a retained route: it is reconciled again on every
    //   pass while the worker is alive for other reasons, even when the census no longer selects it, also after its
    //   product work was refused or an attempt threw; the route is cleared only by an answer without ReleaseOwed
    //   (ownership established gone), never by a throw, and it survives into a later RunDispatch call of this
    //   process. Like cleanup, that retained duty alone never holds the worker: the run takes its ordinary idle
    //   course and counts it in StillPending. A binding answered Refused, or whose attempt threw (that binding's
    //   failure, counted in StillPending; it never unwinds the run), has its product work not attempted again in this
    //   call, so it cannot spin the loop; its durable work stays for a later run.
    // [Constraint] Protocol: what an exit means. Idle (or WaiterBoundElapsed) means only that this loop may stop; it
    //   is not process exit and confirms no release: after RunDispatch returns, the shared-worker Entry drives the
    //   Processes, Video and Qualification retirement and stays alive while a native owner answers Owed
    //   (RuntimeHostComposition). StillPending counts bindings whose latest answer kept the worker, whose ReleaseOwed
    //   route is retained (also from an earlier call), or whose attempt threw. Refused without a retained route and
    //   cleanup owed alone are not counted. It is never Settled and never Cleanup Observed. The retained route is
    //   this process's alone and is no crash-resumable record. The later
    //   route for such an execution is an exact-binding kick (the kicked execution is reconciled first, and the
    //   reconciliation re-adopts the participants its durable history records, by exact PID and start time, into a
    //   new scope of its own epoch); the census selects an execution only for owed product work or an open
    //   EvidenceSnapshot.OpenCleanup duty, never for the history's Cleanup Unknown alone.
    // [Constraint] Bindings are keyed by their ASCII-lower ExecutionId with the exact root and activation ids
    //   (ExecutionIds differing only in ASCII case name one execution).
    internal sealed class DispatchLoop : IWorkDispatch
    {
        private const int CensusPageItems = 256;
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

        internal DispatchLoop(IRecovery recovery, IInvocationRead invocations, IEvidenceRead evidence, IPublicationRead publication, IDispatchExclusion exclusion, DispatchRun run, CensusTally census, TimeProvider time)
        {
            _run = run;
            _census = census;
            _recovery = recovery;
            _invocations = invocations;
            _evidence = evidence;
            _publication = publication;
            _exclusion = exclusion;
            _time = time;
        }

        public DispatchSummary RunDispatch(RunDispatchRequest request, CancellationToken cancellation)
        {
            if (request == null || request.Root == null || !PositiveFinite(request.ReconciliationBudget) || !PositiveFinite(request.WaiterBound) || request.IdleBound < TimeSpan.Zero)
                return new DispatchSummary(DispatchExit.Unavailable, 0, 0);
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
                        CensusTally census = Survey(request.Root, run, cancellation);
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
            if (request.Kicked != null) Reconcile(request.Kicked, request.ReconciliationBudget, run, false, cancellation);
            while (true)
            {
                if (cancellation.IsCancellationRequested) return DispatchExit.Cancelled;
                CensusTally census = Survey(request.Root, run, cancellation);
                if (census.Cancelled) return DispatchExit.Cancelled;
                bool keep = false;
                ImmutableArray<ExecutionBinding> selected = census.Selected();
                for (int i = 0; i < selected.Length; i++)
                {
                    if (cancellation.IsCancellationRequested) return DispatchExit.Cancelled;
                    if (Reconcile(selected[i], request.ReconciliationBudget, run, false, cancellation)) keep = true;
                }
                ImmutableArray<ExecutionBinding> retained = run.Retained();
                for (int i = 0; i < retained.Length; i++)
                {
                    if (census.Contains(Key(retained[i]))) continue;
                    if (cancellation.IsCancellationRequested) return DispatchExit.Cancelled;
                    if (Reconcile(retained[i], request.ReconciliationBudget, run, true, cancellation)) keep = true;
                }
                if (keep || !census.Complete || census.ProductOwed)
                {
                    if (!Sleep(PendingBackoff, cancellation)) return DispatchExit.Cancelled;
                    continue;
                }
                if (!Sleep(request.IdleBound, cancellation)) return DispatchExit.Cancelled;
                CensusTally again = Survey(request.Root, run, cancellation);
                if (again.Cancelled) return DispatchExit.Cancelled;
                if (again.Complete && !again.ProductOwed) return DispatchExit.Idle;
            }
        }

        // [Constraint] true when the answer keeps the worker (see Protocol). A returned answer is recorded as such
        //   (retained set or cleared by ReleaseOwed, refused, pending). An attempt that throws, or returns no answer,
        //   is that binding's failure: pending, its product work not retried in this call, never holding the worker or
        //   unwinding the run, and a known retained route kept. Servicing a retained route is not suppressed by an
        //   earlier refusal or failure of that binding's product work.
        private bool Reconcile(ExecutionBinding binding, TimeSpan budget, DispatchRun run, bool servicing, CancellationToken cancellation)
        {
            string key = Key(binding);
            if (!servicing && run.IsRefused(key)) return false;
            ReconcileAnswer answer;
            try { answer = _recovery.ReconcileExecution(new ReconcileRequest(binding, Cut(budget)), cancellation); }
            catch (Exception)
            {
                run.RecordFailure(key);
                return false;
            }
            if (answer == null)
            {
                run.RecordFailure(key);
                return false;
            }
            bool keeps = Keeps(answer);
            run.RecordAnswer(key, binding, answer.Status == ReconcileStatus.Refused, Contains(answer.Pending, ReconcilePending.ReleaseOwed), keeps);
            return keeps;
        }

        // [Constraint] an answer whose only pending reasons are auxiliary (CleanupOwed, ReleaseOwed) never holds the
        //   worker.
        private static bool Keeps(ReconcileAnswer answer)
        {
            switch (answer.Status)
            {
                case ReconcileStatus.Settled:
                case ReconcileStatus.Refused:
                    return false;
                case ReconcileStatus.Pending:
                    for (int i = 0; i < answer.Pending.Length; i++)
                    {
                        if (answer.Pending[i] != ReconcilePending.CleanupOwed && answer.Pending[i] != ReconcilePending.ReleaseOwed) return true;
                    }
                    return false;
                default:
                    return true;
            }
        }

        private CensusTally Survey(StorageRoot root, DispatchRun run, CancellationToken cancellation)
        {
            CensusTally census = _census;
            census.Begin();
            CatalogContinuation continuation = null;
            while (true)
            {
                EnumerateResult page = _invocations.EnumerateExecutions(new EnumerateRequest(root, null, CensusPageItems, CensusPageBytes, continuation, Cut(ReadBudget)), cancellation);
                if (page == null) { census.Unclean(); return census; }
                if (page.Status == EnumerateStatus.Cancelled) { census.Cancel(); return census; }
                if (page.Status != EnumerateStatus.Page && page.Status != EnumerateStatus.Partial) { census.Unclean(); return census; }
                if (page.Status == EnumerateStatus.Partial) census.Unclean();
                ImmutableArray<CatalogItem> items = page.Items;
                for (int i = 0; i < items.Length; i++)
                {
                    if (items[i] == null || items[i].Binding == null) continue;
                    Classify(items[i].Binding, run, census, cancellation);
                    if (census.Cancelled) return census;
                }
                if (page.Continuation == null)
                {
                    if (!page.TraversalComplete) census.Unclean();
                    return census;
                }
                continuation = page.Continuation;
            }
        }

        private void Classify(ExecutionBinding binding, DispatchRun run, CensusTally census, CancellationToken cancellation)
        {
            EvidenceAnswer read = _evidence.ReadEvidence(new ReadEvidenceRequest(binding, null, Cut(ReadBudget)), cancellation);
            if (read == null) { census.Unclean(); return; }
            if (read.Status == EvidenceReadStatus.Cancelled) { census.Cancel(); return; }
            if (read.Status == EvidenceReadStatus.Absent) return;
            if (read.Status != EvidenceReadStatus.Found || read.Snapshot == null) { census.Unclean(); return; }
            EvidenceSnapshot snapshot = read.Snapshot;
            bool cleanup = false;
            ImmutableArray<CleanupDuty> duties = snapshot.OpenCleanup;
            for (int i = 0; i < duties.Length; i++) if (duties[i] != null && !duties[i].Done) cleanup = true;
            bool product = ProductOwed(binding, snapshot, census, cancellation);
            if (census.Cancelled) return;
            string key = Key(binding);
            if (run.IsRefused(key)) return;
            if (product) census.Owe();
            if (product || cleanup) census.Select(key, binding);
        }

        private bool ProductOwed(ExecutionBinding binding, EvidenceSnapshot snapshot, CensusTally census, CancellationToken cancellation)
        {
            Handoff handoff = snapshot.Handoff;
            if (handoff == null) return false;
            bool owed = false;
            ImmutableArray<OwedWork> work = handoff.Work;
            for (int i = 0; i < work.Length; i++)
            {
                OwedWork item = work[i];
                if (item == null) continue;
                if (item.Kind == OwedWorkKind.Job && JobOpen(snapshot.Jobs, item.Job)) owed = true;
                if (item.Kind == OwedWorkKind.Seal && string.IsNullOrEmpty(snapshot.SealedManifestDigest)) owed = true;
                if (item.Kind == OwedWorkKind.Publish)
                {
                    if (string.IsNullOrEmpty(snapshot.SealedManifestDigest)) { owed = true; continue; }
                    PublicationAnswer published = _publication.ReadPublication(new ReadPublicationRequest(binding, Cut(ReadBudget)), cancellation);
                    if (published == null) { census.Unclean(); continue; }
                    if (published.Status == PublicationReadStatus.Cancelled) { census.Cancel(); return false; }
                    if (published.Status == PublicationReadStatus.Absent || published.Status == PublicationReadStatus.Incomplete) owed = true;
                    else if (published.Status != PublicationReadStatus.Found && published.Status != PublicationReadStatus.Failed) census.Unclean();
                }
            }
            return owed;
        }

        private static bool JobOpen(ImmutableArray<JobSummary> jobs, JobRef job)
        {
            if (job == null) return false;
            for (int i = 0; i < jobs.Length; i++)
            {
                JobSummary summary = jobs[i];
                if (summary == null || summary.Job == null || !string.Equals(summary.Job.JobId, job.JobId)) continue;
                return summary.Disposition == JobDisposition.Pending || summary.Disposition == JobDisposition.Processing;
            }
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
            for (int i = 0; i < pending.Length; i++) if (pending[i] == reason) return true;
            return false;
        }

        // [Constraint] the binding's key: its ExecutionId folded to ASCII lower case, its root and activation ids
        //   exact.
        private static string Key(ExecutionBinding binding)
        {
            string executionId = binding.ExecutionId ?? "";
            char[] folded = new char[executionId.Length];
            for (int i = 0; i < executionId.Length; i++)
            {
                char c = executionId[i];
                folded[i] = c >= 'A' && c <= 'Z' ? (char)(c + 32) : c;
            }
            return (binding.Root == null ? "" : binding.Root.Identity) + "\n" + new string(folded) + "\n" + (binding.ActivationId ?? "");
        }

        private static DispatchSummary Summary(DispatchExit exit, DispatchRun run)
        {
            return new DispatchSummary(exit, run.Reconciled, run.PendingCount);
        }
    }
}
