//◆ Service the kicked target and each healthy execution with bounded observed sweeps and owned exclusions.
//◆ Best-known arts: fair work traversal; exact-request convergence; progress before retry.
//◇ Minimal sufficiency: only actual retained native courses are carried between sweeps, never a second work catalog.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecution.Settles_ExecutionObligations.Dispatches_OwedWork
{
    internal sealed class WorkDispatch : IWorkDispatch
    {
        private readonly StorageRoot _root;
        private readonly IRecovery _recovery;
        private readonly IRecordRead _record;
        private readonly IExecutionFolders _folders;
        private readonly IWorkerExclusion _exclusion;
        private readonly int _pageItems;
        private readonly TimeProvider _time;
        //◆ Where the next pass resumes its one bounded folder page, and nothing else: it holds no job, no
        //◆  outcome and no history, so it is not a work catalog. Null starts the listing again from its
        //◆  beginning, which is also what a completed traversal restores.
        //◇ A reference assignment is atomic, so a second concurrent invocation can only re-observe a page or
        //◇ defer one; durable work lives in its folder, never in this cursor, so no such race can lose it.
        private string _continuation;

        //◆ Construction retains the collaborators and the page bound this dispatcher's own pass reads; it
        //◆  starts nothing and performs no IO.
        //◇ No idle budget is taken: this operation never waits, so idle timing belongs to the runtime caller
        //◇ that paces re-invocation, and a parameter this owner could never read would claim otherwise.
        internal WorkDispatch(StorageRoot root, IRecovery recovery, IRecordRead record, IExecutionFolders folders,
            IWorkerExclusion exclusion, int pageItems, TimeProvider time)
        {
            _root = root;
            _recovery = recovery;
            _record = record;
            _folders = folders;
            _exclusion = exclusion;
            _pageItems = pageItems;
            _time = time;
        }

        //◆ One bounded pass, under the request's own cut: hold the Run place, give up the queued place, attempt
        //◆  the kicked execution first, then one bounded forward folder page. The contract this implements is
        //◆  stated once on IWorkDispatch.
        //◆ Run is not closed here. This worker keeps it across its paced calls, and only its own retirement
        //◆  closes it, so a collaborator that throws leaves the place held rather than silently yielded; the
        //◆  handle stays reachable through that retirement and is never lost by this pass.
        public DispatchSummary RunDispatch(RunDispatchRequest request, CancellationToken cancellation)
        {
            //◆ A refused request and an already ended cut observe nothing at all, so their standing carries the
            //◆  refusal alone: Partial stays false, which it reserves for a read this pass could not trust.
            if (request == null || _root == null || string.IsNullOrEmpty(_root.Identity))
                return Only(DispatchStanding.Unavailable);
            MonotonicCut cut = request.Cut;
            CutEnd entry = End(cut, cancellation);
            if (entry != CutEnd.None) return Only(Standing(entry));
            WorkerExclusionStanding run = _exclusion.AcquireRun(cut, cancellation);
            if (run != WorkerExclusionStanding.Held) return Deferred(run, cut, cancellation);

            //◆ Holding Run makes this worker the one that sweeps, so it releases the queued place it may still
            //◆  hold before sweeping, which frees that one successor place for a later kick. Releasing a place
            //◆  this owner does not hold is Retired and touches nothing; a release that did not end is owed
            //◆  custody and is disclosed rather than treated as given back.
            bool custody = false;
            ReaderCloseAnswer released = _exclusion.CloseWaiter(cut, cancellation);
            if (released == null || released.Status != ReaderCloseStatus.Retired) custody = true;

            int visited = 0;
            int settled = 0;
            int pending = 0;
            //◆ Reached executions whose own obligation is owed and NOT advanceable by this worker. It is no
            //◆  count of work: it only decides this pass's own standing and is never carried between passes.
            int blocked = 0;
            bool partial = false;
            bool complete = false;
            CutEnd ended = CutEnd.None;
            string target = Target(request);
            if (target != null)
                Reconciled(target, cut, cancellation, ref visited, ref settled, ref pending, ref blocked,
                    ref partial, ref custody, ref ended);
            if (ended == CutEnd.None)
                Swept(target, cut, cancellation, ref visited, ref settled, ref pending, ref blocked, ref partial,
                    ref custody, ref ended, ref complete);
            return new DispatchSummary(Reached(ended, pending, blocked), visited, settled, pending,
                complete, partial, custody);
        }

        //◆ One bounded forward page of the configured root, attempted in its own order and skipping the target
        //◆  this pass already attempted, so no execution is attempted twice in one invocation.
        //◆ The cursor advances only when every name of the page was actually attempted: a pass stopped by its
        //◆  own cut leaves it where it was, so the next invocation reaches the names this one could not.
        private void Swept(string target, MonotonicCut cut, CancellationToken cancellation, ref int visited,
            ref int settled, ref int pending, ref int blocked, ref bool partial, ref bool custody,
            ref CutEnd ended, ref bool complete)
        {
            ExecutionFolderPage page = _folders.Read(_root, _continuation, _pageItems, cut, cancellation);
            if (page == null) { partial = true; return; }
            if (page.Partial) partial = true;
            ImmutableArray<string> names = page.Names;
            if (!names.IsDefault)
            {
                for (int i = 0; i < names.Length && ended == CutEnd.None; i++)
                {
                    if (target != null && string.Equals(names[i], target, StringComparison.OrdinalIgnoreCase))
                        continue;
                    Reconciled(names[i], cut, cancellation, ref visited, ref settled, ref pending, ref blocked,
                        ref partial, ref custody, ref ended);
                }
            }
            if (ended != CutEnd.None) return;
            complete = page.Complete && !partial;
            _continuation = complete ? null : page.Next;
        }

        //◆ Validate one observed folder through the record reader, then reconcile exactly the binding that read
        //◆  established. A folder with no readable activation is an observation, never work: only NoActivation
        //◆  and Absent are healthy absences, and any other read standing is disclosed as a partial pass.
        private void Reconciled(string observed, MonotonicCut cut, CancellationToken cancellation,
            ref int visited, ref int settled, ref int pending, ref int blocked, ref bool partial,
            ref bool custody, ref CutEnd ended)
        {
            RecordReadStatus status;
            ReconcileAnswer answer = Attempted(observed, cut, cancellation, out status);
            if (status == RecordReadStatus.Expired) { ended = CutEnd.Expired; return; }
            if (status == RecordReadStatus.Cancelled) { ended = CutEnd.Withdrawn; return; }
            visited++;
            if (answer == null)
            {
                if (status != RecordReadStatus.NoActivation && status != RecordReadStatus.Absent) partial = true;
                return;
            }
            if (answer.NativeCustodyOwed) custody = true;
            if (answer.Status == ReconcileStatus.Settled) { settled++; return; }
            if (answer.Status == ReconcileStatus.Pending || answer.Status == ReconcileStatus.Busy)
            { pending++; return; }
            if (answer.Status == ReconcileStatus.Expired) { ended = CutEnd.Expired; return; }
            if (answer.Status == ReconcileStatus.Cancelled) { ended = CutEnd.Withdrawn; return; }
            //◆ An unavailable answer that still NAMES its own owed obligation is a reconcile this pass can
            //◆  trust: the obligation is durably owed and nothing in THIS pass advances it, so it is neither
            //◆  runnable work nor an untrusted read. The named owed set is the signal; no reason text is read.
            //◆ It is not counted as permanently stuck: what such an arm waits on can be established later — a
            //◆  cause only a producer records, or a condition outside this worker — and a later pass takes it
            //◆  from the durable facts again. This count only keeps it out of this pass's runnable work.
            if (answer.Status == ReconcileStatus.Unavailable && !answer.Pending.IsDefaultOrEmpty)
            { blocked++; return; }
            partial = true;
        }

        //◆ Only Record decodes a folder into a binding, so the directory name is never trusted as an
        //◆  activation; a reconcile is asked for exactly the binding that read returned, and for nothing else.
        private ReconcileAnswer Attempted(string observed, MonotonicCut cut, CancellationToken cancellation,
            out RecordReadStatus status)
        {
            status = RecordReadStatus.Unavailable;
            ActivationRead read = _record.DiscoverActivation(_root, observed, cut, cancellation);
            if (read == null) return null;
            status = read.Status;
            if (read.Status != RecordReadStatus.Read || read.Activation == null
                || read.Activation.Binding == null
                || string.IsNullOrEmpty(read.Activation.Binding.ExecutionId))
                return null;
            return _recovery.ReconcileExecution(new ReconcileRequest(read.Activation.Binding, cut), cancellation);
        }

        //◆ The kicked execution, attempted before the sweep, and only when the request names this dispatcher's
        //◆  own storage root: another root's execution is not this owner's work.
        private string Target(RunDispatchRequest request)
        {
            ExecutionBinding kicked = request.Kicked;
            if (kicked == null || kicked.Root == null || string.IsNullOrEmpty(kicked.ExecutionId)
                || !string.Equals(kicked.Root.Identity, _root.Identity, StringComparison.OrdinalIgnoreCase))
                return null;
            return kicked.ExecutionId;
        }

        //◆ Another worker holds Run, so this invocation sweeps nothing and loses nothing: the kicked work stays
        //◆  in its folder for whichever worker next holds Run. Taking the queued place keeps this worker as the
        //◆  one successor, retained across its own paced calls, so it progresses without any later kick; the
        //◆  place is given up by the call that actually takes Run.
        private DispatchSummary Deferred(WorkerExclusionStanding run, MonotonicCut cut,
            CancellationToken cancellation)
        {
            if (run == WorkerExclusionStanding.Busy)
                return Only(Queued(_exclusion.AcquireWaiter(cut, cancellation)));
            if (run == WorkerExclusionStanding.Expired) return Only(DispatchStanding.Expired);
            return Only(run == WorkerExclusionStanding.Cancelled
                ? DispatchStanding.Cancelled : DispatchStanding.Unavailable);
        }

        //◆ What this worker's queued place means for a pass that swept nothing: holding it is Pending, which is
        //◆  not idle, because this worker is the successor and keeps asking. A live foreign holder of that place
        //◆  too leaves this worker holding neither, which is Coalesced: a Run holder and a successor already
        //◆  exist, so nothing is owed to this worker and it may exit. A cut end reports itself.
        private static DispatchStanding Queued(WorkerExclusionStanding waiter)
        {
            if (waiter == WorkerExclusionStanding.Held) return DispatchStanding.Pending;
            if (waiter == WorkerExclusionStanding.Busy) return DispatchStanding.Coalesced;
            if (waiter == WorkerExclusionStanding.Expired) return DispatchStanding.Expired;
            return waiter == WorkerExclusionStanding.Cancelled
                ? DispatchStanding.Cancelled : DispatchStanding.Unavailable;
        }

        //◆ A pass that reached no execution: its standing carries the whole answer, and every count, the
        //◆  traversal and the disclosures stay empty because nothing was observed.
        private static DispatchSummary Only(DispatchStanding standing)
        {
            return new DispatchSummary(standing, 0, 0, 0, false, false, false);
        }

        //◆ Still-runnable work comes first and keeps this worker sweeping, however much blocked work the same
        //◆  pass also reached. Unavailable then says this pass reached only work THIS pass could not advance —
        //◆  not that it is unadvanceable for ever — which a reached count distinguishes from the requests this
        //◆  dispatcher could not act on at all. A later pass may find the same arm runnable.
        //◇ Whether that answers for the WHOLE root is the caller's own census question: this pass states only
        //◇ what it reached, and TraversalComplete and Partial travel beside it unchanged.
        private static DispatchStanding Reached(CutEnd ended, int pending, int blocked)
        {
            if (ended != CutEnd.None) return Standing(ended);
            if (pending > 0) return DispatchStanding.Pending;
            return blocked > 0 ? DispatchStanding.Unavailable : DispatchStanding.Idle;
        }

        private static DispatchStanding Standing(CutEnd end)
        {
            return end == CutEnd.Expired ? DispatchStanding.Expired : DispatchStanding.Cancelled;
        }

        private CutEnd End(MonotonicCut cut, CancellationToken cancellation)
        {
            return cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
        }
    }
}
