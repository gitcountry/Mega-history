// ◆ Unit cases for the shared worker's dispatch loop over controlled catalog, inventory, publication, recovery and lock
//   neighbours and a clock whose waits the case releases: lock order, census, re-drive and every exit.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Settles_ExecutionObligations;
using Mega.TestExecution.Settles_ExecutionObligations.Dispatches_OwedWork;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;
using Xunit;

namespace Mega.Tests.TestExecution.Settles_ExecutionObligations.Dispatches_OwedWork
{
    public sealed class DispatchLoopUnitTest
    {
        private static readonly TimeSpan Idle = TimeSpan.FromSeconds(60);
        private static readonly StorageRoot Root = new StorageRoot("root-1");

        private readonly DispatchJournal _journal = new DispatchJournal();
        private readonly DelayWatchClock _clock = new DelayWatchClock();
        private readonly ScriptedCatalog _catalog;
        private readonly ScriptedInventory _inventory;
        private readonly ScriptedPublicationRead _publication;
        private readonly ScriptedRecovery _recovery;
        private readonly ScriptedExclusion _exclusion;
        private readonly Dictionary<string, string> _state = new Dictionary<string, string>();

        public DispatchLoopUnitTest()
        {
            _catalog = new ScriptedCatalog(_journal);
            _inventory = new ScriptedInventory(_journal);
            _publication = new ScriptedPublicationRead(_journal);
            _recovery = new ScriptedRecovery(_journal);
            _exclusion = new ScriptedExclusion(_journal);
            _exclusion.OnTake = which => DispatchHoldStatus.Held;
            _catalog.OnEnumerate = r => Page(_state.Keys.ToArray(), null);
            _inventory.OnRead = r => Inventory(_state.ContainsKey(r.Binding.ExecutionId.ToLowerInvariant()) ? _state[r.Binding.ExecutionId.ToLowerInvariant()] : "absent");
            _publication.OnRead = r => new PublicationAnswer(PublicationReadStatus.Found, null, null);
            _recovery.OnReconcile = r => Answer(ReconcileStatus.Settled);
        }

        private DispatchLoop Loop() { return new DispatchLoop(_recovery, _catalog, _inventory, _publication, _exclusion, new DispatchRun(), new CensusTally(), _clock); }

        private static ExecutionBinding Binding(string executionId) { return new ExecutionBinding(Root, executionId, "activation-1"); }

        private static RunDispatchRequest Request(TimeSpan budget, TimeSpan waiterBound, ExecutionBinding kicked) { return new RunDispatchRequest(Root, Idle, waiterBound, budget, kicked); }

        private static ReconcileAnswer Answer(ReconcileStatus status, params ReconcilePending[] pending) { return new ReconcileAnswer(status, ImmutableArray.Create(pending), null); }

        private static EnumerateResult Page(string[] executionIds, CatalogContinuation next)
        {
            var items = executionIds.Select(id => new CatalogItem(Binding(id), null)).ToArray();
            return new EnumerateResult(EnumerateStatus.Page, ImmutableArray.Create(items), next == null, next, ImmutableArray<string>.Empty);
        }

        // [Constraint] "owed": a bound handoff naming Seal and Publish, not sealed; "done": sealed and (per the
        //   publication substitute) published; "cleanup": done with one open auxiliary duty; "absent": no inventory
        //   record.
        private static EvidenceAnswer Inventory(string state)
        {
            if (state == "absent") return new EvidenceAnswer(EvidenceReadStatus.Absent, null, EvidenceRefusal.None);
            var handoff = new Handoff("terminal-1", 0, ImmutableArray.Create(new OwedWork(OwedWorkKind.Seal, null, ImmutableArray<EvidenceReference>.Empty), new OwedWork(OwedWorkKind.Publish, null, ImmutableArray<EvidenceReference>.Empty)), 1, 5);
            string digest = state == "owed" ? null : "manifest-1";
            var duties = state == "cleanup" ? ImmutableArray.Create(new CleanupDuty("duty-1", CleanupKind.TemporaryFrames, null, "frames", false)) : ImmutableArray<CleanupDuty>.Empty;
            var snapshot = new EvidenceSnapshot(3, EvidenceStage.HandoffBound, ImmutableArray<ProducerSummary>.Empty, ImmutableArray<ItemSummary>.Empty, ImmutableArray<EvidenceGap>.Empty, null, ImmutableArray<JobSummary>.Empty, handoff, digest, Completeness.Unknown, ImmutableArray<string>.Empty, duties);
            return new EvidenceAnswer(EvidenceReadStatus.Found, snapshot, EvidenceRefusal.None);
        }

        // [Constraint] runs the loop on its own thread and releases each wait it arms by advancing the clock past it,
        //   unless the observer answers false (then the wait stays armed); bounded by a real-time watchdog.
        private DispatchSummary Drive(RunDispatchRequest request, CancellationToken token, Func<TimeSpan, bool> onWait)
        {
            DispatchLoop loop = Loop();
            Task<DispatchSummary> run = Task.Run(() => loop.RunDispatch(request, token));
            Stopwatch watchdog = Stopwatch.StartNew();
            while (!run.Wait(5))
            {
                TimeSpan due;
                while (_clock.TryNextWait(out due))
                {
                    if (onWait == null || onWait(due)) _clock.Advance(due);
                }
                if (watchdog.Elapsed > TimeSpan.FromSeconds(30)) throw new TimeoutException("the dispatch loop did not finish: " + string.Join(" | ", _journal.Entries));
            }
            return run.Result;
        }

        private string[] Reconciled() { return _journal.Entries.Where(e => e.StartsWith("Reconcile ")).Select(e => e.Substring(10)).ToArray(); }

        // [Constraint] the healthy course: Waiter, then Run, then Waiter closed before any reconciliation; the kicked
        //   execution first; the census pages through the catalog continuation (256 items, 1 MiB, 30 s per read) and
        //   selects owed product work and open cleanup only; product work owed brings one 5 s backoff, cleanup alone
        //   never holds the worker; a clean census then waits IdleBound and exits Idle after a second clean census,
        //   closing Run last. Every attempt's cut is the supplied ReconciliationBudget.
        [Fact]
        public void RunDispatch_ReconcilesTheKickedThenTheCensus_AndExitsIdleAfterACleanCensus()
        {
            _state["exec-a"] = "owed";
            _state["exec-b"] = "absent";
            _state["exec-c"] = "cleanup";
            _state["exec-d"] = "done";
            var continuation = new CatalogContinuation(Root, null, "exec-b", 256, 1L << 20, true, true);
            _catalog.OnEnumerate = r => r.Continuation == null ? Page(new[] { "exec-a", "exec-b" }, continuation) : Page(new[] { "exec-c", "exec-d" }, null);
            _recovery.OnReconcile = r =>
            {
                if (r.Binding.ExecutionId == "exec-a") { _state["exec-a"] = "done"; return Answer(ReconcileStatus.Settled); }
                if (r.Binding.ExecutionId == "exec-c") return Answer(ReconcileStatus.Pending, ReconcilePending.CleanupOwed);
                return Answer(ReconcileStatus.Settled);
            };
            DispatchSummary summary = Drive(Request(TimeSpan.FromSeconds(45), TimeSpan.FromSeconds(1), Binding("exec-k")), CancellationToken.None, null);

            Assert.True(summary.Exit == DispatchExit.Idle && summary.Reconciled == 4 && summary.StillPending == 0, summary.Exit + " " + summary.Reconciled + " " + summary.StillPending);
            string[] journal = _journal.Entries;
            Assert.Equal(new[] { "Take Waiter Held", "Take Run Held", "Close Waiter", "Reconcile exec-k" }, journal.Take(4).ToArray());
            Assert.Equal("Close Run", journal.Last());
            Assert.Equal(new[] { "exec-k", "exec-a", "exec-c", "exec-c" }, Reconciled());
            Assert.Equal(new[] { TimeSpan.FromSeconds(5), Idle }, _clock.Waits.ToArray());
            Assert.True(_catalog.Requests.Count == 6 && _catalog.Requests.Where((r, i) => i % 2 == 1).All(r => r.Continuation == continuation) && _catalog.Requests.All(r => r.MaxItems == 256 && r.MaxBytes == 1L << 20 && r.Cut.Bound == TimeSpan.FromSeconds(30)), "census pages");
            Assert.True(_inventory.Requests.All(r => r.Cut.Bound == TimeSpan.FromSeconds(30)), "read cuts");
            Assert.True(_recovery.Requests.All(r => r.Cut.Bound == TimeSpan.FromSeconds(45)), "attempt cuts");
        }

        // [Constraint] another Waiter present: the run exits WaiterAlreadyPresent at once, reconciling nothing (not
        //   even its kicked execution) and taking no Run.
        [Fact]
        public void RunDispatch_ExitsAtOnce_WhenAnotherWaiterIsPresent()
        {
            _exclusion.OnTake = which => which == DispatchLock.Waiter ? DispatchHoldStatus.Busy : DispatchHoldStatus.Held;
            DispatchSummary summary = Drive(Request(TimeSpan.FromSeconds(45), TimeSpan.FromSeconds(1), Binding("exec-k")), CancellationToken.None, null);
            Assert.Equal(DispatchExit.WaiterAlreadyPresent, summary.Exit);
            Assert.Equal(new[] { "Take Waiter Busy" }, _journal.Entries);
        }

        // [Constraint] Run held elsewhere for the whole WaiterBound: polls of 250 ms clamped to the slice's remainder,
        //   then Waiter closed before a fresh census; a clean census exits WaiterBoundElapsed with nothing reconciled,
        //   while a census owing product work takes Waiter again and, once Run is free, works it.
        [Fact]
        public void RunDispatch_ClosesWaiterThenCensuses_WhenItsWaiterSliceElapses()
        {
            _exclusion.OnTake = which => which == DispatchLock.Run ? DispatchHoldStatus.Busy : DispatchHoldStatus.Held;
            DispatchSummary elapsed = Drive(Request(TimeSpan.FromSeconds(45), TimeSpan.FromMilliseconds(600), Binding("exec-k")), CancellationToken.None, null);
            Assert.Equal(DispatchExit.WaiterBoundElapsed, elapsed.Exit);
            Assert.Equal(new[] { TimeSpan.FromMilliseconds(250), TimeSpan.FromMilliseconds(250), TimeSpan.FromMilliseconds(100) }, _clock.Waits.ToArray());
            string[] journal = _journal.Entries;
            Assert.True(Array.IndexOf(journal, "Close Waiter") < Array.IndexOf(journal, "Enumerate") && Reconciled().Length == 0, string.Join(" | ", journal));

            var owed = new DispatchLoopUnitTest();
            owed._state["exec-a"] = "owed";
            int runTakes = 0;
            owed._exclusion.OnTake = which => which == DispatchLock.Waiter ? DispatchHoldStatus.Held : (++runTakes <= 4 ? DispatchHoldStatus.Busy : DispatchHoldStatus.Held);
            owed._recovery.OnReconcile = r => { owed._state["exec-a"] = "done"; return Answer(ReconcileStatus.Settled); };
            DispatchSummary worked = owed.Drive(Request(TimeSpan.FromSeconds(45), TimeSpan.FromMilliseconds(600), null), CancellationToken.None, null);
            Assert.Equal(DispatchExit.Idle, worked.Exit);
            Assert.Equal(2, owed._journal.Entries.Count(e => e == "Take Waiter Held"));
            Assert.Equal(new[] { "exec-a" }, owed.Reconciled());
        }

        // [Constraint] a census with a Partial page, or an unread (Expired) inventory read, is never clean: it backs
        //   off instead of waiting IdleBound, and idles only after a complete clean census.
        [Fact]
        public void RunDispatch_NeverIdles_OnAPartialOrUnreadCensus()
        {
            _state["exec-a"] = "done";
            int pages = 0, reads = 0;
            _catalog.OnEnumerate = r => ++pages == 1
                ? new EnumerateResult(EnumerateStatus.Partial, ImmutableArray.Create(new CatalogItem(Binding("exec-a"), null)), false, null, ImmutableArray.Create("damaged"))
                : Page(new[] { "exec-a" }, null);
            _inventory.OnRead = r => ++reads == 2 ? new EvidenceAnswer(EvidenceReadStatus.Expired, null, EvidenceRefusal.None) : Inventory("done");
            DispatchSummary summary = Drive(Request(TimeSpan.FromSeconds(45), TimeSpan.FromSeconds(1), null), CancellationToken.None, null);
            Assert.Equal(DispatchExit.Idle, summary.Exit);
            Assert.Equal(new[] { TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(5), Idle }, _clock.Waits.ToArray());
        }

        // [Constraint] a binding whose answer carries ReleaseOwed is reconciled again even when the census lists
        //   nothing, with a backoff between passes, until its answer no longer carries it; only then the idle exit.
        [Fact]
        public void RunDispatch_ReDrivesRetainedOwnership_EvenWhenTheCensusIsClean()
        {
            int calls = 0;
            _recovery.OnReconcile = r => ++calls <= 2 ? Answer(ReconcileStatus.Pending, ReconcilePending.ReleaseOwed) : Answer(ReconcileStatus.Settled);
            DispatchSummary summary = Drive(Request(TimeSpan.FromSeconds(45), TimeSpan.FromSeconds(1), Binding("exec-k")), CancellationToken.None, null);
            Assert.Equal(DispatchExit.Idle, summary.Exit);
            Assert.Equal(new[] { "exec-k", "exec-k", "exec-k" }, Reconciled());
            Assert.Equal(new[] { TimeSpan.FromSeconds(5), Idle }, _clock.Waits.ToArray());
        }

        // [Constraint] a Refused binding is not reconciled again in the run and cannot keep the worker, though its
        //   handoff still names owed work.
        [Fact]
        public void RunDispatch_DoesNotRetryARefusedBinding()
        {
            _state["exec-a"] = "owed";
            _recovery.OnReconcile = r => Answer(ReconcileStatus.Refused);
            DispatchSummary summary = Drive(Request(TimeSpan.FromSeconds(45), TimeSpan.FromSeconds(1), null), CancellationToken.None, null);
            Assert.Equal(DispatchExit.Idle, summary.Exit);
            Assert.Equal(new[] { "exec-a" }, Reconciled());
        }

        // [Constraint] the budget is the caller's: a zero, negative or unbounded ReconciliationBudget is refused before
        //   any lock; a second, distinct budget reaches every attempt unchanged.
        [Fact]
        public void RunDispatch_TakesTheSuppliedReconciliationBudget_AndRefusesAnInvalidOne()
        {
            foreach (TimeSpan invalid in new[] { TimeSpan.Zero, TimeSpan.FromSeconds(-1), TimeSpan.MaxValue })
            {
                DispatchSummary refused = Loop().RunDispatch(Request(invalid, TimeSpan.FromSeconds(1), Binding("exec-k")), CancellationToken.None);
                Assert.Equal(DispatchExit.Unavailable, refused.Exit);
            }
            Assert.Empty(_journal.Entries);

            Drive(Request(TimeSpan.FromSeconds(90), TimeSpan.FromSeconds(1), Binding("exec-k")), CancellationToken.None, null);
            Assert.True(_recovery.Requests.Count == 1 && _recovery.Requests[0].Cut.Bound == TimeSpan.FromSeconds(90), "attempt cut");
        }

        // [Constraint] cancellation during the idle wait answers Cancelled after closing the Run lock it holds.
        [Fact]
        public void RunDispatch_ClosesRunAndAnswersCancelled_WhenCancelledWhileIdle()
        {
            using (var source = new CancellationTokenSource())
            {
                DispatchSummary summary = Drive(Request(TimeSpan.FromSeconds(45), TimeSpan.FromSeconds(1), null), source.Token, due =>
                {
                    if (due != Idle) return true;
                    source.Cancel();
                    return false;
                });
                Assert.Equal(DispatchExit.Cancelled, summary.Exit);
                Assert.Equal("Close Run", _journal.Entries.Last());
            }
        }

        // [Constraint] ExecutionIds differing only in ASCII case are one execution: a retained binding kicked as
        //   "EXECUTION-1" is not reconciled a second time in a pass whose census already selected "execution-1".
        [Fact]
        public void RunDispatch_TreatsAnAliasSpellingAsTheSameBinding()
        {
            _state["execution-1"] = "owed";
            int calls = 0;
            _recovery.OnReconcile = r =>
            {
                if (++calls == 1) return Answer(ReconcileStatus.Pending, ReconcilePending.ReleaseOwed);
                _state["execution-1"] = "done";
                return Answer(ReconcileStatus.Settled);
            };
            DispatchSummary summary = Drive(Request(TimeSpan.FromSeconds(45), TimeSpan.FromSeconds(1), Binding("EXECUTION-1")), CancellationToken.None, null);
            Assert.Equal(DispatchExit.Idle, summary.Exit);
            Assert.Equal(new[] { "EXECUTION-1", "execution-1" }, Reconciled());
        }
    }
}
