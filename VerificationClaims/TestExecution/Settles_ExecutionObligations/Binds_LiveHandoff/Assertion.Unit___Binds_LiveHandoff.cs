// ◆ Unit cases for Binds_LiveHandoff over controlled history, authority, inventory and host-observation neighbours:
//   which durable facts bind the live handoff and settle an earlier execution, and which answers never do.
using System;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecution.Settles_ExecutionObligations;
using Mega.TestExecution.Settles_ExecutionObligations.Binds_LiveHandoff;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Xunit;

namespace Mega.Tests.TestExecution.Settles_ExecutionObligations.Binds_LiveHandoff
{
    public sealed class Binds_LiveHandoffUnitTest
    {
        private const long BoundEpoch = 9;
        private readonly HandoffClock _clock = new HandoffClock();
        private readonly ExecutionReadPageBudget _pageBudget = new ExecutionReadPageBudget(1, 64 * 1024);
        private readonly ExecutionReadWorkBudget _workBudget = new ExecutionReadWorkBudget(1024 * 1024, 64);
        private readonly MonotonicCut _cut;
        private readonly SourceReadPageBudget _inventoryPageBudget = new SourceReadPageBudget(1, 64 * 1024);
        private readonly SourceReadWorkBudget _inventoryWorkBudget = new SourceReadWorkBudget(1024 * 1024);

        public Binds_LiveHandoffUnitTest() { _cut = new MonotonicCut(_clock.GetTimestamp(), TimeSpan.FromSeconds(10)); }

        [Fact]
        public void HistoryAndInventoryPins_FoldOnlyAscii_BeforeBindingOrReadingTenure()
        {
            foreach (bool inventory in new[] { false, true })
            foreach (bool ascii in new[] { true, false })
            {
                string requested = ascii ? "execution-1" : "\u00c9xecution-1";
                string returned = ascii ? "EXECUTION-1" : "\u00e9xecution-1";
                var binding = new ExecutionBinding(ReleaseFacts.Binding().Root, requested, "activation-1");
                var other = new ExecutionBinding(binding.Root, returned, binding.ActivationId);
                var activation = new ActivationSnapshot(binding, "invocation-1", null, null, null, null, null, 1, "meaning-1", ReleaseFacts.LiveEpoch);
                ExecutionSummary summary = ReleaseFacts.Summary(activation, ReleaseFacts.Terminal(ReleaseFacts.TerminalId), ReleaseFacts.Closure(),
                    ReleaseFacts.Cleanup(ObservedEffect.Observed, 9), ReleaseFacts.Delivery(TerminalDeliveryStanding.Delivered, 10));
                var history = new ScriptedExecutionRead(new ReadExecutionResult(new ExecutionReadPage(
                    new ExecutionHistoryPin(inventory ? binding : other, 11, 256, new string('a', 64)), ExecutionReadSelection.ForSummary(), summary)));
                var inventoryHeader = new EvidenceSummary(EvidenceStage.HandoffBound, null, ReleaseFacts.ZeroVideoHandoff(ReleaseFacts.TerminalId, BoundEpoch),
                    null, Completeness.Unknown, new EvidenceReadCounts(0, 0, 0, 0, 0, 0));
                var evidence = new ScriptedEvidenceRead(new EvidenceAnswer(EvidenceReadStatus.Ready, new EvidenceReadPage(
                    new InventoryReadPin(inventory ? other : binding, 4, 256, new string('b', 64)), EvidenceReadSelection.ForSummary(), inventoryHeader), null, null, SourceReadIssue.None));
                var finalization = new ScriptedEvidenceFinalization(_finalization.Answer);
                var authority = new ScriptedAuthorityRead(TenureStanding.Held);
                LiveHandoff unit = Create(history, authority, finalization, evidence, _observation);
                if (inventory)
                {
                    SettlementAnswer answer = unit.ReadSettlement(new SettlementRequest(binding, ReleaseFacts.TerminalId, false, null, _cut), CancellationToken.None);
                    Assert.Equal(ascii ? SettlementStatus.Owed : SettlementStatus.Unavailable, answer.Status);
                    Assert.Equal(ascii ? 1 : 0, authority.Requests.Count);
                }
                else
                {
                    var grant = new WriterGrant(binding, "holder-1", ReleaseFacts.LiveEpoch, "fence-1", GrantPurpose.Live);
                    Assert.Equal(ascii ? LiveHandoffStatus.HandoffBound : LiveHandoffStatus.Unavailable,
                        unit.OfferLiveHandoff(new LiveHandoffRequest(grant, true, _cut), CancellationToken.None).Status);
                    Assert.Equal(ascii ? 1 : 0, finalization.Requests.Count);
                }
            }
        }

        [Fact]
        public void ReadSettlement_InventoryScanReadsOnlySummary_AndReleasesBeforeTenureDecision()
        {
            var cursor = new EvidenceReadCursor("handoff-inventory");
            _evidence.Answer = new EvidenceAnswer(EvidenceReadStatus.Scanning, null, null,
                new EvidenceReadProgress(0, 80, cursor), SourceReadIssue.None);
            _evidence.Then(ReleaseFacts.Inventory(ReleaseFacts.ZeroVideoHandoff(ReleaseFacts.TerminalId, BoundEpoch)));
            SettlementAnswer answer = Subject().ReadSettlement(Settle("", ReleaseFacts.Host()), CancellationToken.None);
            Assert.Equal(SettlementStatus.Owed, answer.Status);
            Assert.Contains(SettlementBlocker.BindingTenureActive, answer.Blockers);
            Assert.Same(cursor, Assert.Single(_evidence.Released));
            Assert.All(_evidence.Requests, read =>
            {
                Assert.Equal(EvidenceReadKind.Summary, read.Selection.Kind);
                Assert.Equal(0, read.FromIndex);
                Assert.Equal(_cut, read.Cut);
                Assert.Same(_inventoryPageBudget, read.PageBudget);
                Assert.Same(_inventoryWorkBudget, read.WorkBudget);
            });
            Assert.Same(cursor, _evidence.Requests[1].Continuation);
            Assert.Single(_authority.Requests);
        }

        [Fact]
        public void ReadSettlement_InventoryPressureDoesNotDischarge_AndHealthyRetryCanReadTenure()
        {
            _evidence.Answer = new EvidenceAnswer(EvidenceReadStatus.Unavailable, null, null, null, SourceReadIssue.ReaderCapacity);
            Assert.Equal(SettlementStatus.Unavailable, Subject().ReadSettlement(Settle("", ReleaseFacts.Host()), CancellationToken.None).Status);
            Assert.Empty(_authority.Requests);
            _evidence.Answer = ReleaseFacts.Inventory(ReleaseFacts.ZeroVideoHandoff(ReleaseFacts.TerminalId, BoundEpoch));
            Assert.Equal(SettlementStatus.Owed, Subject().ReadSettlement(Settle("", ReleaseFacts.Host()), CancellationToken.None).Status);
            Assert.Single(_authority.Requests);
        }

        [Fact]
        public void ReadSettlement_InventoryScanLapseReleasesState_AndNeverReadsTenure()
        {
            var cursor = new EvidenceReadCursor("handoff-inventory-expired");
            _evidence.Answer = new EvidenceAnswer(EvidenceReadStatus.Scanning, null, null,
                new EvidenceReadProgress(0, 80, cursor), SourceReadIssue.None);
            _evidence.OnRead = () => _clock.Advance(_cut.Bound);
            Assert.Equal(SettlementStatus.Expired, Subject().ReadSettlement(Settle("", ReleaseFacts.Host()), CancellationToken.None).Status);
            Assert.Same(cursor, Assert.Single(_evidence.Released));
            Assert.Empty(_authority.Requests);
        }

        [Fact]
        public void ReadSettlement_PostHostScanStartsFresh_AndCannotReuseTheEarlierAbsence()
        {
            ReadExecutionResult activated = ReleaseFacts.Found(ReleaseFacts.Summary(ReleaseFacts.Activation(), null, null));
            var cursor = new ExecutionReadCursor("after-original-host");
            _history.Answer = ReleaseFacts.Read(ReadExecutionStatus.ExecutionAbsent, ReadUnavailableReason.None);
            _history.Then(new ReadExecutionResult(ReadExecutionStatus.Scanning,
                new ExecutionReadProgress(activated.Page.Pin, 0, 80, cursor)), activated);
            _observation.Answer = ReleaseFacts.Observed(ReleaseFacts.Host(), ProcessState.Exited);
            SettlementAnswer answer = Subject().ReadSettlement(Settle("", ReleaseFacts.Host()), CancellationToken.None);
            Assert.Equal(SettlementStatus.Owed, answer.Status);
            Assert.Contains(SettlementBlocker.TerminalNotDurable, answer.Blockers);
            Assert.Null(_history.Requests[0].Continuation);
            Assert.Null(_history.Requests[1].Continuation);
            Assert.Same(cursor, _history.Requests[2].Continuation);
            Assert.All(_history.Requests, read => Assert.Null(read.Expectation));
            Assert.Same(cursor, Assert.Single(_history.Released));
            Assert.Single(_observation.Requests);
        }

        [Fact]
        public void OfferLiveHandoff_CancelledScanReleasesState_AndNeverSubmitsHandoff()
        {
            ReadExecutionResult ready = ReleaseFacts.Found(ReleaseFacts.Releasable());
            var cursor = new ExecutionReadCursor("cancelled-handoff");
            using (var cancellation = new CancellationTokenSource())
            {
                _history.Answer = new ReadExecutionResult(ReadExecutionStatus.Scanning,
                    new ExecutionReadProgress(ready.Page.Pin, 0, 80, cursor));
                _history.OnRead = () => cancellation.Cancel();
                Assert.Equal(LiveHandoffStatus.Cancelled, Subject().OfferLiveHandoff(Offer(true), cancellation.Token).Status);
                Assert.Same(cursor, Assert.Single(_history.Released));
                Assert.Single(_history.Requests);
                Assert.Empty(_finalization.Requests);
            }
        }

        [Fact]
        public void OfferLiveHandoff_ContinuesSummaryScanAtItsOriginalCut_ThenBindsAndReleases()
        {
            ReadExecutionResult ready = ReleaseFacts.Found(ReleaseFacts.Releasable());
            var cursor = new ExecutionReadCursor("handoff-summary");
            _history.Answer = new ReadExecutionResult(ReadExecutionStatus.Scanning,
                new ExecutionReadProgress(ready.Page.Pin, 0, 80, cursor));
            _history.Then(ready);
            Assert.Equal(LiveHandoffStatus.HandoffBound, Subject().OfferLiveHandoff(Offer(true), CancellationToken.None).Status);
            Assert.Same(cursor, Assert.Single(_history.Released));
            Assert.All(_history.Requests, read =>
            {
                Assert.Equal(ExecutionReadKind.Summary, read.Selection.Kind);
                Assert.Equal(_cut, read.Cut);
                Assert.Same(_pageBudget, read.PageBudget);
                Assert.Same(_workBudget, read.WorkBudget);
            });
            Assert.Same(cursor, _history.Requests[1].Continuation);
            Assert.Single(_finalization.Requests);
        }

        [Fact]
        public void OfferLiveHandoff_ReaderPressureDoesNotBind_AndAFreshHealthyCallCanProgress()
        {
            _history.Answer = new ReadExecutionResult(ReadExecutionStatus.Unavailable, ReadUnavailableReason.ReaderCapacity, RefusalExplanation.None);
            Assert.Equal(LiveHandoffStatus.Unavailable, Subject().OfferLiveHandoff(Offer(true), CancellationToken.None).Status);
            Assert.Empty(_finalization.Requests);
            _history.Answer = ReleaseFacts.Found(ReleaseFacts.Releasable());
            Assert.Equal(LiveHandoffStatus.HandoffBound, Subject().OfferLiveHandoff(Offer(true), CancellationToken.None).Status);
            Assert.Single(_finalization.Requests);
        }

        [Fact]
        public void ReadSettlement_ExpiredScanReleasesState_AndNeverClaimsOriginalHostAbsence()
        {
            ReadExecutionResult ready = ReleaseFacts.Found(ReleaseFacts.Releasable());
            var cursor = new ExecutionReadCursor("expired-handoff");
            _history.Answer = new ReadExecutionResult(ReadExecutionStatus.Scanning,
                new ExecutionReadProgress(ready.Page.Pin, 0, 80, cursor));
            _history.OnRead = () => _clock.Advance(_cut.Bound);
            Assert.Equal(SettlementStatus.Expired, Subject().ReadSettlement(Settle("", ReleaseFacts.Host()), CancellationToken.None).Status);
            Assert.Same(cursor, Assert.Single(_history.Released));
            Assert.Empty(_observation.Requests);
            Assert.Empty(_evidence.Requests);
            Assert.Empty(_finalization.Requests);
        }

        private readonly ScriptedExecutionRead _history = new ScriptedExecutionRead(ReleaseFacts.Found(ReleaseFacts.Releasable()));
        private readonly ScriptedAuthorityRead _authority = new ScriptedAuthorityRead(TenureStanding.Held);
        private readonly ScriptedEvidenceFinalization _finalization = new ScriptedEvidenceFinalization(ReleaseFacts.Bind(HandoffStatus.Bound, ReleaseFacts.ZeroVideoHandoff(ReleaseFacts.TerminalId, ReleaseFacts.LiveEpoch), HandoffOwedReason.None));
        private readonly ScriptedEvidenceRead _evidence = new ScriptedEvidenceRead(ReleaseFacts.Inventory(ReleaseFacts.ZeroVideoHandoff(ReleaseFacts.TerminalId, BoundEpoch)));
        private readonly ScriptedHostObservation _observation = new ScriptedHostObservation(ReleaseFacts.Observed(ReadingStatus.Unavailable));

        private LiveHandoff Create(IExecutionRead history, IAuthorityRead authority, IEvidenceFinalization finalization, IEvidenceRead evidence, IHostObservation observation)
        { return new LiveHandoff(history, authority, finalization, evidence, observation, _clock, _pageBudget, _workBudget, _inventoryPageBudget, _inventoryWorkBudget); }
        private LiveHandoff Subject() { return Create(_history, _authority, _finalization, _evidence, _observation); }

        private LiveHandoffRequest Offer(bool temporaryFramesRemoved) { return new LiveHandoffRequest(ReleaseFacts.Grant(), temporaryFramesRemoved, _cut); }

        private SettlementRequest Settle(string expectedTerminal, ProcessRef host) { return Settle(expectedTerminal, false, host); }

        private SettlementRequest Settle(string expectedTerminal, bool acknowledged, ProcessRef host) { return new SettlementRequest(ReleaseFacts.Binding(), expectedTerminal, acknowledged, host, _cut); }

        // [Constraint] a revision with no activation holding exactly one other kind of fact: an event, the recording
        //   closure or a command, each enough on its own to make the record inconsistent.
        private static ExecutionSummary NoActivation(bool withEvent, bool withClosure, bool withCommand)
        {
            return new ExecutionSummary(null, null, withClosure ? ReleaseFacts.Closure() : null,
                withCommand ? (long?)null : 0, 0, withEvent ? 1 : 0, withEvent ? (ObservedEffect?)ObservedEffect.Unknown : null, false);
        }
        private bool SameCut(MonotonicCut cut) { return cut.EntryTimestamp == _cut.EntryTimestamp && cut.Bound == _cut.Bound; }

        private bool Unpinned(ReadExecutionRequest read) { return read.Expectation == null && SameCut(read.Cut); }

        // [Constraint] a zero-video execution with every release fact durable binds at once: one unpinned history read,
        //   then BindHandoff with the grant, that revision's terminal, the caller's TemporaryFramesRemoved and the same
        //   cut; the bound handoff (finite Seal and Publish, no job) is returned and nothing seals or records cleanup.
        [Fact]
        public void OfferLiveHandoff_BindsTheDurableTerminal_WhenEveryReleaseFactIsDurable()
        {
            foreach (bool removed in new[] { true, false })
            {
                var finalization = new ScriptedEvidenceFinalization(_finalization.Answer);
                var history = new ScriptedExecutionRead(ReleaseFacts.Found(ReleaseFacts.Releasable()));
                LiveHandoffAnswer answer = Create(history, _authority, finalization, _evidence, _observation).OfferLiveHandoff(Offer(removed), CancellationToken.None);

                Assert.Equal(LiveHandoffStatus.HandoffBound, answer.Status);
                Assert.Same(finalization.Answer.Handoff, answer.Handoff);
                Assert.Empty(answer.Blockers);
                Assert.Equal(0, answer.Handoff.FrozenJobCount);
                ReadExecutionRequest read = Assert.Single(history.Requests);
                Assert.True(Unpinned(read) && read.Binding.ExecutionId == "execution-1");
                HandoffRequest bound = Assert.Single(finalization.Requests);
                Assert.Equal(ReleaseFacts.TerminalId, bound.TerminalIdentity);
                Assert.Equal(removed, bound.TemporaryFramesRemoved);
                Assert.True(bound.Grant.Epoch == ReleaseFacts.LiveEpoch && bound.Grant.Fence == "fence-1" && SameCut(bound.Cut));
                Assert.Equal(0, finalization.SealOrCleanupCalls);
            }
            Assert.Empty(_authority.Requests);
            Assert.Empty(_evidence.Requests);
            Assert.Empty(_observation.Requests);
        }

        // [Constraint] each unmet release fact is a blocker and nothing is bound; the exactly-permitted rows bind: the
        //   latest Cleanup decides (an earlier Failed then Observed binds, an earlier Observed then Failed does not),
        //   and Undeliverable settles delivery as Delivered does.
        [Fact]
        public void OfferLiveHandoff_ReportsEveryUnmetReleaseFact_AndBindsOnlyWhenEachIsDurable()
        {
            TerminalSnapshot terminal = ReleaseFacts.Terminal(ReleaseFacts.TerminalId);
            LifecycleFact observed = ReleaseFacts.Cleanup(ObservedEffect.Observed, 9), delivered = ReleaseFacts.Delivery(TerminalDeliveryStanding.Delivered, 10);
            var rows = new[]
            {
                new { Name = "no terminal", Snapshot = ReleaseFacts.Summary(ReleaseFacts.Activation(), null, ReleaseFacts.Closure(), observed, delivered), Expected = new[] { HandoffBlocker.TerminalNotDurable } },
                new { Name = "recording open", Snapshot = ReleaseFacts.Summary(ReleaseFacts.Activation(), terminal, null, observed, delivered), Expected = new[] { HandoffBlocker.WritersNotRetired } },
                new { Name = "no cleanup", Snapshot = ReleaseFacts.Summary(ReleaseFacts.Activation(), terminal, ReleaseFacts.Closure(), delivered), Expected = new[] { HandoffBlocker.CleanupNotObserved } },
                new { Name = "cleanup unknown", Snapshot = ReleaseFacts.Summary(ReleaseFacts.Activation(), terminal, ReleaseFacts.Closure(), ReleaseFacts.Cleanup(ObservedEffect.Unknown, 9), delivered), Expected = new[] { HandoffBlocker.CleanupNotObserved } },
                new { Name = "observed then failed", Snapshot = ReleaseFacts.Summary(ReleaseFacts.Activation(), terminal, ReleaseFacts.Closure(), ReleaseFacts.Cleanup(ObservedEffect.Failed, 12), observed, delivered), Expected = new[] { HandoffBlocker.CleanupNotObserved } },
                new { Name = "failed then observed", Snapshot = ReleaseFacts.Summary(ReleaseFacts.Activation(), terminal, ReleaseFacts.Closure(), observed, ReleaseFacts.Cleanup(ObservedEffect.Failed, 7), delivered), Expected = new HandoffBlocker[0] },
                new { Name = "no delivery", Snapshot = ReleaseFacts.Summary(ReleaseFacts.Activation(), terminal, ReleaseFacts.Closure(), observed), Expected = new[] { HandoffBlocker.DeliveryNotSettled } },
                new { Name = "delivery none", Snapshot = ReleaseFacts.Summary(ReleaseFacts.Activation(), terminal, ReleaseFacts.Closure(), observed, ReleaseFacts.Delivery(TerminalDeliveryStanding.None, 10)), Expected = new[] { HandoffBlocker.DeliveryNotSettled } },
                new { Name = "undeliverable", Snapshot = ReleaseFacts.Summary(ReleaseFacts.Activation(), terminal, ReleaseFacts.Closure(), observed, ReleaseFacts.Delivery(TerminalDeliveryStanding.Undeliverable, 10)), Expected = new HandoffBlocker[0] },
                new { Name = "all four", Snapshot = ReleaseFacts.Summary(ReleaseFacts.Activation(), null, null), Expected = new[] { HandoffBlocker.TerminalNotDurable, HandoffBlocker.WritersNotRetired, HandoffBlocker.CleanupNotObserved, HandoffBlocker.DeliveryNotSettled } },
            };
            foreach (var row in rows)
            {
                var finalization = new ScriptedEvidenceFinalization(_finalization.Answer);
                LiveHandoffAnswer answer = Create(new ScriptedExecutionRead(ReleaseFacts.Found(row.Snapshot)), _authority, finalization, _evidence, _observation).OfferLiveHandoff(Offer(true), CancellationToken.None);
                bool binds = row.Expected.Length == 0;
                Assert.True((binds ? LiveHandoffStatus.HandoffBound : LiveHandoffStatus.Owed) == answer.Status, row.Name + ": " + answer.Status);
                Assert.True(row.Expected.SequenceEqual(answer.Blockers), row.Name + ": " + string.Join(",", answer.Blockers));
                Assert.True(finalization.Requests.Count == (binds ? 1 : 0), row.Name + " bound " + finalization.Requests.Count + " times");
            }
        }

        // [Constraint] the inventory's answer is carried, never upgraded: Existing (an equal retry, the same bound
        //   value) binds; Owed keeps its reason; a lost reply (Uncertain), a stale or refused grant, unavailability,
        //   lapse and cancellation stay their own answers with no handoff.
        [Fact]
        public void OfferLiveHandoff_CarriesTheInventoryAnswer_WithoutUpgradingIt()
        {
            Handoff existing = ReleaseFacts.ZeroVideoHandoff(ReleaseFacts.TerminalId, 3);
            var rows = new[]
            {
                new { Bind = ReleaseFacts.Bind(HandoffStatus.Existing, existing, HandoffOwedReason.None), Status = LiveHandoffStatus.HandoffBound, Blockers = new HandoffBlocker[0] },
                new { Bind = ReleaseFacts.Bind(HandoffStatus.Owed, null, HandoffOwedReason.ProducersNotRetired), Status = LiveHandoffStatus.Owed, Blockers = new[] { HandoffBlocker.ProducersNotRetired } },
                new { Bind = ReleaseFacts.Bind(HandoffStatus.Owed, null, HandoffOwedReason.TerminalNotDurable), Status = LiveHandoffStatus.Owed, Blockers = new[] { HandoffBlocker.TerminalNotDurable } },
                new { Bind = ReleaseFacts.Bind(HandoffStatus.Uncertain, null, HandoffOwedReason.None), Status = LiveHandoffStatus.Uncertain, Blockers = new HandoffBlocker[0] },
                new { Bind = ReleaseFacts.Bind(HandoffStatus.StaleAuthority, null, HandoffOwedReason.None), Status = LiveHandoffStatus.StaleAuthority, Blockers = new HandoffBlocker[0] },
                new { Bind = ReleaseFacts.Bind(HandoffStatus.Refused, null, HandoffOwedReason.None), Status = LiveHandoffStatus.Refused, Blockers = new HandoffBlocker[0] },
                new { Bind = ReleaseFacts.Bind(HandoffStatus.Unavailable, null, HandoffOwedReason.None), Status = LiveHandoffStatus.Unavailable, Blockers = new HandoffBlocker[0] },
                new { Bind = ReleaseFacts.Bind(HandoffStatus.Expired, null, HandoffOwedReason.None), Status = LiveHandoffStatus.Expired, Blockers = new HandoffBlocker[0] },
                new { Bind = ReleaseFacts.Bind(HandoffStatus.Cancelled, null, HandoffOwedReason.None), Status = LiveHandoffStatus.Cancelled, Blockers = new HandoffBlocker[0] },
            };
            foreach (var row in rows)
            {
                _finalization.Answer = row.Bind;
                LiveHandoffAnswer answer = Subject().OfferLiveHandoff(Offer(false), CancellationToken.None);
                Assert.True(row.Status == answer.Status, row.Bind.Status + " answered " + answer.Status);
                Assert.True(row.Blockers.SequenceEqual(answer.Blockers), row.Bind.Status + ": " + string.Join(",", answer.Blockers));
                Assert.True(row.Status == LiveHandoffStatus.HandoffBound ? answer.Handoff == existing : answer.Handoff == null, row.Bind.Status + " handoff");
            }
        }

        // [Constraint] a record that is not one settled Found revision never binds: Absent (a live grant's record is
        //   expected), Changing and Unavailable answer Unavailable, Refused, Expired and Cancelled their own status.
        [Fact]
        public void OfferLiveHandoff_NeverBinds_WithoutASettledFoundRevision()
        {
            var rows = new[]
            {
                new { Read = ReleaseFacts.Read(ReadExecutionStatus.ExecutionAbsent, ReadUnavailableReason.None), Status = LiveHandoffStatus.Unavailable },
                new { Read = ReleaseFacts.Read(ReadExecutionStatus.Changing, ReadUnavailableReason.None), Status = LiveHandoffStatus.Unavailable },
                new { Read = ReleaseFacts.Read(ReadExecutionStatus.Unavailable, ReadUnavailableReason.Storage), Status = LiveHandoffStatus.Unavailable },
                new { Read = ReleaseFacts.Read(ReadExecutionStatus.Refused, ReadUnavailableReason.None), Status = LiveHandoffStatus.Refused },
                new { Read = ReleaseFacts.Read(ReadExecutionStatus.Expired, ReadUnavailableReason.None), Status = LiveHandoffStatus.Expired },
                new { Read = ReleaseFacts.Read(ReadExecutionStatus.Cancelled, ReadUnavailableReason.None), Status = LiveHandoffStatus.Cancelled },
            };
            foreach (var row in rows)
            {
                _history.Answer = row.Read;
                LiveHandoffAnswer answer = Subject().OfferLiveHandoff(Offer(true), CancellationToken.None);
                Assert.True(row.Status == answer.Status && answer.Handoff == null, row.Read.Status + " answered " + answer.Status);
            }
            Assert.Empty(_finalization.Requests);
        }

        // [Constraint] Settled(Discharged) needs every fact and the end of the tenure of the epoch that bound the
        //   handoff: ReadTenure is asked about the handoff's BoundEpoch (here recovery epoch 9, not live epoch 5), so
        //   Held for epoch 9 blocks and Held for the live epoch does not; a named expected terminal must match.
        [Fact]
        public void ReadSettlement_SettlesDischarged_OnlyWhenTheBindingEpochsTenureHasEnded()
        {
            _authority.Answer(BoundEpoch, TenureStanding.Ended);
            _authority.Answer(ReleaseFacts.LiveEpoch, TenureStanding.Held);
            foreach (string expected in new[] { ReleaseFacts.TerminalId, "" })
            {
                SettlementAnswer answer = Subject().ReadSettlement(Settle(expected, ReleaseFacts.Host()), CancellationToken.None);
                Assert.True(answer.Status == SettlementStatus.Settled && answer.Basis == SettlementBasis.Discharged && answer.Blockers.IsEmpty, "expected '" + expected + "': " + answer.Status);
            }
            Assert.True(_history.Requests.All(Unpinned));
            Assert.True(_evidence.Requests.All(r => r.Expected == null && SameCut(r.Cut) && r.Binding.ExecutionId == "execution-1"));
            Assert.True(_authority.Requests.All(r => r.Epoch == BoundEpoch && SameCut(r.Cut)), "tenure asked about " + string.Join(",", _authority.Requests.Select(r => r.Epoch)));
            Assert.Empty(_observation.Requests);

            _authority.Answer(BoundEpoch, TenureStanding.Held);
            SettlementAnswer held = Subject().ReadSettlement(Settle(ReleaseFacts.TerminalId, null), CancellationToken.None);
            Assert.Equal(SettlementStatus.Owed, held.Status);
            Assert.Equal(new[] { SettlementBlocker.BindingTenureActive }, held.Blockers.ToArray());
        }

        // [Constraint] each missing settlement fact is its own blocker: no terminal or a different expected terminal
        //   stops before the inventory is read; an open recording or unobserved cleanup is reported with the rest; a
        //   handoff missing, bound for another terminal or with no inventory is HandoffNotBound and asks no tenure.
        [Fact]
        public void ReadSettlement_ReportsEachMissingFact_AndNeverSettlesWithOne()
        {
            _authority.Answer(BoundEpoch, TenureStanding.Ended);
            TerminalSnapshot terminal = ReleaseFacts.Terminal(ReleaseFacts.TerminalId);
            LifecycleFact observed = ReleaseFacts.Cleanup(ObservedEffect.Observed, 9);
            EvidenceAnswer bound = ReleaseFacts.Inventory(ReleaseFacts.ZeroVideoHandoff(ReleaseFacts.TerminalId, BoundEpoch));
            var rows = new[]
            {
                new { Name = "no terminal", Snapshot = ReleaseFacts.Summary(ReleaseFacts.Activation(), null, ReleaseFacts.Closure(), observed), Expected = "", Inventory = bound, Blockers = new[] { SettlementBlocker.TerminalNotDurable }, Reads = 0 },
                new { Name = "other terminal", Snapshot = ReleaseFacts.Releasable(), Expected = "terminal-2", Inventory = bound, Blockers = new[] { SettlementBlocker.TerminalMismatch }, Reads = 0 },
                new { Name = "recording open", Snapshot = ReleaseFacts.Summary(ReleaseFacts.Activation(), terminal, null, observed), Expected = "", Inventory = bound, Blockers = new[] { SettlementBlocker.WritersNotRetired }, Reads = 1 },
                new { Name = "cleanup failed", Snapshot = ReleaseFacts.Summary(ReleaseFacts.Activation(), terminal, ReleaseFacts.Closure(), ReleaseFacts.Cleanup(ObservedEffect.Failed, 9)), Expected = "", Inventory = bound, Blockers = new[] { SettlementBlocker.CleanupNotObserved }, Reads = 1 },
                new { Name = "no handoff", Snapshot = ReleaseFacts.Releasable(), Expected = "", Inventory = ReleaseFacts.Inventory((Handoff)null), Blockers = new[] { SettlementBlocker.HandoffNotBound }, Reads = 1 },
                new { Name = "handoff for another terminal", Snapshot = ReleaseFacts.Releasable(), Expected = "", Inventory = ReleaseFacts.Inventory(ReleaseFacts.ZeroVideoHandoff("terminal-2", BoundEpoch)), Blockers = new[] { SettlementBlocker.HandoffNotBound }, Reads = 1 },
                new { Name = "no inventory", Snapshot = ReleaseFacts.Releasable(), Expected = "", Inventory = ReleaseFacts.Inventory(EvidenceReadStatus.Absent), Blockers = new[] { SettlementBlocker.HandoffNotBound }, Reads = 1 },
                new { Name = "open and unbound", Snapshot = ReleaseFacts.Summary(ReleaseFacts.Activation(), terminal, null), Expected = "", Inventory = ReleaseFacts.Inventory((Handoff)null), Blockers = new[] { SettlementBlocker.WritersNotRetired, SettlementBlocker.CleanupNotObserved, SettlementBlocker.HandoffNotBound }, Reads = 1 },
            };
            foreach (var row in rows)
            {
                var evidence = new ScriptedEvidenceRead(row.Inventory);
                var authority = new ScriptedAuthorityRead(TenureStanding.Ended);
                SettlementAnswer answer = Create(new ScriptedExecutionRead(ReleaseFacts.Found(row.Snapshot)), authority, _finalization, evidence, _observation).ReadSettlement(Settle(row.Expected, ReleaseFacts.Host()), CancellationToken.None);
                Assert.True(answer.Status == SettlementStatus.Owed && answer.Basis == SettlementBasis.None, row.Name + ": " + answer.Status);
                Assert.True(row.Blockers.SequenceEqual(answer.Blockers), row.Name + ": " + string.Join(",", answer.Blockers));
                Assert.True(evidence.Requests.Count == row.Reads, row.Name + " read the inventory " + evidence.Requests.Count + " times");
                bool tenureAsked = row.Blockers.All(b => b != SettlementBlocker.HandoffNotBound && b != SettlementBlocker.TerminalNotDurable && b != SettlementBlocker.TerminalMismatch);
                Assert.True(authority.Requests.Count == (tenureAsked ? 1 : 0), row.Name + " asked the tenure " + authority.Requests.Count + " times");
            }
            Assert.Empty(_observation.Requests);
        }

        // [Constraint] an unread fact never settles: a history, inventory or tenure read that is Changing, Unavailable
        //   or Refused answers Unavailable, also when the named host has exited (a failed history read is not an absent
        //   activation, so the host is never asked); a lapse or cancellation at any read answers Expired or Cancelled.
        [Fact]
        public void ReadSettlement_IsUnavailableOrEnded_WhenAnyFactIsUnread()
        {
            var history = new[]
            {
                new { Read = ReleaseFacts.Read(ReadExecutionStatus.Changing, ReadUnavailableReason.None), Status = SettlementStatus.Unavailable },
                new { Read = ReleaseFacts.Read(ReadExecutionStatus.Unavailable, ReadUnavailableReason.Storage), Status = SettlementStatus.Unavailable },
                new { Read = ReleaseFacts.Read(ReadExecutionStatus.Refused, ReadUnavailableReason.None), Status = SettlementStatus.Unavailable },
                new { Read = ReleaseFacts.Read(ReadExecutionStatus.Expired, ReadUnavailableReason.None), Status = SettlementStatus.Expired },
                new { Read = ReleaseFacts.Read(ReadExecutionStatus.Cancelled, ReadUnavailableReason.None), Status = SettlementStatus.Cancelled },
            };
            var exited = new ScriptedHostObservation(ReleaseFacts.Observed(ReleaseFacts.Host(), ProcessState.Exited));
            foreach (var row in history)
            {
                SettlementAnswer answer = Create(new ScriptedExecutionRead(row.Read), _authority, _finalization, _evidence, exited).ReadSettlement(Settle("", ReleaseFacts.Host()), CancellationToken.None);
                Assert.True(row.Status == answer.Status && answer.Basis == SettlementBasis.None, "history " + row.Read.Status + " with the host exited answered " + answer.Status);
            }
            Assert.Empty(exited.Requests);
            var inventory = new[]
            {
                new { Read = EvidenceReadStatus.Changing, Status = SettlementStatus.Unavailable },
                new { Read = EvidenceReadStatus.Unavailable, Status = SettlementStatus.Unavailable },
                new { Read = EvidenceReadStatus.Refused, Status = SettlementStatus.Unavailable },
                new { Read = EvidenceReadStatus.Expired, Status = SettlementStatus.Expired },
                new { Read = EvidenceReadStatus.Cancelled, Status = SettlementStatus.Cancelled },
            };
            foreach (var row in inventory)
            {
                SettlementAnswer answer = Create(_history, _authority, _finalization, new ScriptedEvidenceRead(ReleaseFacts.Inventory(row.Read)), _observation).ReadSettlement(Settle("", ReleaseFacts.Host()), CancellationToken.None);
                Assert.True(row.Status == answer.Status && answer.Basis == SettlementBasis.None, "inventory " + row.Read + " answered " + answer.Status);
            }
            var tenure = new[]
            {
                new { Read = TenureStanding.Unavailable, Status = SettlementStatus.Unavailable },
                new { Read = TenureStanding.Expired, Status = SettlementStatus.Expired },
                new { Read = TenureStanding.Cancelled, Status = SettlementStatus.Cancelled },
            };
            foreach (var row in tenure)
            {
                SettlementAnswer answer = Create(_history, new ScriptedAuthorityRead(row.Read), _finalization, _evidence, _observation).ReadSettlement(Settle("", ReleaseFacts.Host()), CancellationToken.None);
                Assert.True(row.Status == answer.Status && answer.Basis == SettlementBasis.None, "tenure " + row.Read + " answered " + answer.Status);
            }
            Assert.Empty(_observation.Requests);
        }

        // [Constraint] the unit holds no clock, so forwarding is its whole lapse contract: every neighbour call of both
        //   operations (history, BindHandoff, inventory, tenure and host observation) receives the caller's own token
        //   and the request's cut unchanged.
        [Fact]
        public void BothOperations_ForwardTheCallersTokenAndCut_ToEveryNeighbour()
        {
            using (var source = new CancellationTokenSource())
            {
                CancellationToken token = source.Token;
                _authority.Answer(BoundEpoch, TenureStanding.Ended);
                Assert.Equal(LiveHandoffStatus.HandoffBound, Subject().OfferLiveHandoff(Offer(true), token).Status);
                Assert.Equal(SettlementStatus.Settled, Subject().ReadSettlement(Settle(ReleaseFacts.TerminalId, ReleaseFacts.Host()), token).Status);
                var absent = new ScriptedExecutionRead(ReleaseFacts.Read(ReadExecutionStatus.ExecutionAbsent, ReadUnavailableReason.None));
                var exited = new ScriptedHostObservation(ReleaseFacts.Observed(ReleaseFacts.Host(), ProcessState.Exited));
                Assert.Equal(SettlementStatus.Settled, Create(absent, _authority, _finalization, _evidence, exited).ReadSettlement(Settle("", ReleaseFacts.Host()), token).Status);

                Assert.True(_history.Tokens.Count == 2 && _history.Tokens.All(t => t == token) && _history.Requests.All(r => SameCut(r.Cut)), "history");
                Assert.True(_finalization.Tokens.Count == 1 && _finalization.Tokens[0] == token && SameCut(_finalization.Requests[0].Cut), "BindHandoff");
                Assert.True(_evidence.Tokens.Count == 1 && _evidence.Tokens[0] == token && SameCut(_evidence.Requests[0].Cut), "inventory");
                Assert.True(_authority.Tokens.Count == 1 && _authority.Tokens[0] == token && SameCut(_authority.Requests[0].Cut), "tenure");
                Assert.True(absent.Tokens.Count == 2 && absent.Tokens.All(t => t == token) && absent.Requests.All(r => SameCut(r.Cut)), "history before and after the host");
                Assert.True(exited.Tokens.Count == 1 && exited.Tokens[0] == token && SameCut(exited.Requests[0].Cut), "host observation");
            }
        }

        // [Constraint] NeverActivated is decided by a history read made after the exact host was observed exited: when
        //   the first read is absent but the host activated before exiting, the later read finds the activation and the
        //   ordinary activated judgment applies (never NeverActivated); a later read still absent settles
        //   NeverActivated; a later read that fails or lapses keeps its answer. The later read is unpinned and carries
        //   the same token and cut. A reported terminal with no activation found is Unavailable; the host is not asked.
        [Fact]
        public void ReadSettlement_DecidesNeverActivated_FromAHistoryReadMadeAfterTheHostExited()
        {
            ProcessRef host = ReleaseFacts.Host();
            ReadExecutionResult absent = ReleaseFacts.Read(ReadExecutionStatus.ExecutionAbsent, ReadUnavailableReason.None);
            ReadExecutionResult activatedNoTerminal = ReleaseFacts.Found(ReleaseFacts.Summary(ReleaseFacts.Activation(), null, null));
            _authority.Answer(BoundEpoch, TenureStanding.Ended);
            var rows = new[]
            {
                new { Name = "activated, then exited", Later = activatedNoTerminal, Status = SettlementStatus.Owed, Basis = SettlementBasis.None, Blockers = new[] { SettlementBlocker.TerminalNotDurable, SettlementBlocker.WritersNotRetired, SettlementBlocker.CleanupNotObserved } },
                new { Name = "activated and discharged", Later = ReleaseFacts.Found(ReleaseFacts.Releasable()), Status = SettlementStatus.Settled, Basis = SettlementBasis.Discharged, Blockers = new SettlementBlocker[0] },
                new { Name = "still absent", Later = absent, Status = SettlementStatus.Settled, Basis = SettlementBasis.NeverActivated, Blockers = new SettlementBlocker[0] },
                new { Name = "still no activation", Later = ReleaseFacts.Found(ReleaseFacts.Summary(null, null, null)), Status = SettlementStatus.Settled, Basis = SettlementBasis.NeverActivated, Blockers = new SettlementBlocker[0] },
                new { Name = "later read changing", Later = ReleaseFacts.Read(ReadExecutionStatus.Changing, ReadUnavailableReason.None), Status = SettlementStatus.Unavailable, Basis = SettlementBasis.None, Blockers = new SettlementBlocker[0] },
                new { Name = "later read lapsed", Later = ReleaseFacts.Read(ReadExecutionStatus.Expired, ReadUnavailableReason.None), Status = SettlementStatus.Expired, Basis = SettlementBasis.None, Blockers = new SettlementBlocker[0] },
                new { Name = "later read unavailable", Later = ReleaseFacts.Read(ReadExecutionStatus.Unavailable, ReadUnavailableReason.Storage), Status = SettlementStatus.Unavailable, Basis = SettlementBasis.None, Blockers = new SettlementBlocker[0] },
                new { Name = "later read refused", Later = ReleaseFacts.Read(ReadExecutionStatus.Refused, ReadUnavailableReason.None), Status = SettlementStatus.Unavailable, Basis = SettlementBasis.None, Blockers = new SettlementBlocker[0] },
                new { Name = "later read cancelled", Later = ReleaseFacts.Read(ReadExecutionStatus.Cancelled, ReadUnavailableReason.None), Status = SettlementStatus.Cancelled, Basis = SettlementBasis.None, Blockers = new SettlementBlocker[0] },
                new { Name = "later read inconsistent", Later = ReleaseFacts.Found(ReleaseFacts.Summary(null, ReleaseFacts.Terminal(ReleaseFacts.TerminalId), null)), Status = SettlementStatus.Unavailable, Basis = SettlementBasis.None, Blockers = new SettlementBlocker[0] },
                new { Name = "later read closure only", Later = ReleaseFacts.Found(NoActivation(false, true, false)), Status = SettlementStatus.Unavailable, Basis = SettlementBasis.None, Blockers = new SettlementBlocker[0] },
                new { Name = "later read command only", Later = ReleaseFacts.Found(NoActivation(false, false, true)), Status = SettlementStatus.Unavailable, Basis = SettlementBasis.None, Blockers = new SettlementBlocker[0] },
                new { Name = "later read event only", Later = ReleaseFacts.Found(NoActivation(true, false, false)), Status = SettlementStatus.Unavailable, Basis = SettlementBasis.None, Blockers = new SettlementBlocker[0] },
            };
            using (var source = new CancellationTokenSource())
            {
                foreach (var row in rows)
                {
                    var history = new ScriptedExecutionRead(absent);
                    history.Then(row.Later);
                    var observation = new ScriptedHostObservation(ReleaseFacts.Observed(host, ProcessState.Exited));
                    int readsBeforeObservation = -1;
                    observation.Observing = () => readsBeforeObservation = history.Requests.Count;
                    SettlementAnswer answer = Create(history, _authority, _finalization, _evidence, observation).ReadSettlement(Settle("", host), source.Token);

                    Assert.True(row.Status == answer.Status && row.Basis == answer.Basis, row.Name + ": " + answer.Status + "/" + answer.Basis);
                    Assert.True(row.Blockers.SequenceEqual(answer.Blockers), row.Name + ": " + string.Join(",", answer.Blockers));
                    Assert.True(readsBeforeObservation == 1 && history.Requests.Count == 2, row.Name + ": " + readsBeforeObservation + " read(s) before the observation, " + history.Requests.Count + " in all");
                    Assert.True(Unpinned(history.Requests[1]) && history.Tokens[1] == source.Token, row.Name + ": the later read was pinned or lost the token or cut");
                }
            }

            foreach (ReadExecutionResult missing in new[] { absent, ReleaseFacts.Found(ReleaseFacts.Summary(null, null, null)) })
            {
                var history = new ScriptedExecutionRead(missing);
                var exited = new ScriptedHostObservation(ReleaseFacts.Observed(host, ProcessState.Exited));
                SettlementAnswer reported = Create(history, _authority, _finalization, _evidence, exited).ReadSettlement(Settle(ReleaseFacts.TerminalId, host), CancellationToken.None);
                Assert.True(reported.Status == SettlementStatus.Unavailable && reported.Basis == SettlementBasis.None, missing.Status + " with a reported terminal: " + reported.Status + "/" + reported.Basis);
                Assert.Empty(exited.Requests);
                Assert.Single(history.Requests);
            }
        }

        // [Constraint] an exact host observed NotPresent reaches the same required second history read, with the same
        //   properties as the exited course: that read decides, so a still-absent activation settles NeverActivated
        //   while an activation found there is judged ordinarily and never from the earlier absence. Nonpresence
        //   supplies no exit code, occurrence or cause to the decision.
        [Fact]
        public void ReadSettlement_DecidesNeverActivated_FromTheSameSecondRead_WhenTheExactHostIsNotPresent()
        {
            ProcessRef host = ReleaseFacts.Host();
            ReadExecutionResult absent = ReleaseFacts.Read(ReadExecutionStatus.ExecutionAbsent, ReadUnavailableReason.None);
            _authority.Answer(BoundEpoch, TenureStanding.Ended);
            var rows = new[]
            {
                new { Name = "still absent", Later = absent, Status = SettlementStatus.Settled, Basis = SettlementBasis.NeverActivated, Blockers = new SettlementBlocker[0] },
                new { Name = "activated, then not present", Later = ReleaseFacts.Found(ReleaseFacts.Summary(ReleaseFacts.Activation(), null, null)), Status = SettlementStatus.Owed, Basis = SettlementBasis.None, Blockers = new[] { SettlementBlocker.TerminalNotDurable, SettlementBlocker.WritersNotRetired, SettlementBlocker.CleanupNotObserved } },
                new { Name = "activated and discharged", Later = ReleaseFacts.Found(ReleaseFacts.Releasable()), Status = SettlementStatus.Settled, Basis = SettlementBasis.Discharged, Blockers = new SettlementBlocker[0] },
            };
            using (var source = new CancellationTokenSource())
            {
                foreach (var row in rows)
                {
                    var history = new ScriptedExecutionRead(absent);
                    history.Then(row.Later);
                    var observation = new ScriptedHostObservation(ReleaseFacts.Observed(host, ProcessState.NotPresent));
                    int readsBeforeObservation = -1;
                    observation.Observing = () => readsBeforeObservation = history.Requests.Count;
                    SettlementAnswer answer = Create(history, _authority, _finalization, _evidence, observation).ReadSettlement(Settle("", host), source.Token);

                    Assert.True(row.Status == answer.Status && row.Basis == answer.Basis, row.Name + ": " + answer.Status + "/" + answer.Basis);
                    Assert.True(row.Blockers.SequenceEqual(answer.Blockers), row.Name + ": " + string.Join(",", answer.Blockers));
                    Assert.True(readsBeforeObservation == 1 && history.Requests.Count == 2, row.Name + ": " + readsBeforeObservation + " read(s) before the observation, " + history.Requests.Count + " in all");
                    Assert.True(Unpinned(history.Requests[1]) && history.Tokens[1] == source.Token, row.Name + ": the later read was pinned or lost the token or cut");
                    ProcessRef asked = Assert.Single(Assert.Single(observation.Requests).Processes);
                    Assert.True(asked.Pid == host.Pid && asked.StartTime == host.StartTime, row.Name + ": observed another process");
                }
            }
        }

        // [Constraint] an acknowledged activation is expected: missing history or activation is Unavailable and the
        //   host is never asked, while a present acknowledged record settles through its own facts (Discharged, or Owed
        //   with its blockers). A first read with no activation that holds other facts is inconsistent: Unavailable.
        [Fact]
        public void ReadSettlement_TreatsAnAcknowledgedActivationAsExpected_WithoutReplacingItsFacts()
        {
            ProcessRef host = ReleaseFacts.Host();
            _authority.Answer(BoundEpoch, TenureStanding.Ended);
            ReadExecutionResult inconsistent = ReleaseFacts.Found(ReleaseFacts.Summary(null, ReleaseFacts.Terminal(ReleaseFacts.TerminalId), null));
            var rows = new[]
            {
                new { Name = "acknowledged, history absent", Acknowledged = true, Read = ReleaseFacts.Read(ReadExecutionStatus.ExecutionAbsent, ReadUnavailableReason.None), Status = SettlementStatus.Unavailable, Basis = SettlementBasis.None, Blockers = new SettlementBlocker[0] },
                new { Name = "acknowledged, no activation", Acknowledged = true, Read = ReleaseFacts.Found(ReleaseFacts.Summary(null, null, null)), Status = SettlementStatus.Unavailable, Basis = SettlementBasis.None, Blockers = new SettlementBlocker[0] },
                new { Name = "acknowledged and discharged", Acknowledged = true, Read = ReleaseFacts.Found(ReleaseFacts.Releasable()), Status = SettlementStatus.Settled, Basis = SettlementBasis.Discharged, Blockers = new SettlementBlocker[0] },
                new { Name = "acknowledged, terminal pending", Acknowledged = true, Read = ReleaseFacts.Found(ReleaseFacts.Summary(ReleaseFacts.Activation(), null, null)), Status = SettlementStatus.Owed, Basis = SettlementBasis.None, Blockers = new[] { SettlementBlocker.TerminalNotDurable, SettlementBlocker.WritersNotRetired, SettlementBlocker.CleanupNotObserved } },
                new { Name = "unknown, inconsistent record", Acknowledged = false, Read = inconsistent, Status = SettlementStatus.Unavailable, Basis = SettlementBasis.None, Blockers = new SettlementBlocker[0] },
                new { Name = "unknown, closure only", Acknowledged = false, Read = ReleaseFacts.Found(NoActivation(false, true, false)), Status = SettlementStatus.Unavailable, Basis = SettlementBasis.None, Blockers = new SettlementBlocker[0] },
                new { Name = "unknown, command only", Acknowledged = false, Read = ReleaseFacts.Found(NoActivation(false, false, true)), Status = SettlementStatus.Unavailable, Basis = SettlementBasis.None, Blockers = new SettlementBlocker[0] },
                new { Name = "unknown, event only", Acknowledged = false, Read = ReleaseFacts.Found(NoActivation(true, false, false)), Status = SettlementStatus.Unavailable, Basis = SettlementBasis.None, Blockers = new SettlementBlocker[0] },
            };
            foreach (var row in rows)
            {
                var history = new ScriptedExecutionRead(row.Read);
                var exited = new ScriptedHostObservation(ReleaseFacts.Observed(host, ProcessState.Exited));
                SettlementAnswer answer = Create(history, _authority, _finalization, _evidence, exited).ReadSettlement(Settle("", row.Acknowledged, host), CancellationToken.None);
                Assert.True(row.Status == answer.Status && row.Basis == answer.Basis, row.Name + ": " + answer.Status + "/" + answer.Basis);
                Assert.True(row.Blockers.SequenceEqual(answer.Blockers), row.Name + ": " + string.Join(",", answer.Blockers));
                Assert.True(exited.Requests.Count == 0 && history.Requests.Count == 1, row.Name + ": asked the host " + exited.Requests.Count + " times, read " + history.Requests.Count + " times");
            }
        }

        // [Constraint] a definitively absent activation (Absent, or Found without one) settles NeverActivated only when
        //   the exact original host (PID and start time) is established unable to write further, by being observed
        //   Exited or NotPresent; Alive, Unknown, an unreadable reading, a standing naming a reused PID with another
        //   start time (whatever its state), or no named host stays Owed(OriginalHostMayStillWrite).
        [Fact]
        public void ReadSettlement_SettlesNeverActivated_OnlyWhenTheExactOriginalHostCannotWriteFurther()
        {
            ProcessRef host = ReleaseFacts.Host();
            ProcessRef reused = new ProcessRef(host.Pid, host.StartTime.AddSeconds(30), host.Scope);
            var absent = new[] { ReleaseFacts.Read(ReadExecutionStatus.ExecutionAbsent, ReadUnavailableReason.None), ReleaseFacts.Found(ReleaseFacts.Summary(null, null, null)) };
            var rows = new[]
            {
                new { Name = "exited", Observed = ReleaseFacts.Observed(host, ProcessState.Exited), Status = SettlementStatus.Settled },
                new { Name = "not present", Observed = ReleaseFacts.Observed(host, ProcessState.NotPresent), Status = SettlementStatus.Settled },
                new { Name = "alive", Observed = ReleaseFacts.Observed(host, ProcessState.Alive), Status = SettlementStatus.Owed },
                new { Name = "unknown", Observed = ReleaseFacts.Observed(host, ProcessState.Unknown), Status = SettlementStatus.Owed },
                new { Name = "reused pid exited", Observed = ReleaseFacts.Observed(reused, ProcessState.Exited), Status = SettlementStatus.Owed },
                new { Name = "reused pid not present", Observed = ReleaseFacts.Observed(reused, ProcessState.NotPresent), Status = SettlementStatus.Owed },
                new { Name = "unreadable", Observed = ReleaseFacts.Observed(ReadingStatus.Unavailable), Status = SettlementStatus.Owed },
                new { Name = "lapsed", Observed = ReleaseFacts.Observed(ReadingStatus.Expired), Status = SettlementStatus.Expired },
            };
            foreach (ReadExecutionResult read in absent)
            {
                foreach (var row in rows)
                {
                    var observation = new ScriptedHostObservation(row.Observed);
                    SettlementAnswer answer = Create(new ScriptedExecutionRead(read), _authority, _finalization, _evidence, observation).ReadSettlement(Settle("", host), CancellationToken.None);
                    string at = read.Status + "/" + row.Name;
                    Assert.True(row.Status == answer.Status, at + ": " + answer.Status);
                    Assert.True(answer.Basis == (row.Status == SettlementStatus.Settled ? SettlementBasis.NeverActivated : SettlementBasis.None), at + " basis " + answer.Basis);
                    bool owed = row.Status == SettlementStatus.Owed;
                    Assert.True(owed ? answer.Blockers.SequenceEqual(new[] { SettlementBlocker.OriginalHostMayStillWrite }) : answer.Blockers.IsEmpty, at + ": " + string.Join(",", answer.Blockers));
                    ProcessRef asked = Assert.Single(Assert.Single(observation.Requests).Processes);
                    Assert.True(asked.Pid == host.Pid && asked.StartTime == host.StartTime, at + " observed another process");
                }
                var none = new ScriptedHostObservation(ReleaseFacts.Observed(host, ProcessState.Exited));
                SettlementAnswer unnamed = Create(new ScriptedExecutionRead(read), _authority, _finalization, _evidence, none).ReadSettlement(Settle("", null), CancellationToken.None);
                Assert.True(unnamed.Status == SettlementStatus.Owed && unnamed.Blockers.SequenceEqual(new[] { SettlementBlocker.OriginalHostMayStillWrite }), read.Status + " with no host: " + unnamed.Status);
                Assert.Empty(none.Requests);
            }
            Assert.Empty(_evidence.Requests);
            Assert.Empty(_authority.Requests);
        }
    }
}
