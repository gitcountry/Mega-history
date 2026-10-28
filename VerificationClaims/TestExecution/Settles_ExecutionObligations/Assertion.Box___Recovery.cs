// ◆ Box cases for Recovery through ExecutionObligationsBox.Create over consumer-local neighbours: a killed host settled
//   so the runner gate reads it discharged, a held writer kept out before any read, a stale live writer binding
//   nothing, and a lost reply retried to the same publication.
using System;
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
    public sealed class RecoveryBoxTest
    {
        // [Constraint] ValueDigest.Of(["execution-1", "capture-1", "BrowserFrames", "2", "producer-lost"]), computed
        //   outside the product from the digest's published byte layout; never derived from the helper under test.
        private const string ProducerLostGapId = "44d7fd3e7876ea5b30b8682ad9d1f0a1f6bb0aced23be1ea76a6ef605d3bd550";

        private static MonotonicCut Cut(SettlesExecutionObligationsSetup setup) { return new MonotonicCut(setup.Clock.GetTimestamp(), TimeSpan.FromSeconds(30)); }

        [Fact]
        public void ReconcileExecution_UsesTheComposedObserver_ForDurablyAssociatedHostWithoutAdoptingIt()
        {
            using (var setup = new SettlesExecutionObligationsSetup())
            {
                setup.World.KilledHost("execution-1");
                setup.World.WithPendingJob("execution-1");
                ExecutionBinding binding = ObligationsWorld.Binding("execution-1");
                WorldExecution execution = setup.World.Find(binding);
                var host = ObligationsWorld.Host();
                execution.Events.Add(new LifecycleFact("host-association", LifecycleFactKind.BoundaryObservation, BoundaryKind.RuntimeHost,
                    BoundaryObservationKind.ProcessIdentityObserved, ObservedEffect.None, TerminalDeliveryStanding.None, null,
                    new ParticipantIdentity(host.Pid, host.StartTime, "RuntimeHost"), null, null, null, null, OwnClosureScope.None, null, null, null, ++execution.Revision));
                setup.World.HostState = ProcessState.Exited;
                ReconcileAnswer answer = setup.Compose().Recovery.ReconcileExecution(new ReconcileRequest(binding, Cut(setup)), CancellationToken.None);
                Assert.Equal(ReconcileStatus.Settled, answer.Status);
                LifecycleFact observed = Assert.Single(execution.Events, e => e.Observation == BoundaryObservationKind.ProcessExitObserved);
                Assert.Equal(host.Pid, observed.Participant.Pid); Assert.Equal(host.StartTime, observed.Participant.StartTime);
                Assert.Equal("RuntimeHost", observed.Participant.Role); Assert.Equal(BoundaryKind.RuntimeHost, observed.Boundary);
                Assert.NotNull(observed.Source); Assert.NotNull(observed.Observed);
                Assert.Equal(LifecycleFactKind.BoundaryObservation, observed.Kind); Assert.Null(observed.ParticipantId);
                Assert.DoesNotContain(setup.World.Journal, line => line.StartsWith("Register ") && line.EndsWith("pid 6100"));
                Assert.True(Array.IndexOf(setup.World.Journal, "RecordRecoveredProcessObservation execution-1") < Array.FindIndex(setup.World.Journal, line => line.StartsWith("ProcessVideo ")));
            }
        }

        // [Constraint] a host killed mid-run with one pending job: the later writer acquires epoch 6 before it reads,
        //   elects the terminal, closes recording, adopts the exited Chrome root into its own cohort scope and records
        //   Cleanup Observed, retires the lost producer with the literal ProducerLost gap, removes the frames, binds
        //   the handoff under epoch 6, completes the job and closes its scratch, retires the job's inputs, seals,
        //   publishes once and releases last: Settled with that publication. The record's command-history and effect
        //   ports are absent from this composition and the Uncertain command is left exactly as recorded. The runner
        //   gate then reads the execution Settled(Discharged), since the tenure that bound its handoff ended.
        [Fact]
        public void ReconcileExecution_SettlesAKilledHostsExecution_SoTheRunnerGateReadsItDischarged()
        {
            using (var setup = new SettlesExecutionObligationsSetup())
            {
                setup.World.KilledHost("execution-1");
                setup.World.WithPendingJob("execution-1");
                ExecutionBinding binding = ObligationsWorld.Binding("execution-1");
                ExecutionObligationsOffer box = setup.Compose();

                ReconcileAnswer answer = box.Recovery.ReconcileExecution(new ReconcileRequest(binding, Cut(setup)), CancellationToken.None);
                Assert.True(answer.Status == ReconcileStatus.Settled && answer.Pending.IsEmpty, answer.Status + ": " + string.Join(",", answer.Pending));
                Assert.Equal("manifest-execution-1", answer.Publication.ManifestDigest);

                string[] journal = setup.World.Journal;
                Assert.Equal("Acquire execution-1", journal[0]);
                Assert.Equal("ReadExecution execution-1", journal[1]);
                Assert.Equal("Release execution-1 epoch 6", journal[journal.Length - 1]);
                Assert.Contains("Register execution-1/recovery-6-1 pid 6200", journal);
                Assert.Contains("RetireScope execution-1/recovery-6-1", journal);
                Assert.Contains("RetireInputs execution-1 frame-1,frame-2", journal);
                Assert.Single(journal, e => e.StartsWith("PublishReview"));

                WorldExecution execution = setup.World.Find(binding);
                Assert.True(execution.Terminal != null && execution.Terminal.Outcome == TerminalOutcome.Interrupted && execution.Closure != null);
                LifecycleFact cleanup = execution.Events.Last();
                Assert.True(cleanup.Kind == LifecycleFactKind.Cleanup && cleanup.Effect == ObservedEffect.Observed && cleanup.Identity == "recovered-cleanup:6:Observed", cleanup.Identity);
                CommandFact command = Assert.Single(execution.Commands);
                Assert.True(command.Stage == CommandStage.Uncertain && command.Uncertainty == UncertaintyKind.CompletionUnobserved);
                Assert.Empty(execution.Registered);
                Assert.Equal(GrantPurpose.Recovery, execution.Retired.Single().RetiredBy);
                Assert.Equal(ProducerLostGapId, Assert.Single(execution.FinalGaps).GapId);
                Assert.True(execution.Handoff.BoundEpoch == 6 && execution.Handoff.FrozenJobCount == 1 && execution.Handoff.TerminalIdentity == "terminal-execution-1");
                Assert.True(execution.JobDone && execution.InputsRetired && !execution.ScratchOpen && !execution.FramesPresent && !execution.FramesDutyOpen);
                Assert.Equal("manifest-execution-1", execution.SealedDigest);
                Assert.Equal(1, execution.Publications);
                Assert.True(execution.Holder == null && execution.Ended.Contains(6));

                SettlementAnswer settlement = box.Handoff.ReadSettlement(new SettlementRequest(binding, "terminal-execution-1", true, ObligationsWorld.Host(), Cut(setup)), CancellationToken.None);
                Assert.True(settlement.Status == SettlementStatus.Settled && settlement.Basis == SettlementBasis.Discharged, settlement.Status + ": " + string.Join(",", settlement.Blockers));
            }
        }

        // [Constraint] while the live writer still holds the execution the later writer answers Busy after its Acquire
        //   alone: nothing is read or written before the earlier holder's exclusion is free. Once the live host
        //   released, the same box settles it: the handoff is bound under the later epoch 6, sealed and published. The
        //   old live writer's late offer under epoch 5 is then StaleAuthority, and the handoff stays the one bound
        //   under epoch 6.
        [Fact]
        public void ReconcileExecution_IsBusyBeforeReadingAnything_WhileTheLiveWriterHolds_AndAStaleLiveOfferBindsNothing()
        {
            using (var setup = new SettlesExecutionObligationsSetup())
            {
                WriterGrant live = setup.World.ReleasedLive("execution-1");
                ExecutionObligationsOffer box = setup.Compose();

                ReconcileAnswer busy = box.Recovery.ReconcileExecution(new ReconcileRequest(live.Binding, Cut(setup)), CancellationToken.None);
                Assert.Equal(ReconcileStatus.Busy, busy.Status);
                Assert.Equal(new[] { "Acquire execution-1" }, setup.World.Journal);

                Assert.Equal(AuthorityReleaseStatus.Released, setup.Writer.Release(new ReleaseRequest(live, Cut(setup)), CancellationToken.None).Status);
                ReconcileAnswer settled = box.Recovery.ReconcileExecution(new ReconcileRequest(live.Binding, Cut(setup)), CancellationToken.None);
                Assert.True(settled.Status == ReconcileStatus.Settled && settled.Pending.IsEmpty, settled.Status + ": " + string.Join(",", settled.Pending));
                WorldExecution execution = setup.World.Find(live.Binding);
                Assert.True(execution.Handoff.BoundEpoch == 6 && execution.Handoff.FrozenJobCount == 0);
                Assert.True(execution.SealedDigest == "manifest-execution-1" && execution.Publications == 1);

                Handoff bound = execution.Handoff;
                LiveHandoffAnswer stale = box.Handoff.OfferLiveHandoff(new LiveHandoffRequest(live, true, Cut(setup)), CancellationToken.None);
                Assert.Equal(LiveHandoffStatus.StaleAuthority, stale.Status);
                Assert.Null(stale.Handoff);
                Assert.Same(bound, execution.Handoff);
            }
        }

        // [Constraint] the publication commits but its reply is lost: the attempt answers Pending(UncertainCommit) with
        //   no publication and still releases its grant (epoch 6). The next attempt (epoch 7) does not seal again and
        //   presents the same manifest digest, which the publication answers Existing: Settled with the one publication
        //   that exists.
        [Fact]
        public void ReconcileExecution_RetriesALostPublicationReply_ToTheSamePublication()
        {
            using (var setup = new SettlesExecutionObligationsSetup())
            {
                WriterGrant live = setup.World.ReleasedLive("execution-1");
                Assert.Equal(AuthorityReleaseStatus.Released, setup.Writer.Release(new ReleaseRequest(live, Cut(setup)), CancellationToken.None).Status);
                setup.World.LoseNextPublishReply = true;
                ExecutionObligationsOffer box = setup.Compose();

                ReconcileAnswer lost = box.Recovery.ReconcileExecution(new ReconcileRequest(live.Binding, Cut(setup)), CancellationToken.None);
                Assert.Equal(ReconcileStatus.Pending, lost.Status);
                Assert.Equal(new[] { ReconcilePending.UncertainCommit }, lost.Pending.ToArray());
                Assert.Null(lost.Publication);
                WorldExecution execution = setup.World.Find(live.Binding);
                Assert.True(execution.Holder == null && execution.Ended.Contains(6));

                setup.World.ClearJournal();
                ReconcileAnswer retried = box.Recovery.ReconcileExecution(new ReconcileRequest(live.Binding, Cut(setup)), CancellationToken.None);
                Assert.True(retried.Status == ReconcileStatus.Settled && retried.Pending.IsEmpty, retried.Status + ": " + string.Join(",", retried.Pending));
                Assert.Same(execution.Published, retried.Publication);
                Assert.Equal(1, execution.Publications);
                Assert.DoesNotContain(setup.World.Journal, e => e.StartsWith("SealEvidenceSource") || e.StartsWith("BindHandoff"));
                Assert.Contains("PublishReview execution-1 manifest-execution-1", setup.World.Journal);
                Assert.Equal("Release execution-1 epoch 7", setup.World.Journal.Last());
            }
        }
    }
}
