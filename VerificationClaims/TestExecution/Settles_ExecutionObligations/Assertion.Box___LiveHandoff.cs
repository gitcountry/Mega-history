// ◆ Box cases for LiveHandoff through ExecutionObligationsBox.Create over consumer-local neighbours: the handoff the
//   live host binds is what the runner gate later reads, settlement waits for the binding tenure but never for the
//   off-path seal or publication, and a never-activated execution settles only from history read after its host exited.
using System.Linq;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecution.Settles_ExecutionObligations;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Xunit;

namespace Mega.Tests.TestExecution.Settles_ExecutionObligations
{
    public sealed class LiveHandoffBoxTest
    {
        private static MonotonicCut Cut(SettlesExecutionObligationsSetup setup) { return new MonotonicCut(setup.Clock.GetTimestamp(), System.TimeSpan.FromSeconds(10)); }

        // [Constraint] a released zero-video execution binds its handoff under the live epoch (no frozen job; Seal and
        //   Publish owed). The runner gate reads that same handoff: Owed(BindingTenureActive) while the live grant is
        //   held, Settled(Discharged) once the live host released it, with the seal and publication still owed: the
        //   next test may start while accepted evidence is pending. Nothing in this course acquires, seals or
        //   publishes.
        [Fact]
        public void OfferLiveHandoff_BindsAZeroVideoHandoff_ThatTheRunnerGateSettlesOnceTheLiveTenureEnds()
        {
            using (var setup = new SettlesExecutionObligationsSetup())
            {
                WriterGrant live = setup.World.ReleasedLive("execution-1");
                ExecutionObligationsOffer box = setup.Compose();

                LiveHandoffAnswer bound = box.Handoff.OfferLiveHandoff(new LiveHandoffRequest(live, true, Cut(setup)), CancellationToken.None);
                Assert.Equal(LiveHandoffStatus.HandoffBound, bound.Status);
                Assert.Empty(bound.Blockers);
                Assert.Equal(0, bound.Handoff.FrozenJobCount);
                Assert.Equal("terminal-execution-1", bound.Handoff.TerminalIdentity);
                Assert.Equal(ObligationsWorld.LiveEpoch, bound.Handoff.BoundEpoch);
                Assert.Equal(new[] { "ReadExecution execution-1", "BindHandoff execution-1 epoch 5" }, setup.World.Journal);

                var settle = new SettlementRequest(live.Binding, "terminal-execution-1", true, ObligationsWorld.Host(), Cut(setup));
                setup.World.ClearJournal();
                SettlementAnswer held = box.Handoff.ReadSettlement(settle, CancellationToken.None);
                Assert.Equal(SettlementStatus.Owed, held.Status);
                Assert.Equal(new[] { SettlementBlocker.BindingTenureActive }, held.Blockers.ToArray());
                Assert.Equal(new[] { "ReadExecution execution-1", "ReadEvidence execution-1", "ReadTenure execution-1 epoch 5" }, setup.World.Journal);

                Assert.Equal(AuthorityReleaseStatus.Released, setup.Writer.Release(new ReleaseRequest(live, Cut(setup)), CancellationToken.None).Status);
                SettlementAnswer settled = box.Handoff.ReadSettlement(settle, CancellationToken.None);
                Assert.True(settled.Status == SettlementStatus.Settled && settled.Basis == SettlementBasis.Discharged, settled.Status + "/" + settled.Basis + ": " + string.Join(",", settled.Blockers));

                ExecutionObligationsOptions profile = SettlesExecutionObligationsSetup.Options(setup.DispatchDirectory, setup.Clock);
                EvidenceAnswer read = setup.Inventory.ReadEvidence(new ReadEvidenceRequest(live.Binding, null, EvidenceReadSelection.ForSummary(), 0,
                    profile.InventoryPageBudget, profile.InventoryWorkBudget, null, Cut(setup)), CancellationToken.None);
                Assert.Equal(EvidenceReadStatus.Ready, read.Status);
                EvidenceSummary inventory = read.Page.Summary;
                Assert.Same(bound.Handoff, inventory.Handoff);
                Assert.Null(inventory.SealedManifestDigest);
                Assert.Null(setup.World.Find(live.Binding).Published);
                Assert.DoesNotContain(setup.World.Journal, e => e.StartsWith("Acquire") || e.StartsWith("Seal") || e.StartsWith("Publish"));
            }
        }

        // [Constraint] what the live path cannot establish is never bound, and the runner gate then never settles: an
        //   unobserved Cleanup is reported by the box itself before any binding; a producer still registered is the
        //   inventory's Owed(ProducersNotRetired), carried through. Either way no handoff exists, so ReadSettlement
        //   answers Owed with HandoffNotBound among its blockers even after the live tenure ended.
        [Fact]
        public void OfferLiveHandoff_BindsNothing_AndTheRunnerGateStaysOwed_WhenAReleaseFactIsMissing()
        {
            using (var setup = new SettlesExecutionObligationsSetup())
            {
                WriterGrant unobserved = setup.World.ReleasedLive("execution-1", ObservedEffect.Unknown);
                WriterGrant producing = setup.World.ReleasedLive("execution-2");
                setup.World.Find(producing.Binding).Registered.Add(new ProducerRef("execution-2", "capture-2", Mega.TestExecutionEvidence.Resolves_EvidenceSettings.EvidenceSourceKind.BrowserFrames, 1));
                ExecutionObligationsOffer box = setup.Compose();

                LiveHandoffAnswer cleanup = box.Handoff.OfferLiveHandoff(new LiveHandoffRequest(unobserved, true, Cut(setup)), CancellationToken.None);
                Assert.Equal(LiveHandoffStatus.Owed, cleanup.Status);
                Assert.Equal(new[] { HandoffBlocker.CleanupNotObserved }, cleanup.Blockers.ToArray());
                Assert.DoesNotContain(setup.World.Journal, e => e.StartsWith("BindHandoff"));

                LiveHandoffAnswer producers = box.Handoff.OfferLiveHandoff(new LiveHandoffRequest(producing, true, Cut(setup)), CancellationToken.None);
                Assert.Equal(LiveHandoffStatus.Owed, producers.Status);
                Assert.Equal(new[] { HandoffBlocker.ProducersNotRetired }, producers.Blockers.ToArray());
                Assert.Null(producers.Handoff);

                Assert.Equal(AuthorityReleaseStatus.Released, setup.Writer.Release(new ReleaseRequest(unobserved, Cut(setup)), CancellationToken.None).Status);
                Assert.Equal(AuthorityReleaseStatus.Released, setup.Writer.Release(new ReleaseRequest(producing, Cut(setup)), CancellationToken.None).Status);
                SettlementAnswer first = box.Handoff.ReadSettlement(new SettlementRequest(unobserved.Binding, "terminal-execution-1", true, ObligationsWorld.Host(), Cut(setup)), CancellationToken.None);
                Assert.Equal(SettlementStatus.Owed, first.Status);
                Assert.Equal(new[] { SettlementBlocker.CleanupNotObserved, SettlementBlocker.HandoffNotBound }, first.Blockers.ToArray());
                SettlementAnswer second = box.Handoff.ReadSettlement(new SettlementRequest(producing.Binding, "terminal-execution-2", true, ObligationsWorld.Host(), Cut(setup)), CancellationToken.None);
                Assert.Equal(SettlementStatus.Owed, second.Status);
                Assert.Equal(new[] { SettlementBlocker.HandoffNotBound }, second.Blockers.ToArray());
            }
        }

        // [Constraint] an execution with no record and no expected activation: while its exact host is Alive it is
        //   Owed(OriginalHostMayStillWrite) after one history read; an acknowledged activation that is missing is
        //   Unavailable without observing the host. Once the host is observed Exited, the history read made after that
        //   observation decides: an activation the host wrote just before it was observed is found and judged (Owed:
        //   no terminal, recording open, no Cleanup), never settled from the earlier absence; a record still absent is
        //   Settled(NeverActivated).
        [Fact]
        public void ReadSettlement_SettlesANeverActivatedExecution_OnlyFromHistoryReadAfterItsHostExited()
        {
            using (var setup = new SettlesExecutionObligationsSetup())
            {
                ExecutionObligationsOffer box = setup.Compose();
                ExecutionBinding late = ObligationsWorld.Binding("execution-2"), never = ObligationsWorld.Binding("execution-3");

                SettlementAnswer alive = box.Handoff.ReadSettlement(new SettlementRequest(late, "", false, ObligationsWorld.Host(), Cut(setup)), CancellationToken.None);
                Assert.Equal(SettlementStatus.Owed, alive.Status);
                Assert.Equal(new[] { SettlementBlocker.OriginalHostMayStillWrite }, alive.Blockers.ToArray());
                Assert.Equal(new[] { "ReadExecution execution-2", "ObserveProcesses" }, setup.World.Journal);

                setup.World.ClearJournal();
                SettlementAnswer acknowledged = box.Handoff.ReadSettlement(new SettlementRequest(late, "", true, ObligationsWorld.Host(), Cut(setup)), CancellationToken.None);
                Assert.Equal(SettlementStatus.Unavailable, acknowledged.Status);
                Assert.Equal(new[] { "ReadExecution execution-2" }, setup.World.Journal);

                setup.World.ClearJournal();
                setup.World.HostState = ProcessState.Exited;
                setup.World.Observing = () => setup.World.Activated("execution-2");
                SettlementAnswer racing = box.Handoff.ReadSettlement(new SettlementRequest(late, "", false, ObligationsWorld.Host(), Cut(setup)), CancellationToken.None);
                Assert.Equal(SettlementStatus.Owed, racing.Status);
                Assert.Equal(new[] { SettlementBlocker.TerminalNotDurable, SettlementBlocker.WritersNotRetired, SettlementBlocker.CleanupNotObserved }, racing.Blockers.ToArray());
                Assert.Equal(new[] { "ReadExecution execution-2", "ObserveProcesses", "ReadExecution execution-2" }, setup.World.Journal);

                setup.World.ClearJournal();
                setup.World.Observing = null;
                SettlementAnswer settled = box.Handoff.ReadSettlement(new SettlementRequest(never, "", false, ObligationsWorld.Host(), Cut(setup)), CancellationToken.None);
                Assert.True(settled.Status == SettlementStatus.Settled && settled.Basis == SettlementBasis.NeverActivated, settled.Status + "/" + settled.Basis);
                Assert.Equal(new[] { "ReadExecution execution-3", "ObserveProcesses", "ReadExecution execution-3" }, setup.World.Journal);
            }
        }
    }
}
