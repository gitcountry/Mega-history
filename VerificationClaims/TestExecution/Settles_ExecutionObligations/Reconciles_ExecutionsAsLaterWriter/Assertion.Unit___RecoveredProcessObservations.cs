// ◆ Recovery's neutral exact-identity observations, independently controlled at history, inventory and OS ports.
using System;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecution.Settles_ExecutionObligations;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Xunit;

namespace Mega.Tests.TestExecution.Settles_ExecutionObligations.Reconciles_ExecutionsAsLaterWriter
{
    public sealed class RecoveredProcessObservationsUnitTest
    {
        private static readonly ParticipantIdentity Host = new ParticipantIdentity(7301, RecoveryFacts.Start.AddMinutes(-12), "RuntimeHost");
        private static readonly ObservationTime Finding = new ObservationTime("finder", true, 150, 155, Disposition.Observed, RecoveryFacts.Start, RecoveryFacts.Start.AddTicks(5), TimeShape.Interval, TimeSpan.FromTicks(5));
        private static readonly ObservationTime Source = new ObservationTime("finder", true, 90, 155, Disposition.Observed, RecoveryFacts.Start.AddSeconds(-2), RecoveryFacts.Start.AddSeconds(-1), TimeShape.Interval, TimeSpan.FromSeconds(1));
        private static readonly ObservationTime Missing = new ObservationTime("finder", false, 0, 155, Disposition.Unavailable, default(DateTimeOffset), default(DateTimeOffset), TimeShape.Point, TimeSpan.FromTicks(7));

        private static LifecycleFact Neutral(string identity, BoundaryObservationKind kind, ParticipantIdentity process, ObservationTime finding, ObservationTime source)
        {
            return new LifecycleFact(identity, LifecycleFactKind.BoundaryObservation, process.Role == "RuntimeHost" ? BoundaryKind.RuntimeHost : BoundaryKind.Encoder,
                kind, ObservedEffect.None, TerminalDeliveryStanding.None, null, process, null, finding, source, null, OwnClosureScope.None, null, null, null, 12);
        }

        private static RecoveryWorld World(params LifecycleFact[] facts)
        {
            var world = new RecoveryWorld();
            world.Snapshot = RecoveryFacts.History(RecoveryFacts.Terminal(), new CommandRecordingClosure(10, null),
                new[] { RecoveryFacts.Cleanup(ObservedEffect.Observed, 11) }.Concat(facts).ToArray());
            world.Observation.OnObserve = request => new ObserveProcessesResult(ReadingStatus.Found, request.Processes.Select(p => new ProcessStanding(p, ProcessState.Exited, new Measured<int>(Disposition.Observed, 23), Source, Finding)).ToImmutableArray());
            return world;
        }

        private static ReconcileRequest Request(RecoveryWorld world) { return new ReconcileRequest(RecoveryFacts.Binding(), world.RequestCut); }
        private static LifecycleFact Association() { return Neutral("actual-host-association", BoundaryObservationKind.ProcessIdentityObserved, Host, Missing, Missing); }
        private static LifecycleRequest[] Writes(RecoveryWorld world) { return world.Calls.Requests<LifecycleRequest>("RecordRecoveredProcessObservation"); }
        private static void Worker(RecoveryWorld world, int pid, AttemptState state, AttemptFact retained)
        {
            world.DescribeJob = job => new JobSummary(job.Job, job.Producer, job.TriggerClass, job.Disposition, job.Pending, job.VerifiedOutput, job.Failure, job.Windows, job.Specification,
                new AttemptSummary(2, retained == null ? 0 : 1, 0, new AttemptFact(2, "previous", pid, RecoveryFacts.Start.AddMinutes(-3), Missing, state, Missing), retained));
        }

        [Fact]
        public void ReconcileExecution_RecordsExactHostExitBeforeVideo_WithActualTimingAndNoOwnership()
        {
            var world = World(Association());
            using (var cancel = new CancellationTokenSource())
            {
                Assert.Equal(ReconcileStatus.Settled, world.Subject().ReconcileExecution(Request(world), cancel.Token).Status);
                LifecycleRequest write = Assert.Single(Writes(world));
                LifecycleFact fact = write.Fact;
                // [Constraint] Published ValueDigest framing, independently encoded outside the product over
                //   [execution-1, process-observation, RuntimeHost, 7301, 639285076800000000, ProcessExitObserved].
                Assert.Equal("e1e975fc1f2eee5dc096ae59dbd8ee5dd2217c2a331f5740e69a0ff9c849bd3e", fact.Identity);
                Assert.Equal(BoundaryKind.RuntimeHost, fact.Boundary);
                Assert.Equal(BoundaryObservationKind.ProcessExitObserved, fact.Observation);
                Assert.Equal(LifecycleFactKind.BoundaryObservation, fact.Kind);
                Assert.Equal(Host.Pid, fact.Participant.Pid);
                Assert.Equal(Host.StartTime, fact.Participant.StartTime);
                Assert.Equal("RuntimeHost", fact.Participant.Role);
                Assert.Same(Source, fact.Source);
                Assert.Same(Finding, fact.Observed);
                Assert.Equal(ObservedEffect.None, fact.Effect);
                Assert.Equal(TerminalDeliveryStanding.None, fact.Delivery);
                Assert.Null(fact.ParticipantId); Assert.Null(fact.Command); Assert.Null(fact.Session); Assert.Null(fact.AuthorityEnd);
                Assert.Equal(OwnClosureScope.None, fact.ClosureScope); Assert.Null(fact.ClosureTarget);
                Assert.True(fact.OwnClosureBegan == null || (!fact.OwnClosureBegan.SourceKnown && fact.OwnClosureBegan.UtcDisposition == Disposition.Unavailable));
                Assert.Empty(world.Calls.Requests<RegisterRequest>("Register"));
                ObserveProcessesRequest probe = Assert.Single(world.Calls.Requests<ObserveProcessesRequest>("ObserveProcesses"));
                Assert.Null(Assert.Single(probe.Processes).Scope);
                Assert.Equal(world.RequestCut.EntryTimestamp, probe.Cut.EntryTimestamp); Assert.Equal(world.RequestCut.Bound, probe.Cut.Bound);
                Assert.Equal(world.RequestCut.EntryTimestamp, write.Cut.EntryTimestamp); Assert.Equal(world.RequestCut.Bound, write.Cut.Bound);
                Assert.All(world.Calls.All.Where(c => c.Operation == "ObserveProcesses" || c.Operation == "RecordRecoveredProcessObservation"), c => Assert.Equal(cancel.Token, c.Token));
                Assert.True(Array.IndexOf(world.Calls.Operations, "RecordRecoveredProcessObservation") < Array.IndexOf(world.Calls.Operations, "ProcessVideo"));
            }
        }

        [Fact]
        public void ReconcileExecution_ObservesOnePriorWorkerAcrossJobs_BeforeAnyBusyVideoAdmission()
        {
            var world = World(); world.JobCount = 2;
            var old = new AttemptFact(1, "unclosed", 7402, RecoveryFacts.Start.AddMinutes(-3), Missing, AttemptState.FoundUnclosed, Finding);
            Worker(world, 7402, AttemptState.Open, old);
            world.Video.OnProcess = request => new VideoProcessingAnswer(VideoProcessingStatus.Pending, null, PendingReason.CpuBusy, null, null);
            Assert.Equal(ReconcileStatus.Pending, world.Subject().ReconcileExecution(Request(world), CancellationToken.None).Status);
            Assert.Equal(7402, Assert.Single(Writes(world)).Fact.Participant.Pid);
            Assert.Equal("SharedVideoWorker", Writes(world)[0].Fact.Participant.Role);
            Assert.Equal(BoundaryKind.Encoder, Writes(world)[0].Fact.Boundary);
            Assert.Single(world.Calls.Requests<ObserveProcessesRequest>("ObserveProcesses"));
            Assert.Equal(2, world.Calls.Requests<ProcessVideoRequest>("ProcessVideo").Length);
            Assert.True(Array.IndexOf(world.Calls.Operations, "RecordRecoveredProcessObservation") < Array.IndexOf(world.Calls.Operations, "ProcessVideo"));
        }

        [Fact]
        public void ReconcileExecution_PreservesRetainedUnclosedWorker_WhenLatestAttemptIsCompleted()
        {
            var world = World(); world.JobDone = true;
            var old = new AttemptFact(1, "lost", 7403, RecoveryFacts.Start.AddMinutes(-8), Missing, AttemptState.FoundUnclosed, Finding);
            Worker(world, 7404, AttemptState.Completed, old);
            Assert.Equal(ReconcileStatus.Settled, world.Subject().ReconcileExecution(Request(world), CancellationToken.None).Status);
            Assert.Equal(7403, Assert.Single(Writes(world)).Fact.Participant.Pid);
        }

        [Fact]
        public void ReconcileExecution_RecordsNotPresentAsNonpresence_AndKeepsKnownExitWithUnavailableFinding()
        {
            foreach (bool notPresent in new[] { true, false })
            foreach (bool missingSource in new[] { true, false })
            {
                var world = World(Association());
                world.Observation.OnObserve = request => new ObserveProcessesResult(ReadingStatus.Found, ImmutableArray.Create(new ProcessStanding(request.Processes[0], notPresent ? ProcessState.NotPresent : ProcessState.Exited, new Measured<int>(Disposition.Unavailable, 0), missingSource ? null : notPresent ? Missing : Source, null)));
                Assert.Equal(ReconcileStatus.Settled, world.Subject().ReconcileExecution(Request(world), CancellationToken.None).Status);
                LifecycleFact fact = Assert.Single(Writes(world)).Fact;
                Assert.Equal(notPresent ? BoundaryObservationKind.ProcessNotPresent : BoundaryObservationKind.ProcessExitObserved, fact.Observation);
                if (missingSource) { Assert.NotNull(fact.Source); Assert.False(fact.Source.SourceKnown); Assert.Equal(Disposition.Unavailable, fact.Source.UtcDisposition); }
                else Assert.Same(notPresent ? Missing : Source, fact.Source);
                Assert.NotNull(fact.Observed); Assert.False(fact.Observed.SourceKnown); Assert.Equal(Disposition.Unavailable, fact.Observed.UtcDisposition);
            }
        }

        [Fact]
        public void ReconcileExecution_DoesNotInventProcessLoss_FromAbsentAssociationsOrUnreadOrAliveOrWrongIdentity()
        {
            for (int row = 0; row < 8; row++)
            {
                var world = row == 0 ? World(RecoveryFacts.Participant(Host, 12)) : World(Association());
                int selected = row;
                world.Observation.OnObserve = request => selected == 1 ? new ObserveProcessesResult(ReadingStatus.Unavailable, ImmutableArray<ProcessStanding>.Empty)
                    : new ObserveProcessesResult(ReadingStatus.Found, selected == 2 ? ImmutableArray<ProcessStanding>.Empty : ImmutableArray.Create(new ProcessStanding(
                        selected == 3 ? new ProcessRef(Host.Pid, Host.StartTime.AddSeconds(1), null) : request.Processes[0],
                        selected == 4 ? ProcessState.Alive : selected == 5 ? ProcessState.Unknown : selected == 6 ? ProcessState.NotPresent : ProcessState.Exited,
                        new Measured<int>(Disposition.Unavailable, 0), Source, Finding)).Select(s => selected == 7 ? null : s).ToImmutableArray());
                Assert.Equal(ReconcileStatus.Settled, world.Subject().ReconcileExecution(Request(world), CancellationToken.None).Status);
                Assert.Empty(Writes(world));
                Assert.NotEmpty(world.Calls.Requests<ProcessVideoRequest>("ProcessVideo"));
                if (row == 0) Assert.Empty(world.Calls.Requests<ObserveProcessesRequest>("ObserveProcesses"));
            }
        }

        [Fact]
        public void ReconcileExecution_ReadSettlesUncertainFinding_OrRetriesExactFrozenPayloadWithoutReobserving()
        {
            foreach (int scenario in new[] { 0, 1, 2, 3 })
            {
                bool committed = scenario == 1;
                var world = World(Association()); var subject = world.Subject();
                world.Recovery.OnProcessObservation = request =>
                {
                    if (committed) world.Snapshot = RecoveryFacts.History(RecoveryFacts.Terminal(), new CommandRecordingClosure(10, null), RecoveryFacts.Cleanup(ObservedEffect.Observed, 11), Association(), request.Fact);
                    if (scenario == 2) world.Snapshot = RecoveryFacts.History(RecoveryFacts.Terminal(), new CommandRecordingClosure(10, null), RecoveryFacts.Cleanup(ObservedEffect.Observed, 11), Association(), Neutral("different-kind", BoundaryObservationKind.ProcessNotPresent, Host, Finding, Missing));
                    if (scenario == 3)
                    {
                        LifecycleFact value = request.Fact;
                        var changed = new ObservationTime(Finding.ClockDomain, Finding.SourceKnown, Finding.SourceTick, Finding.ReceiptTick + 1, Finding.UtcDisposition, Finding.UtcBefore, Finding.UtcAfter, Finding.Shape, Finding.Precision);
                        var otherContent = new LifecycleFact(value.Identity, value.Kind, value.Boundary, value.Observation, value.Effect, value.Delivery, value.ParticipantId, value.Participant, value.Command, changed, value.Source, value.OwnClosureBegan, value.ClosureScope, value.ClosureTarget, value.Session, value.AuthorityEnd, 13);
                        world.Snapshot = RecoveryFacts.History(RecoveryFacts.Terminal(), new CommandRecordingClosure(10, null), RecoveryFacts.Cleanup(ObservedEffect.Observed, 11), Association(), otherContent);
                    }
                    return new LifecycleAnswer(LifecycleStatus.Uncertain, null, null, 0, RefusalExplanation.None);
                };
                Assert.Equal(ReconcileStatus.Pending, subject.ReconcileExecution(Request(world), CancellationToken.None).Status);
                LifecycleFact frozen = Assert.Single(Writes(world)).Fact;
                Assert.Empty(world.Calls.Requests<ProcessVideoRequest>("ProcessVideo"));
                Assert.DoesNotContain("SealEvidenceSource", world.Calls.Operations);
                world.Calls.Clear(); world.Epoch++;
                world.Recovery.OnProcessObservation = request => new LifecycleAnswer(scenario == 3 ? LifecycleStatus.Refused : LifecycleStatus.AppendedAfterTerminal, scenario == 3 ? null : request.Fact, RecoveryFacts.Terminal(), 13, RefusalExplanation.None);
                world.Observation.OnObserve = request => throw new InvalidOperationException("known finding was reobserved");
                Assert.Equal(scenario == 3 ? ReconcileStatus.Refused : ReconcileStatus.Settled, subject.ReconcileExecution(Request(world), CancellationToken.None).Status);
                if (committed) Assert.Empty(Writes(world)); else Assert.Same(frozen, Assert.Single(Writes(world)).Fact);
                Assert.Empty(world.Calls.Requests<ObserveProcessesRequest>("ObserveProcesses"));
                if (scenario == 3) { Assert.DoesNotContain("ProcessVideo", world.Calls.Operations); Assert.DoesNotContain("SealEvidenceSource", world.Calls.Operations); }
            }
        }

        [Fact]
        public void ReconcileExecution_DeduplicatesDurableFindings_AndNeverObservesAfterExistingSeal()
        {
            foreach (bool sealedEvidence in new[] { true, false })
            {
                var known = Neutral("prior-nonpresence", BoundaryObservationKind.ProcessNotPresent, Host, Finding, Missing);
                var world = sealedEvidence ? World(Association()) : World(Association(), known);
                world.Sealed = sealedEvidence; world.HandoffBound = true; world.ProducerRetired = true; world.JobDone = true;
                world.Observation.OnObserve = request => throw new InvalidOperationException("already settled or sealed");
                Assert.Equal(ReconcileStatus.Settled, world.Subject().ReconcileExecution(Request(world), CancellationToken.None).Status);
                Assert.Empty(Writes(world)); Assert.Empty(world.Calls.Requests<ObserveProcessesRequest>("ObserveProcesses"));
            }
        }

        [Fact]
        public void ReconcileExecution_DoesNotObserveOrAppend_WhenTheInventorySealStateIsUnread()
        {
            foreach (bool missingSnapshot in new[] { true, false })
            {
                var world = World(Association());
                world.Inventory.OnRead = request => new EvidenceAnswer(missingSnapshot ? EvidenceReadStatus.Ready : EvidenceReadStatus.Unavailable, null, null, null, SourceReadIssue.Storage);
                world.Observation.OnObserve = request => throw new InvalidOperationException("unknown seal state must not be observed");
                Assert.Equal(ReconcileStatus.Unavailable, world.Subject().ReconcileExecution(Request(world), CancellationToken.None).Status);
                Assert.Empty(Writes(world)); Assert.Empty(world.Calls.Requests<ObserveProcessesRequest>("ObserveProcesses"));
                Assert.DoesNotContain("ProcessVideo", world.Calls.Operations); Assert.DoesNotContain("SealEvidenceSource", world.Calls.Operations);
            }
        }

        [Fact]
        public void ReconcileExecution_FencesStaleObservationImmediately_AndDoesNotRewriteASealForPendingFinding()
        {
            var world = World(Association()); var subject = world.Subject();
            world.Recovery.OnProcessObservation = request => new LifecycleAnswer(LifecycleStatus.StaleAuthority, null, null, 0, RefusalExplanation.None);
            Assert.Equal(ReconcileStatus.Busy, subject.ReconcileExecution(Request(world), CancellationToken.None).Status);
            Assert.Single(Writes(world)); Assert.Empty(world.Calls.Requests<ProcessVideoRequest>("ProcessVideo"));
            Assert.DoesNotContain("SealEvidenceSource", world.Calls.Operations);
            world.Sealed = true; world.HandoffBound = true; world.JobDone = true; world.Calls.Clear();
            string seal = world.CurrentInventory(new ReadEvidenceRequest(RecoveryFacts.Binding(), null, EvidenceReadSelection.ForSummary(), 0, world.InventoryPageBudget, world.InventoryWorkBudget, null, world.RequestCut)).Page.Summary.SealedManifestDigest;
            Assert.Equal(ReconcileStatus.Unavailable, subject.ReconcileExecution(Request(world), CancellationToken.None).Status);
            Assert.Empty(Writes(world)); Assert.Empty(world.Calls.Requests<ObserveProcessesRequest>("ObserveProcesses"));
            Assert.DoesNotContain("SealEvidenceSource", world.Calls.Operations);
            Assert.Equal(seal, world.CurrentInventory(new ReadEvidenceRequest(RecoveryFacts.Binding(), null, EvidenceReadSelection.ForSummary(), 0, world.InventoryPageBudget, world.InventoryWorkBudget, null, world.RequestCut)).Page.Summary.SealedManifestDigest);
            world.Calls.Clear();
            world.Observation.OnObserve = request => throw new InvalidOperationException("sealed snapshot must not be newly observed");
            Assert.Equal(ReconcileStatus.Settled, subject.ReconcileExecution(Request(world), CancellationToken.None).Status);
            Assert.Empty(Writes(world)); Assert.Empty(world.Calls.Requests<ObserveProcessesRequest>("ObserveProcesses"));
            Assert.DoesNotContain("SealEvidenceSource", world.Calls.Operations);
            Assert.Equal(seal, world.CurrentInventory(new ReadEvidenceRequest(RecoveryFacts.Binding(), null, EvidenceReadSelection.ForSummary(), 0, world.InventoryPageBudget, world.InventoryWorkBudget, null, world.RequestCut)).Page.Summary.SealedManifestDigest);
        }

        [Fact]
        public void ReconcileExecution_RetainsAKnownFinding_WhenTheOriginalCutOrTokenEndsBeforeAppend()
        {
            foreach (bool expire in new[] { true, false })
            using (var cancelled = new CancellationTokenSource())
            {
                var world = World(Association()); var subject = world.Subject();
                world.Observation.OnObserve = request =>
                {
                    if (expire) world.Clock.Advance(TimeSpan.FromSeconds(31)); else cancelled.Cancel();
                    return new ObserveProcessesResult(ReadingStatus.Found, ImmutableArray.Create(new ProcessStanding(request.Processes[0], ProcessState.Exited, new Measured<int>(Disposition.Unavailable, 0), Source, Finding)));
                };
                Assert.Equal(expire ? ReconcileStatus.Expired : ReconcileStatus.Cancelled, subject.ReconcileExecution(Request(world), cancelled.Token).Status);
                Assert.Single(world.Calls.Requests<ObserveProcessesRequest>("ObserveProcesses")); Assert.Empty(Writes(world));
                Assert.DoesNotContain("ProcessVideo", world.Calls.Operations); Assert.DoesNotContain("SealEvidenceSource", world.Calls.Operations);
                world.Calls.Clear(); world.RequestCut = new MonotonicCut(world.Clock.GetTimestamp(), TimeSpan.FromSeconds(30));
                world.Observation.OnObserve = request => throw new InvalidOperationException("known finding was dropped on cut end");
                Assert.Equal(ReconcileStatus.Settled, subject.ReconcileExecution(Request(world), CancellationToken.None).Status);
                LifecycleFact resumed = Assert.Single(Writes(world)).Fact;
                Assert.Same(Source, resumed.Source); Assert.Same(Finding, resumed.Observed);
                Assert.Empty(world.Calls.Requests<ObserveProcessesRequest>("ObserveProcesses"));
            }
        }

        [Fact]
        public void ReconcileExecution_StopsOnObservationCutOrCancellation_ThenMakesHealthyProgress()
        {
            foreach (ReadingStatus status in new[] { ReadingStatus.Expired, ReadingStatus.Cancelled })
            {
                var world = World(Association()); var subject = world.Subject();
                world.Observation.OnObserve = request => new ObserveProcessesResult(status, ImmutableArray<ProcessStanding>.Empty);
                Assert.Equal(status == ReadingStatus.Expired ? ReconcileStatus.Expired : ReconcileStatus.Cancelled, subject.ReconcileExecution(Request(world), CancellationToken.None).Status);
                Assert.Empty(Writes(world)); Assert.Empty(world.Calls.Requests<ProcessVideoRequest>("ProcessVideo"));
                world.Observation.OnObserve = request => new ObserveProcessesResult(ReadingStatus.Found, ImmutableArray.Create(new ProcessStanding(request.Processes[0], ProcessState.Exited, new Measured<int>(Disposition.Unavailable, 0), Source, Finding)));
                Assert.Equal(ReconcileStatus.Settled, subject.ReconcileExecution(Request(world), CancellationToken.None).Status);
                Assert.Single(Writes(world));
            }
        }
    }
}
