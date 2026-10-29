// ◆ Unit cases for the shared worker's dispatch loop over controlled catalog, inventory, publication, recovery and
//   lock neighbours and a clock whose waits the case releases: lock order, census, re-drive and every exit.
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
        private readonly SourceReadPageBudget _inventoryPages = new SourceReadPageBudget(1, 64 * 1024);
        private readonly SourceReadWorkBudget _inventoryWork = new SourceReadWorkBudget(1024 * 1024);
        private readonly PublicationReadWorkBudget _publicationWork = new PublicationReadWorkBudget(1024 * 1024);

        public DispatchLoopUnitTest()
        {
            _catalog = new ScriptedCatalog(_journal);
            _inventory = new ScriptedInventory(_journal);
            _publication = new ScriptedPublicationRead(_journal);
            _recovery = new ScriptedRecovery(_journal);
            _exclusion = new ScriptedExclusion(_journal);
            _exclusion.OnTake = which => DispatchHoldStatus.Held;
            _catalog.OnEnumerate = r => Page(_state.Keys.ToArray(), null);
            _inventory.OnRead = r => Inventory(r, _state.ContainsKey(r.Binding.ExecutionId.ToLowerInvariant()) ? _state[r.Binding.ExecutionId.ToLowerInvariant()] : "absent");
            _publication.OnRead = r => Published(r.Binding, "manifest-1");
            _recovery.OnReconcile = r => Answer(ReconcileStatus.Settled);
        }

        private DispatchLoop Loop() { return new DispatchLoop(_recovery, _catalog, _inventory, _publication, _exclusion, new DispatchRun(), new CensusTally(), _clock, _inventoryPages, _inventoryWork, _publicationWork); }

        private static ExecutionBinding Binding(string executionId) { return new ExecutionBinding(Root, executionId, "activation-1"); }

        private static ExecutionBinding Binding(StorageRoot root, string executionId, string activationId) { return new ExecutionBinding(root, executionId, activationId); }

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
        private static EvidenceAnswer Inventory(ReadEvidenceRequest request, string state)
        {
            if (request.Selection.Kind != EvidenceReadKind.Summary) throw new InvalidOperationException("dispatch selects only inventory Summary");
            if (state == "absent") return new EvidenceAnswer(EvidenceReadStatus.Absent, null, null, null, SourceReadIssue.None);
            var handoff = new Handoff("terminal-1", 0, 1, 5);
            string digest = state == "owed" ? null : "manifest-1";
            var summary = new EvidenceSummary(digest == null ? EvidenceStage.HandoffBound : EvidenceStage.Sealed, null, handoff, digest, Completeness.Unknown,
                new EvidenceReadCounts(0, 0, 0, 0, state == "unknown" ? (long?)null : 0, state == "unknown" ? (long?)null : state == "cleanup" ? 1 : 0));
            return new EvidenceAnswer(EvidenceReadStatus.Ready, new EvidenceReadPage(
                new InventoryReadPin(request.Binding, 3, 256, new string('a', 64)), request.Selection, summary), null, null, SourceReadIssue.None);
        }

        private static PublicationAnswer Published(ExecutionBinding binding, string digest)
        { return new PublicationAnswer(PublicationReadStatus.Found, new PublicationRef(binding.ExecutionId, "namespace-1", digest,
            new PublishedFile("foundation", 1, new string('a', 64)), 1, 4), null, null, PublicationReadIssue.None); }

        [Fact]
        public void InventoryScan_KeepsItsOriginalCutAndBudgets_ReleasesBeforeCleanIdle()
        {
            _state["exec-a"] = "done";
            var cursor = new EvidenceReadCursor("dispatch-inventory-scan");
            int reads = 0;
            _inventory.OnRead = read =>
            {
                if (++reads != 1) return Inventory(read, "done");
                _clock.Advance(TimeSpan.FromSeconds(1));
                return new EvidenceAnswer(EvidenceReadStatus.Scanning, null, null, new EvidenceReadProgress(0, 80, cursor), SourceReadIssue.None);
            };
            Assert.Equal(DispatchExit.Idle, Drive(Request(TimeSpan.FromSeconds(45), TimeSpan.FromSeconds(1), null), CancellationToken.None, null).Exit);
            Assert.Equal(_inventory.Requests[0].Cut, _inventory.Requests[1].Cut);
            Assert.Same(cursor, _inventory.Requests[1].Continuation);
            Assert.Contains(cursor, _inventory.Released);
            Assert.All(_inventory.Requests, read =>
            {
                Assert.Equal(EvidenceReadKind.Summary, read.Selection.Kind);
                Assert.Equal(0, read.FromIndex);
                Assert.Same(_inventoryPages, read.PageBudget);
                Assert.Same(_inventoryWork, read.WorkBudget);
            });
            Assert.Empty(Reconciled());
            Assert.Equal(new[] { Idle }, _clock.Waits.ToArray());
        }

        [Fact]
        public void UnknownCountsOrReaderPressure_NeverStartIdle_UntilAHealthyCompleteHeader()
        {
            foreach (bool pressure in new[] { false, true })
            {
                var test = new DispatchLoopUnitTest();
                test._state["exec-a"] = "done";
                bool healthy = false;
                test._inventory.OnRead = read => healthy ? Inventory(read, "done") : pressure
                    ? new EvidenceAnswer(EvidenceReadStatus.Unavailable, null, null, null, SourceReadIssue.ReaderCapacity)
                    : Inventory(read, "unknown");
                DispatchSummary answer = test.Drive(Request(TimeSpan.FromSeconds(45), TimeSpan.FromSeconds(1), null), CancellationToken.None,
                    due => { healthy = true; return true; });
                Assert.Equal(DispatchExit.Idle, answer.Exit);
                Assert.Equal(new[] { TimeSpan.FromSeconds(5), Idle }, test._clock.Waits.ToArray());
                Assert.Empty(test.Reconciled());
                Assert.Equal("Close Run", test._journal.Entries.Last());
            }
        }

        [Fact]
        public void PublicationScan_IsSameCut_AndAnotherManifestCannotDischargeThisSeal()
        {
            _state["exec-a"] = "done";
            var cursor = new PublicationReadCursor("dispatch-publication-scan");
            int reads = 0;
            bool matching = false;
            _publication.OnRead = read => ++reads == 1
                ? new PublicationAnswer(PublicationReadStatus.Scanning, null, null, new PublicationReadProgress(0, 80, cursor), PublicationReadIssue.None)
                : Published(read.Binding, matching ? "manifest-1" : "other-manifest");
            DispatchSummary answer = Drive(Request(TimeSpan.FromSeconds(45), TimeSpan.FromSeconds(1), null), CancellationToken.None,
                due => { matching = true; return true; });
            Assert.Equal(DispatchExit.Idle, answer.Exit);
            Assert.Equal(_publication.Requests[0].Cut, _publication.Requests[1].Cut);
            Assert.Same(cursor, _publication.Requests[1].Continuation);
            Assert.All(_publication.Requests, read => Assert.Same(_publicationWork, read.WorkBudget));
            Assert.Contains(cursor, _publication.Released);
            Assert.Equal(new[] { TimeSpan.FromSeconds(5), Idle }, _clock.Waits.ToArray());
            Assert.Empty(Reconciled());
        }

        [Fact]
        public void QualifiedFailureDischargesPublication_WithoutBorrowingAnotherOrMissingFailure()
        {
            foreach (string first in new[] { "matching", "other-manifest", "missing" })
            {
                var test = new DispatchLoopUnitTest();
                test._state["exec-a"] = "done";
                bool healthy = first == "matching";
                test._publication.OnRead = read => new PublicationAnswer(PublicationReadStatus.Failed, null,
                    first == "missing" && !healthy ? null : new PublicationFailure(PublicationFailureReason.SourcePayloadLost,
                        healthy ? "manifest-1" : "other-manifest", null, new PublishedFile("failure.record", 1, new string('a', 64)), 1), null, PublicationReadIssue.None);
                DispatchSummary answer = test.Drive(Request(TimeSpan.FromSeconds(45), TimeSpan.FromSeconds(1), null), CancellationToken.None,
                    due => { healthy = true; return true; });
                Assert.Equal(DispatchExit.Idle, answer.Exit);
                Assert.Equal(first == "matching" ? new[] { Idle } : new[] { TimeSpan.FromSeconds(5), Idle }, test._clock.Waits.ToArray());
                Assert.Empty(test.Reconciled());
                Assert.Equal("Close Run", test._journal.Entries.Last());
            }
        }

        [Fact]
        public void InventoryScanExpiry_ReleasesAndKeepsTheCensusUnclean_WithoutRenewingTheRead()
        {
            _state["exec-a"] = "done";
            var cursor = new EvidenceReadCursor("dispatch-expired-inventory");
            int reads = 0;
            _inventory.OnRead = read =>
            {
                if (++reads != 1) return Inventory(read, "done");
                _clock.Advance(read.Cut.Bound);
                return new EvidenceAnswer(EvidenceReadStatus.Scanning, null, null, new EvidenceReadProgress(0, 80, cursor), SourceReadIssue.None);
            };
            Assert.Equal(DispatchExit.Idle, Drive(Request(TimeSpan.FromSeconds(45), TimeSpan.FromSeconds(1), null), CancellationToken.None, null).Exit);
            Assert.Contains(cursor, _inventory.Released);
            Assert.Equal(new[] { TimeSpan.FromSeconds(5), Idle }, _clock.Waits.ToArray());
            Assert.Null(_inventory.Requests[1].Continuation);
            Assert.NotEqual(_inventory.Requests[0].Cut, _inventory.Requests[1].Cut);
            Assert.Empty(Reconciled());
        }

        // [Constraint] runs the loop on its own thread and releases each wait it arms by advancing the clock past it,
        //   unless the observer answers false (then the wait stays armed); bounded by a real-time watchdog.
        private DispatchSummary Drive(RunDispatchRequest request, CancellationToken token, Func<TimeSpan, bool> onWait) { return Drive(Loop(), request, token, onWait); }

        private DispatchSummary Drive(DispatchLoop loop, RunDispatchRequest request, CancellationToken token, Func<TimeSpan, bool> onWait)
        {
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
            _inventory.OnRead = r => ++reads == 2 ? new EvidenceAnswer(EvidenceReadStatus.Expired, null, null, null, SourceReadIssue.None) : Inventory(r, "done");
            DispatchSummary summary = Drive(Request(TimeSpan.FromSeconds(45), TimeSpan.FromSeconds(1), null), CancellationToken.None, null);
            Assert.Equal(DispatchExit.Idle, summary.Exit);
            Assert.Equal(new[] { TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(5), Idle }, _clock.Waits.ToArray());
        }

        // [Constraint] a binding whose answer carries ReleaseOwed is reconciled again on each pass while the worker is
        //   alive for other reasons (here another execution's product work), even though the census never selects it,
        //   until its answer no longer carries it; that retained duty itself never brings the backoff.
        [Fact]
        public void RunDispatch_ReDrivesRetainedOwnership_OnEachPassWhileTheWorkerIsAlive()
        {
            _state["exec-a"] = "owed";
            int kicked = 0, owed = 0;
            _recovery.OnReconcile = r =>
            {
                if (r.Binding.ExecutionId == "exec-k") return ++kicked <= 2 ? Answer(ReconcileStatus.Pending, ReconcilePending.ReleaseOwed) : Answer(ReconcileStatus.Settled);
                if (++owed == 1) return Answer(ReconcileStatus.Pending, ReconcilePending.JobsPending);
                _state["exec-a"] = "done";
                return Answer(ReconcileStatus.Settled);
            };
            DispatchSummary summary = Drive(Request(TimeSpan.FromSeconds(45), TimeSpan.FromSeconds(1), Binding("exec-k")), CancellationToken.None, null);
            Assert.True(summary.Exit == DispatchExit.Idle && summary.StillPending == 0, summary.Exit + " " + summary.StillPending);
            Assert.Equal(new[] { "exec-k", "exec-a", "exec-k", "exec-a", "exec-k" }, Reconciled());
            Assert.Equal(new[] { TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(5), Idle }, _clock.Waits.ToArray());
        }

        // [Constraint] a release that never confirms does not keep the worker: with nothing else to do it is re-driven
        //   once in the pass, then the run takes the ordinary idle course (IdleBound, a clean census) and exits Idle,
        //   closing Run last and disclosing the retained duty in StillPending.
        [Fact]
        public void RunDispatch_ExitsIdle_DisclosingAReleaseThatNeverConfirms()
        {
            _recovery.OnReconcile = r => Answer(ReconcileStatus.Pending, ReconcilePending.ReleaseOwed);
            DispatchSummary summary = Drive(Request(TimeSpan.FromSeconds(45), TimeSpan.FromSeconds(1), Binding("exec-k")), CancellationToken.None, null);
            Assert.True(summary.Exit == DispatchExit.Idle && summary.StillPending == 1 && summary.Reconciled == 2, summary.Exit + " " + summary.StillPending + " " + summary.Reconciled);
            Assert.Equal(new[] { "exec-k", "exec-k" }, Reconciled());
            Assert.Equal(new[] { Idle }, _clock.Waits.ToArray());
            Assert.Equal("Close Run", _journal.Entries.Last());
        }

        // [Constraint] a known retained route survives a throwing retry while another binding progresses: the kicked
        //   binding answers ReleaseOwed, its re-drive throws during the first pass (route kept, though its product work
        //   is now refused), and it is serviced again on the next pass, whose answer without ReleaseOwed (actual
        //   retirement) clears it: the run ends Idle with nothing pending.
        [Fact]
        public void RunDispatch_KeepsARetainedRouteAcrossAThrowingRetry_UntilRetirementClearsIt()
        {
            _state["exec-a"] = "owed";
            int kicked = 0, owed = 0;
            _recovery.OnReconcile = r =>
            {
                if (r.Binding.ExecutionId == "exec-k")
                {
                    if (++kicked == 1) return Answer(ReconcileStatus.Pending, ReconcilePending.ReleaseOwed);
                    if (kicked == 2) throw new InvalidOperationException("retry fault");
                    return Answer(ReconcileStatus.Settled);
                }
                if (++owed == 1) return Answer(ReconcileStatus.Pending, ReconcilePending.JobsPending);
                _state["exec-a"] = "done";
                return Answer(ReconcileStatus.Settled);
            };
            DispatchSummary summary = Drive(Request(TimeSpan.FromSeconds(45), TimeSpan.FromSeconds(1), Binding("exec-k")), CancellationToken.None, null);
            Assert.True(summary.Exit == DispatchExit.Idle && summary.StillPending == 0, summary.Exit + " " + summary.StillPending);
            Assert.Equal(new[] { "exec-k", "exec-a", "exec-k", "exec-a", "exec-k" }, Reconciled());
        }

        // [Constraint] a retained route outlives the RunDispatch call that learned it: a second call on the same loop
        //   (same process) services it in its first pass even with a clean census and no kick, counts it while it stays
        //   retained, and clears it once an answer establishes the ownership gone.
        [Fact]
        public void RunDispatch_ServicesAnEarlierCallsRetainedRoute_InTheNextCall()
        {
            int kicked = 0;
            _recovery.OnReconcile = r => ++kicked <= 3 ? Answer(ReconcileStatus.Pending, ReconcilePending.ReleaseOwed) : Answer(ReconcileStatus.Settled);
            DispatchLoop loop = Loop();
            DispatchSummary first = Drive(loop, Request(TimeSpan.FromSeconds(45), TimeSpan.FromSeconds(1), Binding("exec-k")), CancellationToken.None, null);
            Assert.True(first.Exit == DispatchExit.Idle && first.StillPending == 1, "first: " + first.Exit + " " + first.StillPending);
            DispatchSummary second = Drive(loop, Request(TimeSpan.FromSeconds(45), TimeSpan.FromSeconds(1), null), CancellationToken.None, null);
            Assert.True(second.Exit == DispatchExit.Idle && second.StillPending == 1 && second.Reconciled == 1, "second: " + second.Exit + " " + second.StillPending + " " + second.Reconciled);
            DispatchSummary third = Drive(loop, Request(TimeSpan.FromSeconds(45), TimeSpan.FromSeconds(1), null), CancellationToken.None, null);
            Assert.True(third.Exit == DispatchExit.Idle && third.StillPending == 0 && third.Reconciled == 1, "third: " + third.Exit + " " + third.StillPending + " " + third.Reconciled);
            Assert.Equal(new[] { "exec-k", "exec-k", "exec-k", "exec-k" }, Reconciled());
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
            Assert.Equal(0, summary.StillPending);
            Assert.Equal(new[] { "exec-a" }, Reconciled());
        }

        // [Constraint] the budgets are the caller's and refused before any lock: a zero, negative or unbounded
        //   ReconciliationBudget or WaiterBound, or a negative IdleBound, answers Unavailable at once (each refusal is
        //   awaited for a bounded real time, so a refusal that would wait fails by name); a second, distinct budget
        //   reaches every attempt unchanged.
        [Fact]
        public void RunDispatch_TakesTheSuppliedReconciliationBudget_AndRefusesAnInvalidOne()
        {
            var invalid = new List<RunDispatchRequest>();
            foreach (TimeSpan bad in new[] { TimeSpan.Zero, TimeSpan.FromSeconds(-1), TimeSpan.MaxValue })
            {
                invalid.Add(Request(bad, TimeSpan.FromSeconds(1), Binding("exec-k")));
                invalid.Add(Request(TimeSpan.FromSeconds(45), bad, Binding("exec-k")));
            }
            invalid.Add(new RunDispatchRequest(Root, TimeSpan.FromSeconds(-1), TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(45), Binding("exec-k")));
            using (var stop = new CancellationTokenSource())
            {
                foreach (RunDispatchRequest request in invalid)
                {
                    DispatchLoop loop = Loop();
                    Task<DispatchSummary> refusal = Task.Run(() => loop.RunDispatch(request, stop.Token));
                    bool answered = refusal.Wait(TimeSpan.FromSeconds(5));
                    if (!answered) stop.Cancel();
                    Assert.True(answered, "not refused at once: budget " + request.ReconciliationBudget + ", waiter " + request.WaiterBound + ", idle " + request.IdleBound);
                    Assert.Equal(DispatchExit.Unavailable, refusal.Result.Exit);
                }
            }
            Assert.Empty(_journal.Entries);

            Drive(Request(TimeSpan.FromSeconds(90), TimeSpan.FromSeconds(1), Binding("exec-k")), CancellationToken.None, null);
            Assert.True(_recovery.Requests.Count == 1 && _recovery.Requests[0].Cut.Bound == TimeSpan.FromSeconds(90), "attempt cut");
        }

        // [Constraint] an attempt that throws is that binding's failure: the run is not unwound, the binding is not
        //   retried in the run though its handoff still names owed work, it counts in StillPending, the other bindings
        //   are still worked, and the run exits Idle with Waiter and Run each closed once.
        [Fact]
        public void RunDispatch_RecordsAThrowingAttemptAsThatBindingsFailure_WithoutUnwindingTheRun()
        {
            _state["exec-a"] = "owed";
            _state["exec-b"] = "owed";
            _recovery.OnReconcile = r =>
            {
                if (r.Binding.ExecutionId == "exec-a") throw new InvalidOperationException("recovery fault");
                _state[r.Binding.ExecutionId] = "done";
                return Answer(ReconcileStatus.Settled);
            };
            DispatchSummary summary = Drive(Request(TimeSpan.FromSeconds(45), TimeSpan.FromSeconds(1), null), CancellationToken.None, null);
            Assert.True(summary.Exit == DispatchExit.Idle && summary.StillPending == 1, summary.Exit + " " + summary.StillPending);
            Assert.Equal(new[] { "exec-a", "exec-b" }, Reconciled());
            Assert.Equal(1, _journal.Entries.Count(e => e == "Close Waiter"));
            Assert.Equal(1, _journal.Entries.Count(e => e == "Close Run"));
            Assert.Equal("Close Run", _journal.Entries.Last());
        }

        // [Constraint] a fault that does leave the loop (here the catalog read throws) still closes the Run lock it
        //   holds exactly once, and Waiter exactly once, and the fault propagates unchanged.
        [Fact]
        public void RunDispatch_ClosesEachHeldLockOnce_WhenAFaultLeavesTheLoop()
        {
            var fault = new InvalidOperationException("catalog fault");
            _catalog.OnEnumerate = r => { throw fault; };
            DispatchLoop loop = Loop();
            Task<DispatchSummary> run = Task.Run(() => loop.RunDispatch(Request(TimeSpan.FromSeconds(45), TimeSpan.FromSeconds(1), Binding("exec-k")), CancellationToken.None));
            AggregateException thrown = Assert.Throws<AggregateException>(() => run.Wait(TimeSpan.FromSeconds(10)));
            Assert.Same(fault, thrown.InnerException);
            Assert.Equal(1, _journal.Entries.Count(e => e == "Close Waiter"));
            Assert.Equal(1, _journal.Entries.Count(e => e == "Close Run"));
            Assert.Equal("Close Run", _journal.Entries.Last());
        }

        // [Constraint] an unbounded IdleBound is accepted and its timer arming is clamped to the platform maximum
        //   (4294967294 ms), so arming never throws with Run held; cancellation then ends the wait and closes Run.
        [Fact]
        public void RunDispatch_ClampsTheIdleArming_ForAnUnboundedIdleBound()
        {
            using (var source = new CancellationTokenSource())
            {
                TimeSpan maximum = TimeSpan.FromMilliseconds(4294967294L);
                var request = new RunDispatchRequest(Root, TimeSpan.MaxValue, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(45), null);
                DispatchSummary summary = Drive(request, source.Token, due =>
                {
                    if (due != maximum) return true;
                    source.Cancel();
                    return false;
                });
                Assert.Equal(DispatchExit.Cancelled, summary.Exit);
                Assert.Equal(new[] { maximum }, _clock.Waits.ToArray());
                Assert.Equal("Close Run", _journal.Entries.Last());
            }
        }

        // [Constraint] only the ExecutionId is folded in the loop's key: a census binding whose activation id, or root
        //   identity, differs only in case from a retained kicked binding is another binding, so both are reconciled in
        //   the same pass (the retained one re-driven after the census pick), never merged.
        [Fact]
        public void RunDispatch_TreatsACaseDistinctActivationOrRootAsAnotherBinding()
        {
            var rows = new[]
            {
                new { Name = "activation", Listed = Binding(Root, "exec-1", "Activation-1") },
                new { Name = "root", Listed = Binding(new StorageRoot("ROOT-1"), "exec-1", "activation-1") },
            };
            foreach (var row in rows)
            {
                var test = new DispatchLoopUnitTest();
                ExecutionBinding listed = row.Listed;
                bool listedDone = false;
                int kicked = 0;
                test._catalog.OnEnumerate = r => new EnumerateResult(EnumerateStatus.Page, listedDone ? ImmutableArray<CatalogItem>.Empty : ImmutableArray.Create(new CatalogItem(listed, null)), true, null, ImmutableArray<string>.Empty);
                test._inventory.OnRead = r => Inventory(r, "owed");
                test._recovery.OnReconcile = r =>
                {
                    if (ReferenceEquals(r.Binding, listed)) { listedDone = true; return Answer(ReconcileStatus.Settled); }
                    return ++kicked == 1 ? Answer(ReconcileStatus.Pending, ReconcilePending.ReleaseOwed) : Answer(ReconcileStatus.Settled);
                };
                test.Drive(Request(TimeSpan.FromSeconds(45), TimeSpan.FromSeconds(1), Binding(Root, "exec-1", "activation-1")), CancellationToken.None, null);
                string[] reconciled = test._recovery.Requests.Select(r => r.Binding.Root.Identity + "/" + r.Binding.ExecutionId + "/" + r.Binding.ActivationId).ToArray();
                string listedName = listed.Root.Identity + "/exec-1/" + listed.ActivationId;
                Assert.True(reconciled.SequenceEqual(new[] { "root-1/exec-1/activation-1", listedName, "root-1/exec-1/activation-1" }), row.Name + ": " + string.Join(", ", reconciled));
            }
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
