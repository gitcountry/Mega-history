//◆ Scope: Service the kicked target and each healthy execution with bounded sweeps and owned exclusions.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;

namespace Mega.TestExecution.Settles_ExecutionObligations.Dispatches_OwedWork
{
    internal sealed class WorkDispatch : IWorkDispatch
    {
        private readonly StorageRoot _root;
        private readonly IRecovery _recovery;
        private readonly IRecordRead _record;
        private readonly IDispatchFolders _folders;
        private readonly IWorkerExclusion _exclusion;
        private readonly int _pageItems;
        private readonly TimeProvider _time;
        //◆ Invariant:    Continuation carries only a folder page position. Durable obligations stay in their folders,
        //◆               so a raced position can repeat or defer a page without losing work.
        private string _continuation;

        internal WorkDispatch(StorageRoot root, IRecovery recovery, IRecordRead record, IDispatchFolders folders,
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

        //◆ Invariant:    Retirement owns closing Run, including when a collaborator throws during the sweep.
        public DispatchSummary RunDispatch(RunDispatchRequest request, CancellationToken cancellation)
        {
            if (request == null || _root == null || string.IsNullOrEmpty(_root.Identity))
                return Only(DispatchStanding.Unavailable);
            MonotonicCut cut = request.Cut;
            CutEnd entry = End(cut, cancellation);
            if (entry != CutEnd.None) return Only(Standing(entry));
            WorkerExclusionStanding run = _exclusion.AcquireRun(cut, cancellation);
            if (run != WorkerExclusionStanding.Held) return Deferred(run, cut, cancellation);

            bool custody = false;
            ReaderCloseAnswer released = _exclusion.CloseWaiter(cut, cancellation);
            if (released == null || released.Status != ReaderCloseStatus.Retired) custody = true;

            int visited = 0;
            int settled = 0;
            int pending = 0;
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

        //◆ Invariant:    Advance the cursor only after attempting every name on the page. A cut that interrupts the
        //◆               page leaves the next pass at the same cursor.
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

        private void Reconciled(string observed, MonotonicCut cut, CancellationToken cancellation,
            ref int visited, ref int settled, ref int pending, ref int blocked, ref bool partial,
            ref bool custody, ref CutEnd ended)
        {
            RecordReadStatus status;
            bool unsupportedFormat;
            ReconcileAnswer answer = Attempted(observed, cut, cancellation, out status, out unsupportedFormat);
            if (status == RecordReadStatus.Expired) { ended = CutEnd.Expired; return; }
            if (status == RecordReadStatus.Cancelled) { ended = CutEnd.Withdrawn; return; }
            visited++;
            if (answer == null)
            {
                //◆ Invariant:    An authenticated unsupported head is a reached blocked observation, not settled
                //◆               work or an untrusted census. Every later pass asks Record again.
                if (unsupportedFormat) { blocked++; return; }
                if (status != RecordReadStatus.NoActivation && status != RecordReadStatus.Absent) partial = true;
                return;
            }
            if (answer.NativeCustodyOwed) custody = true;
            if (answer.Status == ReconcileStatus.Settled) { settled++; return; }
            if (answer.Status == ReconcileStatus.Pending || answer.Status == ReconcileStatus.Busy)
            { pending++; return; }
            if (answer.Status == ReconcileStatus.Expired) { ended = CutEnd.Expired; return; }
            if (answer.Status == ReconcileStatus.Cancelled) { ended = CutEnd.Withdrawn; return; }
            //◆ BoundInference:
            //◆   From:       Unavailable with a nonempty named owed set.
            //◆   Warrants:   This pass cannot advance the named obligations. A partial read has its own standing.
            //◆               Re-evaluate from durable facts on a later pass. Reason text establishes no permanent
            //◆               block.
            if (answer.Status == ReconcileStatus.Unavailable && !answer.Pending.IsDefaultOrEmpty)
            { blocked++; return; }
            partial = true;
        }

        //◆ Invariant:    Only Record binds an observed folder to an activation. Ask Recovery for that exact binding
        //◆               and pass the activation host Record discovered with it.
        private ReconcileAnswer Attempted(string observed, MonotonicCut cut, CancellationToken cancellation,
            out RecordReadStatus status, out bool unsupportedFormat)
        {
            status = RecordReadStatus.Unavailable;
            unsupportedFormat = false;
            ActivationRead read = _record.DiscoverFirstActivation(_root, observed, cut, cancellation);
            if (read == null) return null;
            status = read.Status;
            unsupportedFormat = read.UnsupportedFormat;
            if (read.Status != RecordReadStatus.Read || read.Activation == null
                || read.Activation.Binding == null
                || string.IsNullOrEmpty(read.Activation.Binding.ExecutionId))
                return null;
            return _recovery.ReconcileExecution(new ReconcileRequest(read.Activation.Binding, read.Activation.Host,
                cut), cancellation);
        }

        private string Target(RunDispatchRequest request)
        {
            ExecutionBinding kicked = request.Kicked;
            if (kicked == null || kicked.Root == null || string.IsNullOrEmpty(kicked.ExecutionId)
                || !string.Equals(kicked.Root.Identity, _root.Identity, StringComparison.OrdinalIgnoreCase))
                return null;
            return kicked.ExecutionId;
        }

        private DispatchSummary Deferred(WorkerExclusionStanding run, MonotonicCut cut,
            CancellationToken cancellation)
        {
            if (run == WorkerExclusionStanding.Busy)
                return Only(Queued(_exclusion.AcquireWaiter(cut, cancellation)));
            if (run == WorkerExclusionStanding.Expired) return Only(DispatchStanding.Expired);
            return Only(run == WorkerExclusionStanding.Cancelled
                ? DispatchStanding.Cancelled : DispatchStanding.Unavailable);
        }

        private static DispatchStanding Queued(WorkerExclusionStanding waiter)
        {
            if (waiter == WorkerExclusionStanding.Held) return DispatchStanding.Pending;
            if (waiter == WorkerExclusionStanding.Busy) return DispatchStanding.Coalesced;
            if (waiter == WorkerExclusionStanding.Expired) return DispatchStanding.Expired;
            return waiter == WorkerExclusionStanding.Cancelled
                ? DispatchStanding.Cancelled : DispatchStanding.Unavailable;
        }

        private static DispatchSummary Only(DispatchStanding standing)
        {
            return new DispatchSummary(standing, 0, 0, 0, false, false, false);
        }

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
