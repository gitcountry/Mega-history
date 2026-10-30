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

        private DispatchLoop Loop(int window = 256) { return new DispatchLoop(_recovery, _catalog, _inventory, _publication, _exclusion, new DispatchRun(), new CensusTally(), _clock, _inventoryPages, _inventoryWork, _publicationWork, window); }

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
        public void ManyWindows_ReachLateHealthyWork_AfterEarlierRefusals_WithoutCappingMembership()
        {
            string[] ids = Enumerable.Range(1, 9).Select(number => "exec-" + number.ToString("D2")).ToArray();
            foreach (string id in ids) _state[id] = "owed";
            _catalog.OnEnumerate = read =>
            {
                int from = read.Continuation == null ? 0 : Array.IndexOf(ids, read.Continuation.AfterKey) + 1;
                string[] items = ids.Skip(from).Take(2).ToArray();
                CatalogContinuation next = from + items.Length == ids.Length ? null : new CatalogContinuation(Root, null,
                    items.Last(), read.MaxItems, read.MaxBytes, true, true);
                return Page(items, next);
            };
            _recovery.OnReconcile = reconcile =>
            {
                if (reconcile.Binding.ExecutionId != "exec-09") return Answer(ReconcileStatus.Refused);
                _state["exec-09"] = "done";
                return Answer(ReconcileStatus.Settled);
            };
            DispatchSummary result = Drive(Loop(2), Request(TimeSpan.FromSeconds(45), TimeSpan.FromSeconds(1), null), CancellationToken.None, null);
            Assert.Equal("done", _state["exec-09"]);
            Assert.Equal(ids, Reconciled());
            Assert.Equal(5, _catalog.Requests.Count);
            Assert.All(_catalog.Requests, read => Assert.Equal(2, read.MaxItems));
            Assert.Equal(DispatchExit.Unavailable, result.Exit);
            Assert.Equal(9, result.Reconciled);
            Assert.Equal(8, result.LastSweepPending);
            Assert.All(ids.Take(8), id => Assert.Equal("owed", _state[id]));
        }

        [Fact]
        public void CapacityPressure_RetriesANewListedKick_AfterBothHeldRoutesAreServicedAndOneClears()
        { CapacityPressure(0); }

        [Fact]
        public void CapacityPressure_RetriesANewUnselectedKick_AfterBothHeldRoutesAreServicedAndOneClears()
        { CapacityPressure(1); }

        [Fact]
        public void CapacityPressure_RetriesANewMissingCatalogKick_AfterBothHeldRoutesAreServicedAndOneClears()
        { CapacityPressure(2); }

        private void CapacityPressure(int catalog)
        {
            int denied = 0, admitted = 0, oldA = 0, oldB = 0, backoffs = 0;
            bool completed = false;
            _recovery.Retained = ImmutableArray.Create(Binding("exec-old-a"), Binding("exec-old-b"));
            _catalog.OnEnumerate = read => Page(catalog == 2 ? new string[0] : new[] { "exec-new" }, null);
            _inventory.OnRead = read => Inventory(read, completed ? "done" : catalog == 0 ? "owed" : "absent");
            _recovery.OnReconcile = reconcile =>
            {
                string id = reconcile.Binding.ExecutionId;
                bool held = _recovery.Retained.Any(route => route.ExecutionId == id);
                if (!held && _recovery.Retained.Length >= 2)
                {
                    denied++;
                    return Answer(ReconcileStatus.Unavailable);
                }
                if (id == "exec-old-a")
                {
                    oldA++;
                    _recovery.Retained = _recovery.Retained.Where(route => route.ExecutionId != id).ToImmutableArray();
                    return Answer(ReconcileStatus.Settled);
                }
                if (id == "exec-old-b")
                {
                    if (++oldB < 3) return Answer(ReconcileStatus.Pending, ReconcilePending.ReleaseOwed);
                    _recovery.Retained = _recovery.Retained.Where(route => route.ExecutionId != id).ToImmutableArray();
                    return Answer(ReconcileStatus.Settled);
                }
                admitted++;
                completed = true;
                return Answer(ReconcileStatus.Settled);
            };
            DispatchSummary result = Drive(Request(TimeSpan.FromSeconds(45), TimeSpan.FromSeconds(1), Binding("exec-new")), CancellationToken.None, due =>
            {
                if (due == TimeSpan.FromSeconds(5) && ++backoffs == 1)
                {
                    Assert.Equal(1, denied);
                    Assert.Equal(0, admitted);
                    Assert.Equal(1, oldA);
                    Assert.Equal(1, oldB);
                    Assert.Equal("exec-old-b", Assert.Single(_recovery.Retained).ExecutionId);
                }
                return true;
            });
            Assert.True(completed, "the new kicked binding was never admitted after the old slot cleared");
            Assert.Equal(1, admitted);
            Assert.Equal(1, denied);
            Assert.Equal(1, oldA);
            Assert.Equal(3, oldB);
            Assert.True(backoffs >= 1);
            Assert.Equal(DispatchExit.Idle, result.Exit);
            Assert.Empty(_recovery.Retained);
            Assert.Equal(0, result.LastSweepPending);
        }

        [Fact]
        public void FailedUnlistedKick_IsReobservedAfterPartialDiscovery_BeforeACompleteFailureExit()
        {
            for (int mode = 0; mode < 3; mode++)
            {
                var test = new DispatchLoopUnitTest();
                int calls = 0;
                bool clean = false;
                test._catalog.OnEnumerate = read => clean ? Page(new string[0], null)
                    : new EnumerateResult(EnumerateStatus.Partial, ImmutableArray<CatalogItem>.Empty, false, null, ImmutableArray.Create("damaged"));
                int selected = mode;
                test._recovery.OnReconcile = reconcile =>
                {
                    calls++;
                    if (selected == 0) return Answer(ReconcileStatus.Refused);
                    if (selected == 1) return null;
                    throw new InvalidOperationException("unlisted kicked attempt failed");
                };
                DispatchSummary result = test.Drive(Request(TimeSpan.FromSeconds(45), TimeSpan.FromSeconds(1), Binding("exec-k")), CancellationToken.None, due =>
                { Assert.Equal(TimeSpan.FromSeconds(5), due); clean = true; return true; });
                Assert.Equal(DispatchExit.Unavailable, result.Exit);
                Assert.Equal(2, calls);
                Assert.Null(result.LastSweepPending);
            }
        }

        [Fact]
        public void FailedUnlistedKick_IsReobservedWhileOtherWorkKeepsTheCall_AndCanSettle()
        {
            _state["exec-other"] = "owed";
            int kicked = 0, other = 0;
            bool completed = false;
            _recovery.OnReconcile = reconcile =>
            {
                if (reconcile.Binding.ExecutionId == "exec-k")
                {
                    if (++kicked == 1) throw new InvalidOperationException("first kicked attempt failed");
                    completed = true;
                    return Answer(ReconcileStatus.Settled);
                }
                if (++other == 1) return Answer(ReconcileStatus.Pending, ReconcilePending.JobsPending);
                _state["exec-other"] = "done";
                return Answer(ReconcileStatus.Settled);
            };
            DispatchSummary result = Drive(Request(TimeSpan.FromSeconds(45), TimeSpan.FromSeconds(1), Binding("exec-k")), CancellationToken.None, null);
            Assert.True(completed);
            Assert.Equal(2, kicked);
            Assert.Equal(DispatchExit.Idle, result.Exit);
            Assert.Equal("done", _state["exec-other"]);
            Assert.Equal(0, result.LastSweepPending);
        }

        [Fact]
        public void PositiveKickedRetry_SurvivesAnUnestablishedRouteObservation_ThenSettlesOnce()
        {
            bool readable = false, completed = false;
            int calls = 0;
            _recovery.OnReadRetained = () => readable ? ImmutableArray<ExecutionBinding>.Empty : default(ImmutableArray<ExecutionBinding>);
            _recovery.OnReconcile = reconcile =>
            {
                if (++calls == 1) return Answer(ReconcileStatus.Unavailable);
                completed = true;
                return Answer(ReconcileStatus.Settled);
            };
            DispatchSummary result = Drive(Request(TimeSpan.FromSeconds(45), TimeSpan.FromSeconds(1), Binding("exec-k")), CancellationToken.None, due =>
            { readable = true; return true; });
            Assert.True(completed);
            Assert.Equal(2, calls);
            Assert.Equal(DispatchExit.Idle, result.Exit);
            Assert.Equal(0, result.LastSweepPending);
        }

        [Fact]
        public void PositiveKickedRetry_DeduplicatesItsActualHeldRoute_AndStopsAfterSettlement()
        {
            int calls = 0;
            _recovery.OnReconcile = reconcile =>
            {
                if (++calls == 1)
                {
                    _recovery.Retained = ImmutableArray.Create(reconcile.Binding);
                    return Answer(ReconcileStatus.Pending, ReconcilePending.JobsPending);
                }
                _recovery.Retained = ImmutableArray<ExecutionBinding>.Empty;
                return Answer(ReconcileStatus.Settled);
            };
            DispatchSummary result = Drive(Request(TimeSpan.FromSeconds(45), TimeSpan.FromSeconds(1), Binding("exec-k")), CancellationToken.None, null);
            Assert.Equal(DispatchExit.Idle, result.Exit);
            Assert.Equal(new[] { "exec-k", "exec-k" }, Reconciled());
            Assert.Equal(0, result.LastSweepPending);
        }

        [Fact]
        public void TransferredKickedTarget_RetriesAfterHeldClearance_WhenANewAcquisitionIsUnavailable()
        {
            int calls = 0;
            _recovery.OnReconcile = reconcile =>
            {
                if (++calls == 1)
                {
                    _recovery.Retained = ImmutableArray.Create(reconcile.Binding);
                    return Answer(ReconcileStatus.Unavailable);
                }
                _recovery.Retained = ImmutableArray<ExecutionBinding>.Empty;
                return Answer(calls == 2 ? ReconcileStatus.Unavailable : ReconcileStatus.Settled);
            };
            DispatchSummary result = Drive(Request(TimeSpan.FromSeconds(45), TimeSpan.FromSeconds(1), Binding("exec-k")), CancellationToken.None, null);
            Assert.Equal(DispatchExit.Idle, result.Exit);
            Assert.Equal(new[] { "exec-k", "exec-k", "exec-k" }, Reconciled());
            Assert.Equal(new[] { TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(5), Idle }, _clock.Waits.ToArray());
            Assert.Empty(_recovery.Retained);
            Assert.Equal(0, result.LastSweepPending);
        }

        [Fact]
        public void FailedKickedProbe_IsNotAKeepReason_AndExitsAfterOneCompleteSweep()
        {
            _recovery.OnReconcile = reconcile => Answer(ReconcileStatus.Refused);
            DispatchSummary result = Drive(Request(TimeSpan.FromSeconds(45), TimeSpan.FromSeconds(1), Binding("exec-k")), CancellationToken.None, due =>
            { Assert.True(false, "a failed kicked probe must not become a keep reason"); return true; });
            Assert.Equal(DispatchExit.Unavailable, result.Exit);
            Assert.Equal(new[] { "exec-k" }, Reconciled());
            Assert.Empty(_clock.Waits);
            Assert.Null(result.LastSweepPending);
        }

        [Fact]
        public void PrefixArrivalsDuringSweeps_DoNotResetTheCursor_OrHideOlderPendingWork()
        {
            _state["exec-z"] = "owed";
            foreach (char id in "abcdefgh") _state["exec-" + id] = "owed";
            int arrivals = 0, older = 0, waits = 0;
            _catalog.OnEnumerate = read =>
            {
                string after = read.Continuation == null ? null : read.Continuation.AfterKey;
                string[] remaining = _state.Keys.OrderBy(id => id, StringComparer.Ordinal)
                    .Where(id => after == null || string.CompareOrdinal(id, after) > 0).ToArray();
                string[] items = remaining.Take(2).ToArray();
                return Page(items, remaining.Length <= 2 ? null : new CatalogContinuation(Root, null,
                    items.Last(), read.MaxItems, read.MaxBytes, true, true));
            };
            _recovery.OnReconcile = reconcile =>
            {
                string id = reconcile.Binding.ExecutionId;
                if (id == "exec-z" && ++older == 1) return Answer(ReconcileStatus.Pending, ReconcilePending.JobsPending);
                _state[id] = "done";
                if (id != "exec-z" && arrivals < 12)
                {
                    string incoming = "exec-" + (100 - ++arrivals).ToString("D3", System.Globalization.CultureInfo.InvariantCulture);
                    _state[incoming] = "owed";
                }
                return Answer(ReconcileStatus.Settled);
            };
            DispatchSummary result = Drive(Loop(2), Request(TimeSpan.FromSeconds(45), TimeSpan.FromSeconds(1), null), CancellationToken.None, due =>
            {
                if (due == TimeSpan.FromSeconds(5) && ++waits == 1)
                {
                    Assert.Equal(1, older);
                    Assert.Equal(8, arrivals);
                    Assert.Equal(5, _catalog.Requests.Count);
                }
                if (due == TimeSpan.FromSeconds(5) && waits == 2)
                {
                    Assert.Equal(2, older);
                    Assert.Equal(12, arrivals);
                    Assert.Equal("done", _state["exec-z"]);
                }
                return true;
            });
            Assert.Equal(DispatchExit.Idle, result.Exit);
            Assert.Equal(2, older);
            Assert.Equal(12, arrivals);
            Assert.Equal(8, Array.IndexOf(Reconciled(), "exec-z"));
            Assert.All(_state.Values, state => Assert.Equal("done", state));
            Assert.Equal(0, result.LastSweepPending);
        }

        [Fact]
        public void DamagedEmptyWindows_AdvanceBeyondGoodItems_RejectALateAlias_AndReachHealthyWork()
        {
            _state["exec-a"] = "owed";
            _state["exec-z"] = "owed";
            int phase = 0, a = 0;
            _catalog.OnEnumerate = read =>
            {
                string after = read.Continuation == null ? null : read.Continuation.AfterKey;
                if (phase != 0)
                    return after == null ? Page(new[] { "exec-a", "exec-m" }, new CatalogContinuation(Root, null,
                        "exec-m", read.MaxItems, read.MaxBytes, true, true)) : Page(new[] { "exec-z" }, null);
                string[] items = after == null ? new[] { "exec-a" } : after == "exec-b" ? new string[0]
                    : after == "exec-d" ? new[] { "EXEC-A", "exec-f" } : new[] { "exec-m", "exec-z" };
                string next = after == null ? "exec-b" : after == "exec-b" ? "exec-d" : after == "exec-d" ? "exec-g" : null;
                return new EnumerateResult(EnumerateStatus.Partial, items.Select(id => new CatalogItem(Binding(id), null)).ToImmutableArray(),
                    false, next == null ? null : new CatalogContinuation(Root, null, next, read.MaxItems, read.MaxBytes, true, false),
                    ImmutableArray.Create(next ?? "exec-zz-damaged"));
            };
            _recovery.OnReconcile = reconcile =>
            {
                if (reconcile.Binding.ExecutionId.Equals("exec-a", StringComparison.OrdinalIgnoreCase) && ++a == 1)
                    return Answer(ReconcileStatus.Pending, ReconcilePending.JobsPending);
                _state[reconcile.Binding.ExecutionId.ToLowerInvariant()] = "done";
                return Answer(ReconcileStatus.Settled);
            };
            DispatchSummary result = Drive(Loop(2), Request(TimeSpan.FromSeconds(45), TimeSpan.FromSeconds(1), null), CancellationToken.None, due =>
            {
                if (phase == 0)
                {
                    Assert.Equal(TimeSpan.FromSeconds(5), due);
                    Assert.Equal("done", _state["exec-z"]);
                    Assert.Equal(1, a);
                    Assert.Equal(4, _catalog.Requests.Count);
                    phase = 1;
                }
                return true;
            });
            Assert.Equal(DispatchExit.Idle, result.Exit);
            Assert.Equal(new[] { "exec-a", "exec-z", "exec-a" }, Reconciled());
            Assert.Equal(0, result.LastSweepPending);
            Assert.Equal("done", _state["exec-a"]);
        }

        [Fact]
        public void InitialHeldMarker_SurvivesClearanceAndSlotReuse_UntilItsLateCatalogOccurrence()
        {
            _state["exec-a"] = "owed";
            _state["exec-z"] = "owed";
            _recovery.Retained = ImmutableArray.Create(Binding("exec-z"));
            _recovery.OnReconcile = reconcile =>
            {
                if (reconcile.Binding.ExecutionId == "exec-z")
                {
                    _recovery.Retained = _recovery.Retained.Where(binding => binding.ExecutionId != "exec-z").ToImmutableArray();
                    return Answer(ReconcileStatus.Refused);
                }
                _recovery.Retained = ImmutableArray.Create(reconcile.Binding);
                return Answer(ReconcileStatus.Pending, ReconcilePending.ReleaseOwed);
            };
            DispatchSummary result = Drive(Loop(2), Request(TimeSpan.FromSeconds(45), TimeSpan.FromSeconds(1), null), CancellationToken.None, null);
            Assert.Equal(new[] { "exec-z", "exec-a" }, Reconciled());
            Assert.Equal("exec-a", Assert.Single(_recovery.Retained).ExecutionId);
            Assert.Equal(DispatchExit.Unavailable, result.Exit);
        }

        [Fact]
        public void ExceptionalNewHolding_IsFoundByItsOwner_AndServicedOnALaterCallWithoutCatalogMembership()
        {
            _state["exec-a"] = "owed";
            _recovery.OnReconcile = reconcile =>
            {
                _recovery.Retained = ImmutableArray.Create(reconcile.Binding);
                throw new InvalidOperationException("first invocation retained a finding before throwing");
            };
            DispatchLoop loop = Loop();
            Assert.Equal(DispatchExit.Unavailable, Drive(loop, Request(TimeSpan.FromSeconds(45), TimeSpan.FromSeconds(1), null), CancellationToken.None, null).Exit);
            _state.Clear();
            _recovery.OnReconcile = reconcile => { _recovery.Retained = ImmutableArray<ExecutionBinding>.Empty; return Answer(ReconcileStatus.Settled); };
            Assert.Equal(DispatchExit.Idle, Drive(loop, Request(TimeSpan.FromSeconds(45), TimeSpan.FromSeconds(1), null), CancellationToken.None, null).Exit);
            Assert.Equal(new[] { "exec-a", "exec-a" }, Reconciled());
            Assert.Empty(_recovery.Retained);
        }

        [Fact]
        public void NonadvancingContinuation_StopsTheSweepBeforeAnotherEffect_AndCancellationKeepsCountsUnknown()
        {
            _state["exec-a"] = "owed";
            _catalog.OnEnumerate = read => Page(new[] { "exec-a" }, new CatalogContinuation(Root, null, "exec-a", read.MaxItems, read.MaxBytes, true, true));
            _recovery.OnReconcile = reconcile => Answer(ReconcileStatus.Pending, ReconcilePending.JobsPending);
            using (var stop = new CancellationTokenSource())
            {
                DispatchSummary result = Drive(Request(TimeSpan.FromSeconds(45), TimeSpan.FromSeconds(1), null), stop.Token, due =>
                {
                    Assert.Equal(new[] { "exec-a" }, Reconciled());
                    Assert.Equal(2, _catalog.Requests.Count);
                    stop.Cancel();
                    return false;
                });
                Assert.Equal(DispatchExit.Cancelled, result.Exit);
                Assert.Null(result.LastSweepPending);
                Assert.Equal(1, result.Reconciled);
                Assert.Equal("Close Run", _journal.Entries.Last());
            }
        }

        [Fact]
        public void CancellationBetweenWindows_StartsNoFurtherReadOrEffect_AndLeavesTheSweepUnknown()
        {
            using (var stop = new CancellationTokenSource())
            {
                _state["exec-a"] = "owed";
                _catalog.OnEnumerate = read => Page(new[] { "exec-a" }, new CatalogContinuation(Root, null, "exec-a", read.MaxItems, read.MaxBytes, true, true));
                _recovery.OnReconcile = reconcile => { stop.Cancel(); return Answer(ReconcileStatus.Cancelled); };
                DispatchSummary result = Drive(Request(TimeSpan.FromSeconds(45), TimeSpan.FromSeconds(1), null), stop.Token, null);
                Assert.Equal(DispatchExit.Cancelled, result.Exit);
                Assert.Single(_catalog.Requests);
                Assert.Equal(new[] { "exec-a" }, Reconciled());
                Assert.Null(result.LastSweepPending);
                Assert.Equal("Close Run", _journal.Entries.Last());
            }
        }

        [Fact]
        public void ObservedCounts_CrossIntRange_AndBecomeUnknownInsteadOfWrappingLong()
        {
            Assert.Equal((long)int.MaxValue + 1, DispatchRun.Advance(int.MaxValue));
            Assert.Equal((long)int.MaxValue + 1, CensusTally.Advance(int.MaxValue));
            Assert.Equal(long.MaxValue, DispatchRun.Advance(long.MaxValue - 1));
            Assert.Equal(long.MaxValue, CensusTally.Advance(long.MaxValue - 1));
            Assert.Null(DispatchRun.Advance(long.MaxValue));
            Assert.Null(CensusTally.Advance(long.MaxValue));
            Assert.Null(DispatchRun.Advance(null));
            Assert.Null(CensusTally.Advance(null));
        }

        [Fact]
        public void PartialSweep_RefusedNullOrThrow_RetriesUntilAHealthyCompleteObservation()
        {
            for (int mode = 0; mode < 3; mode++)
            {
                var test = new DispatchLoopUnitTest();
                test._state["exec-a"] = "owed";
                bool healthy = false;
                test._catalog.OnEnumerate = read => healthy ? Page(new[] { "exec-a" }, null)
                    : new EnumerateResult(EnumerateStatus.Partial, ImmutableArray.Create(new CatalogItem(Binding("exec-a"), null)), false, null, ImmutableArray.Create("damaged"));
                int selected = mode;
                test._recovery.OnReconcile = reconcile =>
                {
                    if (!healthy)
                    {
                        if (selected == 0) return Answer(ReconcileStatus.Refused);
                        if (selected == 1) return null;
                        throw new InvalidOperationException("partial-sweep failure");
                    }
                    test._state["exec-a"] = "done";
                    return Answer(ReconcileStatus.Settled);
                };
                DispatchSummary result = test.Drive(Request(TimeSpan.FromSeconds(45), TimeSpan.FromSeconds(1), null), CancellationToken.None, due =>
                {
                    if (!healthy) { Assert.Equal(TimeSpan.FromSeconds(5), due); healthy = true; }
                    return true;
                });
                Assert.Equal(DispatchExit.Idle, result.Exit);
                Assert.Equal("done", test._state["exec-a"]);
                Assert.Equal(new[] { "exec-a", "exec-a" }, test.Reconciled());
                Assert.Equal(0, result.LastSweepPending);
            }
        }

        [Fact]
        public void MissingOrThrowingHeldRouteObservation_RetriesBeforeCleanIdle_WithoutInventingEmptyState()
        {
            foreach (bool throwing in new[] { false, true })
            {
                var test = new DispatchLoopUnitTest();
                bool healthy = false;
                test._recovery.OnReadRetained = () =>
                {
                    if (healthy) return ImmutableArray<ExecutionBinding>.Empty;
                    if (throwing) throw new InvalidOperationException("route observation failed");
                    return default(ImmutableArray<ExecutionBinding>);
                };
                DispatchSummary result = test.Drive(Request(TimeSpan.FromSeconds(45), TimeSpan.FromSeconds(1), null), CancellationToken.None, due =>
                {
                    if (!healthy) { Assert.Equal(TimeSpan.FromSeconds(5), due); healthy = true; }
                    return true;
                });
                Assert.Equal(DispatchExit.Idle, result.Exit);
                Assert.Equal(new[] { TimeSpan.FromSeconds(5), Idle }, test._clock.Waits.ToArray());
                Assert.Equal(0, result.LastSweepPending);
                Assert.Empty(test.Reconciled());
            }
            var invalid = new DispatchLoopUnitTest();
            Assert.Equal(DispatchExit.Unavailable, invalid.Loop(0).RunDispatch(Request(TimeSpan.FromSeconds(45), TimeSpan.FromSeconds(1), null), CancellationToken.None).Exit);
            Assert.Empty(invalid._journal.Entries);
        }

        [Fact]
        public void DuplicateAliasRoutes_AreUnestablished_AndAValidLaterSnapshotMakesHealthyProgress()
        {
            bool healthy = false;
            _recovery.OnReadRetained = () => healthy ? _recovery.Retained
                : ImmutableArray.Create(Binding("exec-a"), Binding("EXEC-A"));
            _recovery.Retained = ImmutableArray.Create(Binding("exec-a"));
            _recovery.OnReconcile = reconcile => { _recovery.Retained = ImmutableArray<ExecutionBinding>.Empty; return Answer(ReconcileStatus.Settled); };
            DispatchSummary result = Drive(Request(TimeSpan.FromSeconds(45), TimeSpan.FromSeconds(1), null), CancellationToken.None, due =>
            {
                if (!healthy) { Assert.Equal(TimeSpan.FromSeconds(5), due); Assert.Empty(Reconciled()); healthy = true; }
                return true;
            });
            Assert.Equal(DispatchExit.Idle, result.Exit);
            Assert.Equal(new[] { "exec-a" }, Reconciled());
            Assert.Equal(0, result.LastSweepPending);
        }

        [Fact]
        public void CompleteSweep_RefusedRecovery_AnswersUnavailable_AndALaterTriggerCanSettle()
        {
            FailedCompleteSweep(() => Answer(ReconcileStatus.Refused));
        }

        [Fact]
        public void CompleteSweep_NullRecovery_AnswersUnavailable_AndALaterTriggerCanSettle()
        {
            FailedCompleteSweep(() => null);
        }

        [Fact]
        public void CompleteSweep_ThrowingRecovery_AnswersUnavailable_AndALaterTriggerCanSettle()
        {
            FailedCompleteSweep(() => { throw new InvalidOperationException("controlled recovery failure"); });
        }

        [Fact]
        public void PendingHandoffWithoutAHeldRoute_IsCountedAsObservedDuty_WithoutKeepingTheWorker()
        {
            _recovery.OnReconcile = reconcile => Answer(ReconcileStatus.Pending, ReconcilePending.ReleaseOwed);
            using (var stop = new CancellationTokenSource())
            {
                DispatchSummary result = Drive(Request(TimeSpan.FromSeconds(45), TimeSpan.FromSeconds(1), Binding("exec-k")), stop.Token, due =>
                {
                    Assert.Equal(Idle, due);
                    stop.Cancel();
                    return false;
                });
                Assert.Equal(DispatchExit.Cancelled, result.Exit);
                Assert.Empty(_recovery.Retained);
                Assert.Equal(1, result.Reconciled);
                Assert.Equal(1, result.LastSweepPending);
                Assert.Equal(new[] { "exec-k" }, Reconciled());
            }
            DispatchSummary idle = Drive(Request(TimeSpan.FromSeconds(45), TimeSpan.FromSeconds(1), Binding("exec-k")), CancellationToken.None, null);
            Assert.Equal(DispatchExit.Idle, idle.Exit);
            Assert.Equal(new[] { "exec-k", "exec-k" }, Reconciled());
            Assert.Equal(0, idle.LastSweepPending);
        }

        [Fact]
        public void SettledKickedTarget_ClearsBeforeUnrelatedPartialDiscoveryCompletes_WithoutRepeatingItsEffect()
        {
            int pages = 0;
            _catalog.OnEnumerate = read => ++pages == 1
                ? new EnumerateResult(EnumerateStatus.Partial, ImmutableArray<CatalogItem>.Empty, false, null, ImmutableArray.Create("damaged"))
                : Page(new string[0], null);
            _recovery.OnReconcile = reconcile => Answer(ReconcileStatus.Settled);
            DispatchSummary result = Drive(Request(TimeSpan.FromSeconds(45), TimeSpan.FromSeconds(1), Binding("exec-k")), CancellationToken.None, null);
            Assert.Equal(DispatchExit.Idle, result.Exit);
            Assert.Equal(new[] { "exec-k" }, Reconciled());
            Assert.Equal(new[] { TimeSpan.FromSeconds(5), Idle }, _clock.Waits.ToArray());
        }

        [Fact]
        public void CancellationWithAnUnselectedRetryTarget_EndsBeforeAnotherAttempt_AndLeavesCountsUnknown()
        {
            using (var stop = new CancellationTokenSource())
            {
                _recovery.OnReconcile = reconcile => Answer(ReconcileStatus.Unavailable);
                _catalog.OnEnumerate = read => { stop.Cancel(); return Page(new string[0], null); };
                DispatchSummary result = Drive(Request(TimeSpan.FromSeconds(45), TimeSpan.FromSeconds(1), Binding("exec-k")), stop.Token, null);
                Assert.Equal(DispatchExit.Cancelled, result.Exit);
                Assert.Equal(new[] { "exec-k" }, Reconciled());
                Assert.Single(_catalog.Requests);
                Assert.Null(result.LastSweepPending);
                Assert.Empty(_clock.Waits);
                Assert.Equal("Close Run", _journal.Entries.Last());
            }
        }

        private void FailedCompleteSweep(Func<ReconcileAnswer> failure)
        {
            _state["exec-a"] = "owed";
            _recovery.OnReconcile = reconcile => failure();
            var request = new RunDispatchRequest(Root, TimeSpan.Zero, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(45), null);
            DispatchSummary failed = Drive(request, CancellationToken.None, null);
            Assert.Equal(DispatchExit.Unavailable, failed.Exit);
            Assert.Equal("owed", _state["exec-a"]);
            Assert.Equal(new[] { "exec-a" }, Reconciled());
            Assert.Equal("Close Run", _journal.Entries.Last());
            _recovery.OnReconcile = reconcile => { _state["exec-a"] = "done"; return Answer(ReconcileStatus.Settled); };
            DispatchSummary healthy = Drive(request, CancellationToken.None, null);
            Assert.Equal(DispatchExit.Idle, healthy.Exit);
            Assert.Equal("done", _state["exec-a"]);
            Assert.Equal(new[] { "exec-a", "exec-a" }, Reconciled());
        }

        [Fact]
        public void RunDispatch_ClosesItsLocks_WhenItsClockObserverFails_WhileAnotherRunProgresses()
        {
            var healthy = new DispatchLoopUnitTest();
            healthy._state["exec-h"] = "owed";
            healthy._recovery.OnReconcile = reconcile => { healthy._state["exec-h"] = "done"; return Answer(ReconcileStatus.Settled); };
            var fault = new InvalidOperationException("controlled clock-observer failure");
            using (var ready = new ManualResetEventSlim(false))
            using (var resume = new ManualResetEventSlim(false))
            using (var stop = new CancellationTokenSource())
            {
                Task<DispatchSummary> other = Task.Run(() => healthy.Drive(Request(TimeSpan.FromSeconds(45), TimeSpan.FromSeconds(1), null), stop.Token, due =>
                {
                    if (due != TimeSpan.FromSeconds(5)) return true;
                    ready.Set();
                    if (!resume.Wait(TimeSpan.FromSeconds(10))) throw new TimeoutException("the independent run was not released");
                    return true;
                }));
                Exception observed = null;
                bool completed = false;
                try
                {
                    try
                    {
                        Drive(Request(TimeSpan.FromSeconds(45), TimeSpan.FromSeconds(1), null), CancellationToken.None, due =>
                        {
                            if (!ready.Wait(TimeSpan.FromSeconds(10))) throw new TimeoutException("the independent run did not enter its backoff");
                            throw fault;
                        });
                    }
                    catch (Exception error) { observed = error; }
                    resume.Set();
                    completed = other.Wait(TimeSpan.FromSeconds(10));
                }
                finally
                {
                    resume.Set();
                    stop.Cancel();
                    if (!other.Wait(TimeSpan.FromSeconds(5))) throw new TimeoutException("the independent controlled run did not join");
                }
                Assert.Same(fault, observed);
                Assert.Equal("Close Run", _journal.Entries.Last());
                Assert.Equal(1, _journal.Entries.Count(entry => entry == "Close Waiter"));
                Assert.Equal(1, _journal.Entries.Count(entry => entry == "Close Run"));
                Assert.True(completed);
                Assert.Equal(DispatchExit.Idle, other.Result.Exit);
                Assert.Equal("done", healthy._state["exec-h"]);
                Assert.Equal(new[] { "exec-h" }, healthy.Reconciled());
                Assert.Equal("Close Run", healthy._journal.Entries.Last());
            }
        }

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
        //   unless the observer answers false (then the wait stays armed); independently cancels and joins on failure.
        [Fact]
        public void UnsealedHandoffPrecedesEveryPublicationRead_AndCleanupAloneNeverMarksProductBusy()
        {
            var unsealed = new DispatchLoopUnitTest();
            unsealed._state["exec-a"] = "owed";
            bool unsealedBackoff = false;
            DispatchSummary first = unsealed.Drive(Request(TimeSpan.FromSeconds(45), TimeSpan.FromSeconds(1), null),
                CancellationToken.None, due =>
                {
                    Assert.Empty(unsealed._publication.Requests);
                    if (due == TimeSpan.FromSeconds(5))
                    {
                        unsealedBackoff = true;
                        unsealed._state["exec-a"] = "absent";
                    }
                    return true;
                });
            Assert.True(unsealedBackoff);
            Assert.Equal(DispatchExit.Idle, first.Exit);
            Assert.Equal(new[] { "exec-a" }, unsealed.Reconciled());
            Assert.Equal(new[] { TimeSpan.FromSeconds(5), Idle }, unsealed._clock.Waits.ToArray());
            Assert.Empty(unsealed._publication.Requests);

            var auxiliary = new DispatchLoopUnitTest();
            auxiliary._state["exec-a"] = "cleanup";
            var census = new CensusTally();
            var loop = new DispatchLoop(auxiliary._recovery, auxiliary._catalog, auxiliary._inventory,
                auxiliary._publication, auxiliary._exclusion, new DispatchRun(), census, auxiliary._clock,
                auxiliary._inventoryPages, auxiliary._inventoryWork, auxiliary._publicationWork, 2);
            bool cleanupIdle = false;
            DispatchSummary second = auxiliary.Drive(loop,
                Request(TimeSpan.FromSeconds(45), TimeSpan.FromSeconds(1), null), CancellationToken.None, due =>
                {
                    Assert.False(census.ProductOwed);
                    Assert.Equal(Idle, due);
                    cleanupIdle = true;
                    return true;
                });
            Assert.True(cleanupIdle);
            Assert.Equal(DispatchExit.Idle, second.Exit);
            Assert.Equal(new[] { "exec-a" }, auxiliary.Reconciled());
            Assert.Equal(new[] { Idle }, auxiliary._clock.Waits.ToArray());
            Assert.False(census.ProductOwed);
            Assert.Equal(0, second.LastSweepPending);
            Assert.Equal("cleanup", auxiliary._state["exec-a"]);
        }

        private DispatchSummary Drive(RunDispatchRequest request, CancellationToken token, Func<TimeSpan, bool> onWait) { return Drive(Loop(), request, token, onWait); }

        private DispatchSummary Drive(DispatchLoop loop, RunDispatchRequest request, CancellationToken token, Func<TimeSpan, bool> onWait)
        {
            using (var stop = CancellationTokenSource.CreateLinkedTokenSource(token))
            {
                Task<DispatchSummary> run = Task.Run(() => loop.RunDispatch(request, stop.Token));
                Exception primary = null;
                try
                {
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
                catch (Exception error) { primary = error; throw; }
                finally
                {
                    stop.Cancel();
                    bool joined;
                    try { joined = run.Wait(TimeSpan.FromSeconds(5)); }
                    catch (AggregateException) { joined = true; }
                    if (!joined)
                    {
                        var cleanup = new TimeoutException("the controlled dispatch did not join after cancellation");
                        if (primary != null) throw new AggregateException(primary, cleanup);
                        throw cleanup;
                    }
                }
            }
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

            Assert.True(summary.Exit == DispatchExit.Idle && summary.Reconciled == 4 && summary.LastSweepPending == 0, summary.Exit + " " + summary.Reconciled + " " + summary.LastSweepPending);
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

        // [Constraint] an actual owner-reported held route is serviced each pass while other product work keeps this
        //   worker alive, even without catalog selection; its confirmed clearance ends that route's service.
        [Fact]
        public void RunDispatch_ReDrivesRetainedOwnership_OnEachPassWhileTheWorkerIsAlive()
        {
            _state["exec-a"] = "owed";
            int kicked = 0, owed = 0;
            _recovery.OnReconcile = r =>
            {
                if (r.Binding.ExecutionId == "exec-k")
                {
                    _recovery.Retained = ++kicked <= 2 ? ImmutableArray.Create(r.Binding) : ImmutableArray<ExecutionBinding>.Empty;
                    return kicked <= 2 ? Answer(ReconcileStatus.Pending, ReconcilePending.ReleaseOwed) : Answer(ReconcileStatus.Settled);
                }
                if (++owed == 1) return Answer(ReconcileStatus.Pending, ReconcilePending.JobsPending);
                _state["exec-a"] = "done";
                return Answer(ReconcileStatus.Settled);
            };
            DispatchSummary summary = Drive(Request(TimeSpan.FromSeconds(45), TimeSpan.FromSeconds(1), Binding("exec-k")), CancellationToken.None, null);
            Assert.True(summary.Exit == DispatchExit.Idle && summary.LastSweepPending == 0, summary.Exit + " " + summary.LastSweepPending);
            Assert.Equal(new[] { "exec-k", "exec-a", "exec-k", "exec-a", "exec-k" }, Reconciled());
            Assert.Equal(new[] { TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(5), Idle }, _clock.Waits.ToArray());
        }

        // [Constraint] a release that never confirms does not keep the worker: with nothing else to do it is re-driven
        //   once in the pass, then the run takes the ordinary idle course (IdleBound, a clean census) and exits Idle,
        //   closing Run last and disclosing the retained duty in LastSweepPending.
        [Fact]
        public void RunDispatch_ExitsIdle_DisclosingAReleaseThatNeverConfirms()
        {
            _recovery.OnReconcile = r => { _recovery.Retained = ImmutableArray.Create(r.Binding); return Answer(ReconcileStatus.Pending, ReconcilePending.ReleaseOwed); };
            DispatchSummary summary = Drive(Request(TimeSpan.FromSeconds(45), TimeSpan.FromSeconds(1), Binding("exec-k")), CancellationToken.None, null);
            Assert.True(summary.Exit == DispatchExit.Idle && summary.LastSweepPending == 1 && summary.Reconciled == 2, summary.Exit + " " + summary.LastSweepPending + " " + summary.Reconciled);
            Assert.Equal(new[] { "exec-k", "exec-k" }, Reconciled());
            Assert.Equal(new[] { Idle }, _clock.Waits.ToArray());
            Assert.Equal("Close Run", _journal.Entries.Last());
        }

        // [Constraint] a known held route survives a throwing retry while another binding remains positively Pending;
        //   the owner's later snapshot confirms clearance and both bindings then reach healthy completion.
        [Fact]
        public void RunDispatch_KeepsARetainedRouteAcrossAThrowingRetry_UntilRetirementClearsIt()
        {
            _state["exec-a"] = "owed";
            int kicked = 0, owed = 0;
            _recovery.OnReconcile = r =>
            {
                if (r.Binding.ExecutionId == "exec-k")
                {
                    if (++kicked == 1) { _recovery.Retained = ImmutableArray.Create(r.Binding); return Answer(ReconcileStatus.Pending, ReconcilePending.ReleaseOwed); }
                    if (kicked == 2) throw new InvalidOperationException("retry fault");
                    _recovery.Retained = ImmutableArray<ExecutionBinding>.Empty;
                    return Answer(ReconcileStatus.Settled);
                }
                if (++owed <= 2) return Answer(ReconcileStatus.Pending, ReconcilePending.JobsPending);
                _state["exec-a"] = "done";
                return Answer(ReconcileStatus.Settled);
            };
            DispatchSummary summary = Drive(Request(TimeSpan.FromSeconds(45), TimeSpan.FromSeconds(1), Binding("exec-k")), CancellationToken.None, null);
            Assert.True(summary.Exit == DispatchExit.Idle && summary.LastSweepPending == 0, summary.Exit + " " + summary.LastSweepPending);
            Assert.Equal(new[] { "exec-k", "exec-a", "exec-k", "exec-a", "exec-k", "exec-a" }, Reconciled());
        }

        // [Constraint] a retained route outlives the RunDispatch call that learned it: a second call on the same loop
        //   (same process) services it in its first pass even with a clean census and no kick, counts it while it stays
        //   retained, and clears it once an answer establishes the ownership gone.
        [Fact]
        public void RunDispatch_ServicesAnEarlierCallsRetainedRoute_InTheNextCall()
        {
            int kicked = 0;
            _recovery.OnReconcile = r =>
            {
                _recovery.Retained = ++kicked <= 4 ? ImmutableArray.Create(r.Binding) : ImmutableArray<ExecutionBinding>.Empty;
                return kicked <= 4 ? Answer(ReconcileStatus.Pending, ReconcilePending.ReleaseOwed) : Answer(ReconcileStatus.Settled);
            };
            DispatchLoop loop = Loop();
            DispatchSummary first = Drive(loop, Request(TimeSpan.FromSeconds(45), TimeSpan.FromSeconds(1), Binding("exec-k")), CancellationToken.None, null);
            Assert.True(first.Exit == DispatchExit.Idle && first.LastSweepPending == 1, "first: " + first.Exit + " " + first.LastSweepPending);
            DispatchSummary second = Drive(loop, Request(TimeSpan.FromSeconds(45), TimeSpan.FromSeconds(1), null), CancellationToken.None, null);
            Assert.True(second.Exit == DispatchExit.Idle && second.LastSweepPending == 1 && second.Reconciled == 2, "second: " + second.Exit + " " + second.LastSweepPending + " " + second.Reconciled);
            DispatchSummary third = Drive(loop, Request(TimeSpan.FromSeconds(45), TimeSpan.FromSeconds(1), null), CancellationToken.None, null);
            Assert.True(third.Exit == DispatchExit.Idle && third.LastSweepPending == 0 && third.Reconciled == 1, "third: " + third.Exit + " " + third.LastSweepPending + " " + third.Reconciled);
            Assert.Equal(new[] { "exec-k", "exec-k", "exec-k", "exec-k", "exec-k" }, Reconciled());
        }

        // [Constraint] a Refused binding is not reconciled again in the run and cannot keep the worker, though its
        //   handoff still names owed work.
        [Fact]
        public void RunDispatch_DoesNotRetryARefusedBinding()
        {
            _state["exec-a"] = "owed";
            _recovery.OnReconcile = r => Answer(ReconcileStatus.Refused);
            DispatchSummary summary = Drive(Request(TimeSpan.FromSeconds(45), TimeSpan.FromSeconds(1), null), CancellationToken.None, null);
            Assert.Equal(DispatchExit.Unavailable, summary.Exit);
            Assert.Equal(1, summary.LastSweepPending);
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

        // [Constraint] a throwing candidate does not unwind the sweep or hide its owed duty. Other candidates are
        //   still worked; without a positive retry reason the complete sweep exits Unavailable, closing each hold.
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
            Assert.True(summary.Exit == DispatchExit.Unavailable && summary.LastSweepPending == 1, summary.Exit + " " + summary.LastSweepPending);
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
                    test._recovery.Retained = ++kicked == 1 ? ImmutableArray.Create(r.Binding) : ImmutableArray<ExecutionBinding>.Empty;
                    return kicked == 1 ? Answer(ReconcileStatus.Pending, ReconcilePending.ReleaseOwed) : Answer(ReconcileStatus.Settled);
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
                if (++calls == 1) { _recovery.Retained = ImmutableArray.Create(r.Binding); return Answer(ReconcileStatus.Pending, ReconcilePending.ReleaseOwed); }
                _recovery.Retained = ImmutableArray<ExecutionBinding>.Empty;
                _state["execution-1"] = "done";
                return Answer(ReconcileStatus.Settled);
            };
            DispatchSummary summary = Drive(Request(TimeSpan.FromSeconds(45), TimeSpan.FromSeconds(1), Binding("EXECUTION-1")), CancellationToken.None, null);
            Assert.Equal(DispatchExit.Idle, summary.Exit);
            Assert.Equal(new[] { "EXECUTION-1", "EXECUTION-1" }, Reconciled());
        }
    }
}
