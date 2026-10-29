// ◆ Unit cases for later-writer reconciliation over controlled record, inventory, encoding, publication, frame and
//   process neighbours: the course, what it never repeats or replays, where it stops, and the ProducerLost gap content.
using System;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecution.Settles_ExecutionObligations;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;
using Xunit;

namespace Mega.Tests.TestExecution.Settles_ExecutionObligations.Reconciles_ExecutionsAsLaterWriter
{
    public sealed class Reconciles_ExecutionsAsLaterWriterUnitTest
    {
        private const string Holder = "Settles_ExecutionObligations.LaterWriterReconciliation";

        private static ReconcileRequest Request(RecoveryWorld world) { return new ReconcileRequest(RecoveryFacts.Binding(), world.RequestCut); }

        private static bool SameCut(RecoveryWorld world, MonotonicCut cut) { return cut.EntryTimestamp == world.RequestCut.EntryTimestamp && cut.Bound == world.RequestCut.Bound; }

        private static string Course(RecoveryWorld world) { return string.Join(",", world.Calls.Operations.Where(op => op != "ReadExecution" && op != "ReadEvidence")); }

        [Fact]
        public void SummaryScan_PreservesTheOriginalCutAndReleasesBeforeRecoveryEffects()
        {
            var world = new RecoveryWorld();
            var cursor = new ExecutionReadCursor("recovery-summary-scan");
            int scans = 0;
            world.History.OnRead = read => read.Selection.Kind == ExecutionReadKind.Summary && ++scans == 1
                ? new ReadExecutionResult(ReadExecutionStatus.Scanning, new ExecutionReadProgress(RecoveryFacts.HistoryPin(), 0, 80, cursor))
                : world.CurrentHistory(read);
            Assert.Equal(ReconcileStatus.Settled, world.Subject().ReconcileExecution(Request(world), CancellationToken.None).Status);
            Assert.Contains(cursor, world.History.Released);
            Assert.All(world.Calls.Requests<ReadExecutionRequest>("ReadExecution"), read => Assert.True(SameCut(world, read.Cut)));
            Assert.Equal(1, world.Calls.Requests<BoundaryLossRequest>("RecordBoundaryLoss").Length);
        }

        [Fact]
        public void InventoryHeaderPressure_StopsBeforeVideoOrSeal_AndHealthyRetryProgresses()
        {
            var world = new RecoveryWorld();
            world.Inventory.OnRead = read => new EvidenceAnswer(EvidenceReadStatus.Unavailable, null, null, null, SourceReadIssue.ReaderCapacity);
            var subject = world.Subject();
            Assert.Equal(ReconcileStatus.Unavailable, subject.ReconcileExecution(Request(world), CancellationToken.None).Status);
            Assert.Empty(world.Calls.Requests<ProcessVideoRequest>("ProcessVideo"));
            Assert.Empty(world.Calls.Requests<SealRequest>("SealEvidenceSource"));
            world.Inventory.OnRead = world.CurrentInventory;
            Assert.Equal(ReconcileStatus.Settled, subject.ReconcileExecution(Request(world), CancellationToken.None).Status);
            Assert.Single(world.Calls.Requests<ProcessVideoRequest>("ProcessVideo"));
        }

        [Fact]
        public void MissingRecordedParticipantIdentity_IsUnknown_WithoutInventingAProcess()
        {
            var world = new RecoveryWorld();
            var missing = new LifecycleFact("participant-missing-identity", LifecycleFactKind.Participant, BoundaryKind.None,
                BoundaryObservationKind.None, ObservedEffect.None, TerminalDeliveryStanding.None, "recorded-participant", null,
                null, null, null, null, OwnClosureScope.None, null, null, null, 2);
            world.Snapshot = RecoveryFacts.History(RecoveryFacts.Terminal(), new CommandRecordingClosure(10, null), missing);
            ReconcileAnswer answer = world.Subject().ReconcileExecution(Request(world), CancellationToken.None);
            Assert.Equal(ReconcileStatus.Pending, answer.Status);
            Assert.Equal(new[] { ReconcilePending.ReleaseOwed }, answer.Pending.ToArray());
            Assert.Equal(ObservedEffect.Unknown, Assert.Single(world.Calls.Requests<LifecycleRequest>("RecordRecoveredCleanup")).Fact.Effect);
            Assert.Empty(world.Calls.Requests<RegisterRequest>("Register"));
            Assert.Empty(world.Calls.Requests<RetireOwnedRequest>("Retire"));
            Assert.Empty(world.Calls.Requests<ObserveProcessesRequest>("ObserveProcesses"));
            Assert.Empty(world.Calls.Requests<ProcessVideoRequest>("ProcessVideo"));
            Assert.Null(world.Held);

            var unrelated = new RecoveryWorld();
            var neutral = new LifecycleFact("association-missing-identity", LifecycleFactKind.BoundaryObservation, BoundaryKind.RuntimeHost,
                BoundaryObservationKind.ProcessIdentityObserved, ObservedEffect.None, TerminalDeliveryStanding.None, null, null,
                null, null, null, null, OwnClosureScope.None, null, null, null, 2);
            unrelated.Snapshot = RecoveryFacts.History(RecoveryFacts.Terminal(), new CommandRecordingClosure(10, null), neutral);
            Assert.Equal(ReconcileStatus.Settled, unrelated.Subject().ReconcileExecution(Request(unrelated), CancellationToken.None).Status);
            Assert.Equal(ObservedEffect.Observed, Assert.Single(unrelated.Calls.Requests<LifecycleRequest>("RecordRecoveredCleanup")).Fact.Effect);
            Assert.Empty(unrelated.Calls.Requests<RegisterRequest>("Register"));
            Assert.Empty(unrelated.Calls.Requests<ObserveProcessesRequest>("ObserveProcesses"));
        }

        [Fact]
        public void LateParticipantPage_ReleasesItsCursor_WithoutAdoptingOrRecordingCleanup()
        {
            var world = new RecoveryWorld();
            var cursor = new ExecutionReadCursor("late-participants");
            world.History.OnRead = read =>
            {
                if (read.Selection.Kind != ExecutionReadKind.ParticipantsPage) return world.CurrentHistory(read);
                world.Clock.Advance(world.RequestCut.Bound);
                return new ReadExecutionResult(new ExecutionReadPage(RecoveryFacts.HistoryPin(), read.Selection,
                    new LifecycleReadPage(ImmutableArray.Create(RecoveryFacts.Participant(RecoveryFacts.ChromeRoot(), 2)), ExecutionPageEnd.More, cursor)));
            };
            Assert.Equal(ReconcileStatus.Expired, world.Subject().ReconcileExecution(Request(world), CancellationToken.None).Status);
            Assert.Contains(cursor, world.History.Released);
            Assert.Empty(world.Calls.Requests<RegisterRequest>("Register"));
            Assert.Empty(world.Calls.Requests<LifecycleRequest>("RecordRecoveredCleanup"));
            Assert.Empty(world.Calls.Requests<ProcessVideoRequest>("ProcessVideo"));
            Assert.Null(world.Held);
        }

        [Fact]
        public void OpenCleanupHoles_KeepTheOriginalRequestStart_AndVisitBothDutyKinds()
        {
            var world = new RecoveryWorld();
            world.Snapshot = RecoveryFacts.History(RecoveryFacts.Terminal(), new CommandRecordingClosure(10, null), RecoveryFacts.Cleanup(ObservedEffect.Observed, 11));
            var data = new RecoveryInventoryCase(20, ImmutableArray<ProducerSummary>.Empty,
                ImmutableArray.Create(RecoveryFacts.JobSummary(1, JobDisposition.Irrecoverable), RecoveryFacts.JobSummary(2, JobDisposition.Irrecoverable), RecoveryFacts.JobSummary(3, JobDisposition.Irrecoverable)),
                RecoveryFacts.Items(), RecoveryFacts.BoundHandoff(RecoveryFacts.RecoveryEpoch), RecoveryFacts.ManifestDigest,
                ImmutableArray.Create(RecoveryFacts.ScratchDuty(2, true), RecoveryFacts.FramesDuty(false), RecoveryFacts.ScratchDuty(3, true), RecoveryFacts.ScratchDuty(1, false)));
            world.Inventory.OnRead = read => RecoveryFacts.Inventory(read, data);
            world.Video.OnProcess = request => new VideoProcessingAnswer(VideoProcessingStatus.Irrecoverable, null, PendingReason.None, "retained failure", CleanupOutcome.Removed);
            Assert.Equal(ReconcileStatus.Settled, world.Subject().ReconcileExecution(Request(world), CancellationToken.None).Status);
            ReadEvidenceRequest[] pages = world.Calls.Requests<ReadEvidenceRequest>("ReadEvidence").Where(r => r.Selection.Kind == EvidenceReadKind.OpenCleanupPage).ToArray();
            Assert.Equal(2, pages.Length);
            Assert.All(pages, p => { Assert.Equal(0, p.FromIndex); Assert.True(SameCut(world, p.Cut)); Assert.Equal(20, p.Expected.ExactPin.Revision); });
            Assert.NotNull(pages[1].Continuation);
            Assert.Contains(pages[1].Continuation, world.Inventory.Released);
            Assert.Equal(new[] { "duty-frames-1", "duty-scratch-1" }, world.Calls.Requests<CleanupRequest>("RecordCleanup").Select(r => r.DutyId).ToArray());
            Assert.Single(world.Calls.Requests<RemoveFramesRequest>("RemoveExecutionFrames"));
            Assert.Single(world.Calls.Requests<ProcessVideoRequest>("ProcessVideo"));
            Assert.DoesNotContain("SealEvidenceSource", world.Calls.Operations);
        }

        [Fact]
        public void HistoryScanCancellation_ReleasesAndNeverTurnsPartialFactsIntoRecovery()
        {
            var world = new RecoveryWorld();
            var cursor = new ExecutionReadCursor("recovery-cancel");
            using (var cancelled = new CancellationTokenSource())
            {
                world.History.OnRead = read =>
                {
                    cancelled.Cancel();
                    return new ReadExecutionResult(ReadExecutionStatus.Scanning, new ExecutionReadProgress(RecoveryFacts.HistoryPin(), 0, 80, cursor));
                };
                Assert.Equal(ReconcileStatus.Cancelled, world.Subject().ReconcileExecution(Request(world), cancelled.Token).Status);
            }
            Assert.Contains(cursor, world.History.Released);
            Assert.Empty(world.Calls.Requests<BoundaryLossRequest>("RecordBoundaryLoss"));
            Assert.Empty(world.Calls.Requests<ProcessVideoRequest>("ProcessVideo"));
            Assert.False(world.Closing);
        }

        // [Constraint] the approved v1 ProducerLost content, field by field, against literal expectations: the
        //   independently computed GapId, the producer's source with an Optional per-run obligation, Optional, kind
        //   ProducerLost, stage "producer-lost", no times and the fixed diagnostic text.
        private static void AssertProducerLostGap(EvidenceGap gap, string expectedGapId, string at)
        {
            Assert.True(gap != null, at + ": no gap");
            Assert.True(gap.GapId == expectedGapId, at + " GapId " + gap.GapId);
            Assert.True(gap.Obligation != null && gap.Obligation.Source == EvidenceSourceKind.BrowserFrames && gap.Obligation.Requirement == EvidenceRequirement.Optional && !gap.Obligation.TriggerClass.HasValue, at + " obligation");
            Assert.True(gap.Requirement == EvidenceRequirement.Optional && gap.Kind == GapKind.ProducerLost, at + " requirement/kind");
            Assert.True(gap.Stage == "producer-lost" && gap.From == null && gap.To == null && gap.Diagnostics == "final producer reports unavailable", at + " stage/times/diagnostics");
        }

        // [Constraint] a killed host's execution runs the whole declared course once, in order, under the one Recovery
        //   grant this unit acquired with its own Holder: elect from established loss, close recording, adopt the one
        //   live Chrome root (recorded twice, adopted once) and retire the scope, record Cleanup Observed, retire the
        //   registered producer generation only, remove the frames, bind the handoff, process the job and record its
        //   scratch, retire only the unretired input, seal, publish, clean up, release; Settled with the publication.
        [Fact]
        public void ReconcileExecution_RunsTheWholeLaterWriterCourseInOrder_ForAKilledHost()
        {
            var world = new RecoveryWorld();
            ReconcileAnswer answer = world.Subject().ReconcileExecution(Request(world), CancellationToken.None);

            Assert.True(answer.Status == ReconcileStatus.Settled && answer.Pending.IsEmpty, answer.Status + ": " + string.Join(",", answer.Pending));
            Assert.Equal("namespace-1", answer.Publication.NamespaceName);
            Assert.Equal("Acquire,RecordBoundaryLoss,CloseCommandRecording,Register,Register,Retire,RecordRecoveredCleanup,"
                + "RetireProducer,RemoveExecutionFrames,BindHandoff,ProcessVideo,RecordCleanup,"
                + "RetireInputs,SealEvidenceSource,PublishReview,Release", Course(world));

            AcquireRequest acquire = world.Calls.Requests<AcquireRequest>("Acquire").Single();
            Assert.True(acquire.Holder == Holder && acquire.Purpose == GrantPurpose.Recovery && acquire.Binding.ExecutionId == RecoveryFacts.ExecutionId);
            ReadExecutionRequest read = world.Calls.Requests<ReadExecutionRequest>("ReadExecution").Single(r => r.Selection.Kind == ExecutionReadKind.Summary);
            Assert.Null(read.Expectation);
            Assert.All(world.Calls.Requests<ReadExecutionRequest>("ReadExecution").Where(r => r.Selection.Kind != ExecutionReadKind.Summary),
                r => Assert.Equal(RecoveryFacts.HistoryPin().TailDigest, r.Expectation.ExactPin.TailDigest));

            BoundaryLossRequest loss = world.Calls.Requests<BoundaryLossRequest>("RecordBoundaryLoss").Single();
            Assert.True(loss.RecoveryGrant.Epoch == RecoveryFacts.RecoveryEpoch && loss.Observed.UtcDisposition == Disposition.Observed && loss.Observed.UtcBefore == RecoveryFacts.Start && loss.Observed.ClockDomain == "");

            RegisterRequest[] registered = world.Calls.Requests<RegisterRequest>("Register");
            Assert.Equal(new[] { RecoveryFacts.ChromeRoot().Pid, RecoveryFacts.RuntimeHost().Pid }, registered.Select(r => r.Pid).ToArray());
            Assert.True(registered.All(r => r.Scope.ScopeId == "execution-1/recovery-7-1") && registered[0].ExpectedStartTime == RecoveryFacts.ChromeRoot().StartTime);
            Assert.Equal("execution-1/recovery-7-1", world.Calls.Requests<RetireOwnedRequest>("Retire").Single().Scope.ScopeId);
            LifecycleFact cleanup = world.Calls.Requests<LifecycleRequest>("RecordRecoveredCleanup").Single().Fact;
            Assert.True(cleanup.Kind == LifecycleFactKind.Cleanup && cleanup.Effect == ObservedEffect.Observed && cleanup.Identity == "recovered-cleanup:7:Observed");

            RetireProducerRequest retired = world.Calls.Requests<RetireProducerRequest>("RetireProducer").Single();
            Assert.Equal(2, retired.Producer.Generation);
            AssertProducerLostGap(Assert.Single(retired.FinalGaps), RecoveryFacts.ProducerLostGeneration2, "healthy retirement");

            HandoffRequest bound = world.Calls.Requests<HandoffRequest>("BindHandoff").Single();
            Assert.True(bound.TerminalIdentity == RecoveryFacts.TerminalId && bound.TemporaryFramesRemoved);
            CleanupRequest scratch = world.Calls.Requests<CleanupRequest>("RecordCleanup").Single();
            Assert.True(scratch.DutyId == "duty-scratch-1" && scratch.Outcome == CleanupOutcome.Removed);
            RetireInputsRequest inputs = world.Calls.Requests<RetireInputsRequest>("RetireInputs").Single();
            Assert.Equal(new[] { "frame-1" }, inputs.Inputs.Select(i => i.ItemId).ToArray());
            Assert.Equal(RecoveryFacts.ManifestDigest, world.Calls.Requests<PublishRequest>("PublishReview").Single().ManifestDigest);

            foreach (NeighbourCall call in world.Calls.All.Where(c => c.Operation != "Acquire"))
            {
                WriterGrant grant = GrantOf(call.Request);
                if (grant != null) Assert.True(grant.Epoch == RecoveryFacts.RecoveryEpoch && grant.Holder == Holder, call.Operation + " used another grant");
            }
        }

        // [Constraint] an execution whose record, producers, handoff and seal are already established repeats none of
        //   those writes and touches no process: only the reads, the Completed job's one input retirement (sent before
        //   any job processing), the idempotent publication and the release.
        [Fact]
        public void ReconcileExecution_RepeatsNoEstablishedStep_WhenOnlyPublicationRemains()
        {
            var world = new RecoveryWorld
            {
                Snapshot = RecoveryFacts.History(RecoveryFacts.Terminal(), new CommandRecordingClosure(10, null), RecoveryFacts.Participant(RecoveryFacts.ChromeRoot(), 2), RecoveryFacts.Cleanup(ObservedEffect.Observed, 11)),
                ProducerRetired = true,
                HandoffBound = true,
                JobDone = true,
                ScratchRecorded = true,
                Sealed = true,
            };
            world.Publication.OnPublish = r => new PublicationResult(PublicationStatus.Existing, RecoveryFacts.Publication(), null);
            ReconcileAnswer answer = world.Subject().ReconcileExecution(Request(world), CancellationToken.None);

            Assert.True(answer.Status == ReconcileStatus.Settled, answer.Status + ": " + string.Join(",", answer.Pending));
            Assert.Equal("Acquire,RetireInputs,PublishReview,Release", Course(world));
        }

        // [Constraint] the consumer course of the approved ProducerLost gap: a lost reply after the retirement was sent
        //   (Uncertain, the inventory still listing the producer Registered) stops the attempt owed; a new later writer
        //   (another instance and Recovery epoch) resends exactly the same single gap, the inventory answers Existing,
        //   and the course continues to the handoff; another generation of the producer gets a distinct gap.
        [Fact]
        public void RetireProducer_PresentsTheSameProducerLostGap_AcrossALostReplyAndALaterWriter()
        {
            var world = new RecoveryWorld();
            int sent = 0;
            world.Intake.OnRetire = r =>
            {
                sent++;
                if (sent == 1) return new ProducerAnswer(ProducerStatus.Uncertain, 0, EvidenceRefusal.None);
                world.ProducerRetired = true;
                return new ProducerAnswer(ProducerStatus.Existing, 0, EvidenceRefusal.None);
            };
            ReconcileAnswer lost = world.Subject().ReconcileExecution(Request(world), CancellationToken.None);
            Assert.True(lost.Status == ReconcileStatus.Pending && lost.Pending.SequenceEqual(new[] { ReconcilePending.UncertainCommit }), lost.Status + ": " + string.Join(",", lost.Pending));
            Assert.EndsWith("RetireProducer,Release", Course(world));

            world.Epoch = 8;
            world.Snapshot = RecoveryFacts.History(RecoveryFacts.Terminal(), new CommandRecordingClosure(10, null), RecoveryFacts.Cleanup(ObservedEffect.Observed, 11));
            ReconcileAnswer retry = world.Subject().ReconcileExecution(Request(world), CancellationToken.None);
            Assert.True(retry.Status == ReconcileStatus.Settled, retry.Status + ": " + string.Join(",", retry.Pending));

            RetireProducerRequest[] requests = world.Calls.Requests<RetireProducerRequest>("RetireProducer");
            Assert.Equal(2, requests.Length);
            Assert.Equal(new long[] { RecoveryFacts.RecoveryEpoch, 8 }, requests.Select(r => r.Grant.Epoch).ToArray());
            AssertProducerLostGap(Assert.Single(requests[0].FinalGaps), RecoveryFacts.ProducerLostGeneration2, "first sending");
            AssertProducerLostGap(Assert.Single(requests[1].FinalGaps), RecoveryFacts.ProducerLostGeneration2, "later writer's resend");
            Assert.Equal(1, world.Calls.Requests<HandoffRequest>("BindHandoff").Length);

            var generation3 = new RecoveryWorld { ProducerGeneration = 3 };
            generation3.Subject().ReconcileExecution(Request(generation3), CancellationToken.None);
            RetireProducerRequest other = generation3.Calls.Requests<RetireProducerRequest>("RetireProducer").Single();
            Assert.Equal(3, other.Producer.Generation);
            AssertProducerLostGap(Assert.Single(other.FinalGaps), RecoveryFacts.ProducerLostGeneration3, "generation 3");
            Assert.NotEqual(RecoveryFacts.ProducerLostGeneration2, other.FinalGaps[0].GapId);
        }

        // [Constraint] the first step that does not establish its fact stops the attempt with its mapped answer; the
        //   grant is still released, and nothing after that step runs (a lapse, a lost reply, a stale grant, a refusal,
        //   an owed handoff, a seal not ready, an incomplete publication); a pending job still lets the RetireInputs
        //   step read the inventory (no job is Completed, so none retires) and stops before the seal. A Failed
        //   publication is the durable finalization outcome and discharges; an unconfirmed release makes a finished
        //   attempt Pending.
        [Fact]
        public void ReconcileExecution_StopsAtTheFirstUnestablishedStep_AndStillReleases()
        {
            var rows = new[]
            {
                new { Name = "history lapsed", Setup = (Action<RecoveryWorld>)(w => w.History.OnRead = r => new ReadExecutionResult(ReadExecutionStatus.Expired, ReadUnavailableReason.None, RefusalExplanation.None)), Status = ReconcileStatus.Expired, Pending = new ReconcilePending[0], Last = "ReadExecution" },
                new { Name = "loss reply lost", Setup = (Action<RecoveryWorld>)(w => w.Recovery.OnBoundaryLoss = r => new BoundaryLossAnswer(BoundaryLossStatus.Uncertain, null, RefusalExplanation.None)), Status = ReconcileStatus.Pending, Pending = new[] { ReconcilePending.UncertainCommit }, Last = "RecordBoundaryLoss" },
                new { Name = "loss stale grant", Setup = (Action<RecoveryWorld>)(w => w.Recovery.OnBoundaryLoss = r => new BoundaryLossAnswer(BoundaryLossStatus.StaleAuthority, null, RefusalExplanation.None)), Status = ReconcileStatus.Busy, Pending = new ReconcilePending[0], Last = "RecordBoundaryLoss" },
                new { Name = "loss refused", Setup = (Action<RecoveryWorld>)(w => w.Recovery.OnBoundaryLoss = r => new BoundaryLossAnswer(BoundaryLossStatus.Refused, null, RefusalExplanation.Invalid)), Status = ReconcileStatus.Refused, Pending = new ReconcilePending[0], Last = "RecordBoundaryLoss" },
                new { Name = "closure reply lost", Setup = (Action<RecoveryWorld>)(w => w.Recovery.OnClose = r => new CloseRecordingAnswer(CloseRecordingStatus.Uncertain, null)), Status = ReconcileStatus.Pending, Pending = new[] { ReconcilePending.UncertainCommit }, Last = "CloseCommandRecording" },
                new { Name = "producer refused", Setup = (Action<RecoveryWorld>)(w => w.Intake.OnRetire = r => new ProducerAnswer(ProducerStatus.Refused, 0, EvidenceRefusal.Conflict)), Status = ReconcileStatus.Refused, Pending = new ReconcilePending[0], Last = "RetireProducer" },
                new { Name = "handoff owed", Setup = (Action<RecoveryWorld>)(w => w.Finalization.OnBind = r => new HandoffAnswer(HandoffStatus.Owed, null, HandoffOwedReason.ProducersNotRetired, EvidenceRefusal.None)), Status = ReconcileStatus.Pending, Pending = new[] { ReconcilePending.ReleaseOwed }, Last = "BindHandoff" },
                new { Name = "job pending", Setup = (Action<RecoveryWorld>)(w => w.Video.OnProcess = r => new VideoProcessingAnswer(VideoProcessingStatus.Pending, null, PendingReason.CpuBusy, null, null)), Status = ReconcileStatus.Pending, Pending = new[] { ReconcilePending.JobsPending }, Last = "ReadEvidence" },
                new { Name = "seal jobs", Setup = (Action<RecoveryWorld>)(w => w.Finalization.OnSeal = r => new SealAnswer(SealStatus.NotReady, null, ImmutableArray.Create(SealNotReadyReason.JobsNotTerminal), EvidenceRefusal.None)), Status = ReconcileStatus.Pending, Pending = new[] { ReconcilePending.JobsPending }, Last = "SealEvidenceSource" },
                new { Name = "seal payload", Setup = (Action<RecoveryWorld>)(w => w.Finalization.OnSeal = r => new SealAnswer(SealStatus.NotReady, null, ImmutableArray.Create(SealNotReadyReason.PayloadUnverified), EvidenceRefusal.None)), Status = ReconcileStatus.Pending, Pending = new[] { ReconcilePending.SealNotReady }, Last = "SealEvidenceSource" },
                new { Name = "publication incomplete", Setup = (Action<RecoveryWorld>)(w => w.Publication.OnPublish = r => new PublicationResult(PublicationStatus.Incomplete, null, null)), Status = ReconcileStatus.Pending, Pending = new[] { ReconcilePending.PublishIncomplete }, Last = "PublishReview" },
                new { Name = "publication failed", Setup = (Action<RecoveryWorld>)(w => w.Publication.OnPublish = r => new PublicationResult(PublicationStatus.Failed, null, new PublicationFailure(PublicationFailureReason.SourcePayloadLost, RecoveryFacts.ManifestDigest, 0, new PublishedFile("failure", 0, "failure-digest"), 1))), Status = ReconcileStatus.Settled, Pending = new ReconcilePending[0], Last = "ReadEvidence" },
                new { Name = "publication failed unrecorded", Setup = (Action<RecoveryWorld>)(w => w.Publication.OnPublish = r => new PublicationResult(PublicationStatus.Failed, null, null)), Status = ReconcileStatus.Unavailable, Pending = new ReconcilePending[0], Last = "PublishReview" },
                new { Name = "release unconfirmed", Setup = (Action<RecoveryWorld>)(w => w.NextRelease = AuthorityReleaseStatus.Owed), Status = ReconcileStatus.Pending, Pending = new[] { ReconcilePending.ReleaseOwed }, Last = "ReadEvidence" },
            };
            foreach (var row in rows)
            {
                var world = new RecoveryWorld();
                row.Setup(world);
                ReconcileAnswer answer = world.Subject().ReconcileExecution(Request(world), CancellationToken.None);
                string[] course = world.Calls.Operations;
                Assert.True(row.Status == answer.Status, row.Name + ": " + answer.Status);
                Assert.True(row.Pending.SequenceEqual(answer.Pending), row.Name + ": " + string.Join(",", answer.Pending));
                Assert.True(course[course.Length - 1] == "Release" && course[course.Length - 2] == row.Last, row.Name + ": " + string.Join(",", course));
            }

            var busy = new RecoveryWorld();
            busy.Authority.OnAcquire = r => new AcquireResult(AcquireStatus.Busy, null, AuthorityRefusal.None);
            ReconcileAnswer held = busy.Subject().ReconcileExecution(Request(busy), CancellationToken.None);
            Assert.True(held.Status == ReconcileStatus.Busy && Course(busy) == "Acquire", "busy: " + Course(busy));
        }

        private static VideoProcessingAnswer Answered(VideoProcessingStatus status)
        {
            return new VideoProcessingAnswer(status, null, status == VideoProcessingStatus.Pending ? PendingReason.CpuBusy : PendingReason.None, null, null);
        }

        private static string[] ProcessedJobs(RecoveryWorld world) { return world.Calls.Requests<ProcessVideoRequest>("ProcessVideo").Select(r => r.Job.JobId).ToArray(); }

        private static string[] RetiredJobs(RecoveryWorld world) { return world.Calls.Requests<RetireInputsRequest>("RetireInputs").Select(r => r.Job.JobId).ToArray(); }

        private static string Recorded(RecoveryWorld world) { return string.Join(",", world.Calls.Requests<CleanupRequest>("RecordCleanup").Select(r => r.DutyId + "=" + r.Outcome)); }

        private static string Describe(ReconcileAnswer answer) { return answer.Status + ": " + string.Join(",", answer.Pending); }

        // [Constraint] ProcessJobs: a job-local answer of the first job (Uncertain, Refused, Unavailable, Pending or
        //   Busy) never stops the job pass: both later healthy jobs are processed once each, in list order, complete,
        //   get their scratch recorded right after their answers and their inputs retired; the attempt then stops
        //   before the seal with the aggregate (an Uncertain job is JobsPending, never UncertainCommit). The twin with
        //   three healthy jobs settles and publishes.
        [Fact]
        public void ReconcileExecution_ProcessesEveryLaterJob_AfterAnEarlierJobAnswersJobLocally()
        {
            var rows = new[]
            {
                new { First = VideoProcessingStatus.Uncertain, Status = ReconcileStatus.Pending, Pending = new[] { ReconcilePending.JobsPending } },
                new { First = VideoProcessingStatus.Refused, Status = ReconcileStatus.Refused, Pending = new ReconcilePending[0] },
                new { First = VideoProcessingStatus.Unavailable, Status = ReconcileStatus.Unavailable, Pending = new ReconcilePending[0] },
                new { First = VideoProcessingStatus.Pending, Status = ReconcileStatus.Pending, Pending = new[] { ReconcilePending.JobsPending } },
                new { First = VideoProcessingStatus.Busy, Status = ReconcileStatus.Pending, Pending = new[] { ReconcilePending.JobsPending } },
            };
            foreach (var row in rows)
            {
                var world = new RecoveryWorld { JobCount = 3 };
                world.Video.OnProcess = r => RecoveryWorld.Number(r.Job) == 1 ? Answered(row.First) : world.Complete(r.Job);
                ReconcileAnswer answer = world.Subject().ReconcileExecution(Request(world), CancellationToken.None);
                Assert.True(answer.Status == row.Status && row.Pending.SequenceEqual(answer.Pending), row.First + ": " + Describe(answer));
                Assert.Equal(new[] { "job-1", "job-2", "job-3" }, ProcessedJobs(world));
                Assert.True(world.DispositionOf(1) == JobDisposition.Pending && world.DispositionOf(2) == JobDisposition.Completed && world.DispositionOf(3) == JobDisposition.Completed, row.First + ": dispositions");
                Assert.Equal("duty-scratch-2=Removed,duty-scratch-3=Removed", Recorded(world));
                Assert.Equal(new[] { "job-2", "job-3" }, RetiredJobs(world));
                Assert.EndsWith("ProcessVideo,RecordCleanup,ProcessVideo,RecordCleanup,RetireInputs,RetireInputs,Release", Course(world));
                Assert.True(world.Calls.Requests<ProcessVideoRequest>("ProcessVideo").All(r => r.Grant.Epoch == RecoveryFacts.RecoveryEpoch && SameCut(world, r.Cut)), row.First + ": grant or cut");
            }

            var healthy = new RecoveryWorld { JobCount = 3 };
            ReconcileAnswer settled = healthy.Subject().ReconcileExecution(Request(healthy), CancellationToken.None);
            Assert.True(settled.Status == ReconcileStatus.Settled && settled.Pending.IsEmpty, "healthy: " + Describe(settled));
            Assert.Equal(new[] { "job-1", "job-2", "job-3" }, ProcessedJobs(healthy));
            Assert.Equal(new[] { "job-1", "job-2", "job-3" }, RetiredJobs(healthy));
            Assert.Contains("RetireInputs,SealEvidenceSource,PublishReview", Course(healthy));
        }

        // [Constraint] ProcessJobs: every scratch outcome a Completed or Irrecoverable answer returned is recorded
        //   right after that answer, by a read made after its processing and before the next job's call, whatever an
        //   earlier or later job answered (Uncertain, Refused, Unavailable); a job-local answer that carries none
        //   records nothing. Unresolved: Pending while any job waits, else Unavailable, else Refused; JobsPending is
        //   owed whenever a job waits. A RecordCleanup the inventory refuses leaves only that duty owed (CleanupOwed):
        //   the next job's outcome is still recorded.
        [Fact]
        public void ReconcileExecution_RecordsEveryReturnedScratchOutcome_WhateverAnotherJobAnswered()
        {
            var world = new RecoveryWorld { JobCount = 5 };
            world.Video.OnProcess = r =>
            {
                switch (RecoveryWorld.Number(r.Job))
                {
                    case 1: return world.Complete(r.Job);
                    case 2: return Answered(VideoProcessingStatus.Uncertain);
                    case 3:
                        world.Settle(3, JobDisposition.Irrecoverable);
                        return new VideoProcessingAnswer(VideoProcessingStatus.Irrecoverable, null, PendingReason.None, "over-bound", CleanupOutcome.AlreadyAbsent);
                    case 4: return Answered(VideoProcessingStatus.Refused);
                    default: return Answered(VideoProcessingStatus.Unavailable);
                }
            };
            ReconcileAnswer answer = world.Subject().ReconcileExecution(Request(world), CancellationToken.None);
            Assert.True(answer.Status == ReconcileStatus.Pending && answer.Pending.SequenceEqual(new[] { ReconcilePending.JobsPending }), Describe(answer));
            Assert.Equal(new[] { "job-1", "job-2", "job-3", "job-4", "job-5" }, ProcessedJobs(world));
            Assert.Equal("duty-scratch-1=Removed,duty-scratch-3=AlreadyAbsent", Recorded(world));
            Assert.EndsWith("BindHandoff,ProcessVideo,RecordCleanup,ProcessVideo,ProcessVideo,RecordCleanup,ProcessVideo,ProcessVideo,RetireInputs,Release", Course(world));
            Assert.Equal(new[] { "job-1" }, RetiredJobs(world));

            var unavailable = new RecoveryWorld { JobCount = 3 };
            unavailable.Video.OnProcess = r => RecoveryWorld.Number(r.Job) == 1 ? Answered(VideoProcessingStatus.Refused) : RecoveryWorld.Number(r.Job) == 2 ? Answered(VideoProcessingStatus.Unavailable) : unavailable.Complete(r.Job);
            ReconcileAnswer unread = unavailable.Subject().ReconcileExecution(Request(unavailable), CancellationToken.None);
            Assert.True(unread.Status == ReconcileStatus.Unavailable && unread.Pending.IsEmpty, "unavailable: " + Describe(unread));
            Assert.Equal("duty-scratch-3=Removed", Recorded(unavailable));

            var refusedRecord = new RecoveryWorld { JobCount = 3 };
            refusedRecord.Video.OnProcess = r => RecoveryWorld.Number(r.Job) == 2 ? Answered(VideoProcessingStatus.Uncertain) : refusedRecord.Complete(r.Job);
            refusedRecord.Finalization.OnCleanup = r =>
            {
                if (r.DutyId == "duty-scratch-1") return new CleanupAnswer(CleanupStatus.Refused, EvidenceRefusal.Conflict);
                refusedRecord.RecordScratch(r);
                return new CleanupAnswer(CleanupStatus.Done, EvidenceRefusal.None);
            };
            ReconcileAnswer owed = refusedRecord.Subject().ReconcileExecution(Request(refusedRecord), CancellationToken.None);
            Assert.True(owed.Status == ReconcileStatus.Pending && owed.Pending.SequenceEqual(new[] { ReconcilePending.JobsPending, ReconcilePending.CleanupOwed }), "refused record: " + Describe(owed));
            Assert.Equal("duty-scratch-1=Removed,duty-scratch-3=Removed", Recorded(refusedRecord));
            Assert.True(!refusedRecord.ScratchRecordedFor(1) && refusedRecord.ScratchRecordedFor(3), "refused record: duties");
            Assert.Equal(new[] { "job-1", "job-3" }, RetiredJobs(refusedRecord));
        }

        // [Constraint] Unresolved: a refused job never ends a waiting sibling's work. With job 1 refused and job 2
        //   pending (CPU-paused), the attempt answers Pending(JobsPending), which keeps the shared worker
        //   (DispatchLoop: Pending with product work); the next attempt offers both again, job 2 completes and only
        //   then, with nothing waiting, the answer is Refused.
        [Fact]
        public void ReconcileExecution_KeepsAWaitingSiblingOwed_WhenAnotherJobIsRefused()
        {
            var world = new RecoveryWorld { JobCount = 2 };
            bool paused = true;
            world.Video.OnProcess = r => RecoveryWorld.Number(r.Job) == 1 ? Answered(VideoProcessingStatus.Refused) : paused ? Answered(VideoProcessingStatus.Pending) : world.Complete(r.Job);
            var subject = world.Subject();
            ReconcileAnswer waiting = subject.ReconcileExecution(Request(world), CancellationToken.None);
            Assert.True(waiting.Status == ReconcileStatus.Pending && waiting.Pending.SequenceEqual(new[] { ReconcilePending.JobsPending }), "waiting: " + Describe(waiting));

            paused = false;
            world.Calls.Clear();
            ReconcileAnswer refused = subject.ReconcileExecution(Request(world), CancellationToken.None);
            Assert.Equal(new[] { "job-1", "job-2" }, ProcessedJobs(world));
            Assert.True(refused.Status == ReconcileStatus.Refused && refused.Pending.IsEmpty, "refused: " + Describe(refused));
            Assert.True(world.DispositionOf(2) == JobDisposition.Completed && world.ScratchRecordedFor(2), "job 2 not completed");
            Assert.Equal(new[] { "job-2" }, RetiredJobs(world));
        }

        // [Constraint] RetireCompletedInputs: one Completed job's refused or uncertain retirement is its own: before
        //   the pass it neither blocks the next Completed job's retirement nor the pending job's processing, and after
        //   the pass the step is tried again and reported (Refused when nothing waits; Uncertain owes UncertainCommit
        //   and waits), never sealing.
        [Fact]
        public void ReconcileExecution_RetiresAndProcessesTheOtherJobs_WhenOneJobsRetirementIsNotEstablished()
        {
            var rows = new[]
            {
                new { Answer = RetireInputsStatus.Refused, Status = ReconcileStatus.Refused, Pending = new ReconcilePending[0] },
                new { Answer = RetireInputsStatus.Uncertain, Status = ReconcileStatus.Pending, Pending = new[] { ReconcilePending.UncertainCommit } },
            };
            foreach (var row in rows)
            {
                var world = new RecoveryWorld { JobCount = 3 };
                world.Settle(1, JobDisposition.Completed);
                world.Settle(2, JobDisposition.Completed);
                Func<RetireInputsRequest, RetireInputsAnswer> healthy = world.Jobs.OnRetireInputs;
                world.Jobs.OnRetireInputs = r => r.Job.JobId == "job-1" ? new RetireInputsAnswer(row.Answer, ImmutableArray<EvidenceReference>.Empty, ImmutableArray<EvidenceReference>.Empty, ImmutableArray<KeptInput>.Empty, EvidenceRefusal.Conflict) : healthy(r);
                ReconcileAnswer answer = world.Subject().ReconcileExecution(Request(world), CancellationToken.None);
                Assert.True(answer.Status == row.Status && row.Pending.SequenceEqual(answer.Pending), row.Answer + ": " + Describe(answer));
                Assert.Equal(new[] { "job-3" }, ProcessedJobs(world));
                Assert.Equal(new[] { "job-1", "job-2", "job-1", "job-3" }, RetiredJobs(world));
                Assert.EndsWith("RetireInputs,RetireInputs,Release", Course(world));
                Assert.False(world.Calls.Operations.Contains("SealEvidenceSource"), row.Answer + ": sealed");
            }
        }

        // [Constraint] ProcessJobs: a global answer stops the job pass at once with no further effect, while a scratch
        //   outcome an earlier job returned before the stop is already recorded: StaleAuthority (Busy), Expired or
        //   Cancelled from job 2 (job 1's outcome recorded); the cut lapsing or the caller withdrawing while job 1
        //   acted (its outcome and job 2 then never reached); a stale grant at job 1's RecordCleanup (Busy); and an
        //   unread or unusable job census (before any job) or recording read.
        [Fact]
        public void ReconcileExecution_StopsTheJobPassWithNoFurtherEffect_OnAGlobalAnswer()
        {
            var rows = new[]
            {
                new { Name = "stale grant", Second = VideoProcessingStatus.StaleAuthority, During = "", Status = ReconcileStatus.Busy, Processed = 2 },
                new { Name = "job lapsed", Second = VideoProcessingStatus.Expired, During = "", Status = ReconcileStatus.Expired, Processed = 2 },
                new { Name = "job withdrawn", Second = VideoProcessingStatus.Cancelled, During = "", Status = ReconcileStatus.Cancelled, Processed = 2 },
                new { Name = "cut lapsed during job 1", Second = VideoProcessingStatus.Completed, During = "lapse", Status = ReconcileStatus.Expired, Processed = 1 },
                new { Name = "caller withdrew during job 1", Second = VideoProcessingStatus.Completed, During = "cancel", Status = ReconcileStatus.Cancelled, Processed = 1 },
            };
            foreach (var row in rows)
            {
                using (var source = new CancellationTokenSource())
                {
                    var world = new RecoveryWorld { JobCount = 3 };
                    world.Video.OnProcess = r =>
                    {
                        if (RecoveryWorld.Number(r.Job) == 1)
                        {
                            if (row.During == "lapse") world.Clock.Advance(TimeSpan.FromSeconds(30));
                            if (row.During == "cancel") source.Cancel();
                            return world.Complete(r.Job);
                        }
                        return row.Second == VideoProcessingStatus.Completed ? world.Complete(r.Job) : Answered(row.Second);
                    };
                    ReconcileAnswer answer = world.Subject().ReconcileExecution(Request(world), source.Token);
                    Assert.True(answer.Status == row.Status && answer.Pending.IsEmpty, row.Name + ": " + Describe(answer));
                    Assert.Equal(new[] { "job-1", "job-2", "job-3" }.Take(row.Processed).ToArray(), ProcessedJobs(world));
                    Assert.EndsWith("ProcessVideo,Release", Course(world));
                    Assert.True(world.DispositionOf(3) == JobDisposition.Pending && world.ScratchRecordedFor(1) == (row.Processed == 2), row.Name + ": job 1 recorded " + world.ScratchRecordedFor(1));
                    Assert.Equal(row.Processed == 2 ? "duty-scratch-1=Removed" : "", Recorded(world));
                    Assert.False(world.Calls.Operations.Contains("RetireInputs"), row.Name + ": a further effect");
                    Assert.True(world.Held == null, row.Name + ": not released");
                }
            }

            var reads = new[]
            {
                new { Name = "census refused", Kind = EvidenceReadKind.JobsPage, Answer = new EvidenceAnswer(EvidenceReadStatus.Refused, null, null, null, SourceReadIssue.Invalid), Status = ReconcileStatus.Refused, Processed = 0 },
                new { Name = "census unusable", Kind = EvidenceReadKind.JobsPage, Answer = new EvidenceAnswer(EvidenceReadStatus.Ready, null, null, null, SourceReadIssue.None), Status = ReconcileStatus.Unavailable, Processed = 0 },
                new { Name = "recording read lapsed", Kind = EvidenceReadKind.JobCleanup, Answer = new EvidenceAnswer(EvidenceReadStatus.Expired, null, null, null, SourceReadIssue.None), Status = ReconcileStatus.Expired, Processed = 1 },
            };
            foreach (var row in reads)
            {
                var world = new RecoveryWorld { JobCount = 3 };
                world.Inventory.OnRead = r => world.HandoffBound && r.Selection.Kind == row.Kind ? row.Answer : world.CurrentInventory(r);
                ReconcileAnswer answer = world.Subject().ReconcileExecution(Request(world), CancellationToken.None);
                Assert.True(answer.Status == row.Status && answer.Pending.IsEmpty, row.Name + ": " + Describe(answer));
                Assert.Equal(row.Processed, ProcessedJobs(world).Length);
                Assert.EndsWith("Release", Course(world));
                Assert.Equal(row.Kind, world.Calls.Requests<ReadEvidenceRequest>("ReadEvidence").Last().Selection.Kind);
                Assert.Null(world.Held);
                Assert.False(world.Calls.Operations.Contains("RecordCleanup") || world.Calls.Operations.Contains("RetireInputs"), row.Name + ": a further effect");
            }

            var staleRecord = new RecoveryWorld { JobCount = 3 };
            staleRecord.Finalization.OnCleanup = r => new CleanupAnswer(CleanupStatus.StaleAuthority, EvidenceRefusal.None);
            ReconcileAnswer stale = staleRecord.Subject().ReconcileExecution(Request(staleRecord), CancellationToken.None);
            Assert.True(stale.Status == ReconcileStatus.Busy && stale.Pending.IsEmpty, "stale record: " + Describe(stale));
            Assert.Equal(new[] { "job-1" }, ProcessedJobs(staleRecord));
            Assert.EndsWith("ProcessVideo,RecordCleanup,Release", Course(staleRecord));
        }

        // [Constraint] ProcessJobs: an exception from a job's processing (a call that may still be acting) propagates
        //   unchanged and no later job is called, the grant is still released; the next attempt starts its job pass at
        //   that job, so it is resumed before the jobs listed ahead of it.
        [Fact]
        public void ReconcileExecution_PropagatesAnActingJobsException_AndResumesThatJobFirst()
        {
            var world = new RecoveryWorld { JobCount = 3 };
            var acting = new InvalidOperationException("storage call still acting");
            world.Video.OnProcess = r =>
            {
                int number = RecoveryWorld.Number(r.Job);
                if (number == 1) return Answered(VideoProcessingStatus.Pending);
                if (number == 2) throw acting;
                return world.Complete(r.Job);
            };
            var subject = world.Subject();
            InvalidOperationException thrown = Assert.Throws<InvalidOperationException>(() => subject.ReconcileExecution(Request(world), CancellationToken.None));
            Assert.Same(acting, thrown);
            Assert.Equal(new[] { "job-1", "job-2" }, ProcessedJobs(world));
            Assert.False(world.Calls.Operations.Contains("RecordCleanup"), Course(world));
            Assert.True(world.Held == null, "not released");

            world.Calls.Clear();
            world.Video.OnProcess = r => RecoveryWorld.Number(r.Job) == 1 ? Answered(VideoProcessingStatus.Pending) : world.Complete(r.Job);
            ReconcileAnswer resumed = subject.ReconcileExecution(Request(world), CancellationToken.None);
            Assert.True(resumed.Status == ReconcileStatus.Pending && resumed.Pending.SequenceEqual(new[] { ReconcilePending.JobsPending }), Describe(resumed));
            Assert.Equal(new[] { "job-2", "job-3", "job-1" }, ProcessedJobs(world));
        }

        // [Constraint] ProcessJobs Bound: a first job whose call spends the attempt's whole 30 s budget (and stays
        //   Uncertain) ends every pass before the next job; without a continuation each later attempt would spend its
        //   budget on that same job again. The next attempt, under its own cut, starts at the job the stopped pass
        //   reached, so the later jobs complete, and their scratch outcomes are recorded, before the budget-long job is
        //   tried again and spends that cut too. The attempt after that retires their inputs before calling the
        //   budget-long job, so it never keeps finished jobs' inputs on disk.
        [Fact]
        public void ReconcileExecution_ResumesAtTheJobItsLastPassStoppedAt_WhenTheFirstJobSpendsTheWholeBudget()
        {
            var world = new RecoveryWorld { JobCount = 3 };
            world.Inventory.OnRead = r => r.Cut.Lapsed(world.Clock.GetElapsedTime(r.Cut.EntryTimestamp)) ? new EvidenceAnswer(EvidenceReadStatus.Expired, null, null, null, SourceReadIssue.None) : world.CurrentInventory(r);
            world.Video.OnProcess = r =>
            {
                if (RecoveryWorld.Number(r.Job) != 1) return world.Complete(r.Job);
                world.Clock.Advance(TimeSpan.FromSeconds(30));
                return Answered(VideoProcessingStatus.Uncertain);
            };
            var subject = world.Subject();
            ReconcileAnswer spent = subject.ReconcileExecution(Request(world), CancellationToken.None);
            Assert.True(spent.Status == ReconcileStatus.Expired, Describe(spent));
            Assert.Equal(new[] { "job-1" }, ProcessedJobs(world));

            world.Calls.Clear();
            world.RequestCut = new MonotonicCut(world.Clock.GetTimestamp(), TimeSpan.FromSeconds(30));
            ReconcileAnswer next = subject.ReconcileExecution(Request(world), CancellationToken.None);
            Assert.Equal(new[] { "job-2", "job-3", "job-1" }, ProcessedJobs(world));
            Assert.True(next.Status == ReconcileStatus.Expired && world.DispositionOf(2) == JobDisposition.Completed && world.DispositionOf(3) == JobDisposition.Completed, Describe(next));
            Assert.Equal("duty-scratch-2=Removed,duty-scratch-3=Removed", Recorded(world));
            Assert.Empty(RetiredJobs(world));

            world.Calls.Clear();
            world.RequestCut = new MonotonicCut(world.Clock.GetTimestamp(), TimeSpan.FromSeconds(30));
            subject.ReconcileExecution(Request(world), CancellationToken.None);
            Assert.Equal(new[] { "job-2", "job-3" }, RetiredJobs(world));
            Assert.Contains("RetireInputs,RetireInputs,ProcessVideo", Course(world));
            Assert.Equal(new[] { "job-1" }, ProcessedJobs(world));
        }

        // [Constraint] ProcessJobs Bound across censuses: the held job keeps its position when a later census lists it
        //   under an alias spelling of its ExecutionId (ASCII case: the same execution as ExecutionBinding names it).
        //   The first job spends the whole budget and the held job is second, so the next pass starts at the held job
        //   (its siblings complete before the first job spends that cut) and every call carries the spelling the census
        //   listed. The match folds ASCII case of the ExecutionId only and keeps JobId exact: a job listed under
        //   another JobId spelling, or an ExecutionId differing only in non-ASCII case, is another job, so the pass
        //   starts again at the first job.
        [Fact]
        public void ReconcileExecution_KeepsTheHeldJobsPosition_WhenALaterCensusRespellsItsExecutionId()
        {
            var rows = new[]
            {
                new { Name = "alias", First = "execution-1", Later = "EXECUTION-1", SecondJobId = "job-2", Order = new[] { "job-2", "job-3", "job-1" } },
                new { Name = "alias with another JobId spelling", First = "execution-1", Later = "EXECUTION-1", SecondJobId = "JOB-2", Order = new[] { "job-1" } },
                new { Name = "non-ASCII case", First = "Éxecution-1", Later = "éxecution-1", SecondJobId = "job-2", Order = new[] { "job-1" } },
            };
            foreach (var row in rows)
            {
                var world = new RecoveryWorld { JobCount = 3, Listed = n => new JobRef(row.First, "job-" + n, "trigger-1", 4) };
                world.Inventory.OnRead = r => r.Cut.Lapsed(world.Clock.GetElapsedTime(r.Cut.EntryTimestamp)) ? new EvidenceAnswer(EvidenceReadStatus.Expired, null, null, null, SourceReadIssue.None) : world.CurrentInventory(r);
                world.Video.OnProcess = r =>
                {
                    if (RecoveryWorld.Number(r.Job) != 1) return world.Complete(r.Job);
                    world.Clock.Advance(TimeSpan.FromSeconds(30));
                    return Answered(VideoProcessingStatus.Uncertain);
                };
                var subject = world.Subject();
                ReconcileAnswer spent = subject.ReconcileExecution(Request(world), CancellationToken.None);
                Assert.True(spent.Status == ReconcileStatus.Expired, row.Name + ": " + Describe(spent));
                Assert.Equal(new[] { "job-1" }, ProcessedJobs(world));
                Assert.True(world.Calls.Requests<ProcessVideoRequest>("ProcessVideo").All(r => r.Job.ExecutionId == row.First), row.Name + ": first spelling");

                world.Calls.Clear();
                world.Listed = n => new JobRef(row.Later, n == 2 ? row.SecondJobId : "job-" + n, "trigger-1", 4);
                world.RequestCut = new MonotonicCut(world.Clock.GetTimestamp(), TimeSpan.FromSeconds(30));
                ReconcileAnswer next = subject.ReconcileExecution(Request(world), CancellationToken.None);
                Assert.True(next.Status == ReconcileStatus.Expired, row.Name + ": " + Describe(next));
                Assert.True(row.Order.SequenceEqual(ProcessedJobs(world)), row.Name + ": " + string.Join(",", ProcessedJobs(world)));
                Assert.True(world.Calls.Requests<ProcessVideoRequest>("ProcessVideo").All(r => r.Job.ExecutionId == row.Later), row.Name + ": the listed spelling was not carried");
            }
        }

        // [Constraint] RetireCompletedInputs: an answer that is global (StaleAuthority: Busy, Expired, Cancelled) stops
        //   the attempt at once, with the grant released: ahead of the job pass (jobs 1 and 2 already Completed, so no
        //   job is called, nothing is recorded and job 2's inputs are not sent) and after it (the pass completed both
        //   jobs, the seal never reached).
        [Fact]
        public void ReconcileExecution_StopsAtOnce_WhenARetirementAnswersGlobally()
        {
            var rows = new[]
            {
                new { Name = "stale grant", Answer = RetireInputsStatus.StaleAuthority, Status = ReconcileStatus.Busy },
                new { Name = "lapsed", Answer = RetireInputsStatus.Expired, Status = ReconcileStatus.Expired },
                new { Name = "withdrawn", Answer = RetireInputsStatus.Cancelled, Status = ReconcileStatus.Cancelled },
            };
            foreach (var row in rows)
            {
                var ahead = new RecoveryWorld { JobCount = 3 };
                ahead.Settle(1, JobDisposition.Completed);
                ahead.Settle(2, JobDisposition.Completed);
                ahead.Jobs.OnRetireInputs = r => new RetireInputsAnswer(row.Answer, ImmutableArray<EvidenceReference>.Empty, ImmutableArray<EvidenceReference>.Empty, ImmutableArray<KeptInput>.Empty, EvidenceRefusal.None);
                ReconcileAnswer before = ahead.Subject().ReconcileExecution(Request(ahead), CancellationToken.None);
                Assert.True(before.Status == row.Status && before.Pending.IsEmpty, row.Name + " ahead: " + Describe(before));
                Assert.Empty(ProcessedJobs(ahead));
                Assert.Equal(new[] { "job-1" }, RetiredJobs(ahead));
                Assert.EndsWith("BindHandoff,RetireInputs,Release", Course(ahead));
                Assert.True(ahead.Held == null, row.Name + " ahead: not released");

                var after = new RecoveryWorld { JobCount = 2 };
                after.Jobs.OnRetireInputs = ahead.Jobs.OnRetireInputs;
                ReconcileAnswer behind = after.Subject().ReconcileExecution(Request(after), CancellationToken.None);
                Assert.True(behind.Status == row.Status && behind.Pending.IsEmpty, row.Name + " after: " + Describe(behind));
                Assert.Equal(new[] { "job-1", "job-2" }, ProcessedJobs(after));
                Assert.Equal(new[] { "job-1" }, RetiredJobs(after));
                Assert.EndsWith("ProcessVideo,RecordCleanup,RetireInputs,Release", Course(after));
                Assert.False(after.Calls.Operations.Contains("SealEvidenceSource"), row.Name + " after: sealed");
                Assert.True(after.Held == null, row.Name + " after: not released");
            }
        }

        // [Constraint] RetireCompletedInputs ahead of the pass: its job-local answers are discarded and recomputed from
        //   a fresh read after the pass. Job 1 is already Completed and its retirement before the pass answers
        //   Uncertain, although the deletion landed; the later read lists its input deleted, so it is neither sent
        //   again nor reported as an UncertainCommit, and the attempt seals.
        [Fact]
        public void ReconcileExecution_ReportsNoLostRetirementReply_WhoseDeletionLanded()
        {
            var world = new RecoveryWorld { JobCount = 3 };
            world.Settle(1, JobDisposition.Completed);
            Func<RetireInputsRequest, RetireInputsAnswer> landing = world.Jobs.OnRetireInputs;
            world.Jobs.OnRetireInputs = r =>
            {
                RetireInputsAnswer landed = landing(r);
                return r.Job.JobId == "job-1" ? new RetireInputsAnswer(RetireInputsStatus.Uncertain, ImmutableArray<EvidenceReference>.Empty, ImmutableArray<EvidenceReference>.Empty, ImmutableArray<KeptInput>.Empty, EvidenceRefusal.None) : landed;
            };
            ReconcileAnswer answer = world.Subject().ReconcileExecution(Request(world), CancellationToken.None);
            Assert.True(answer.Status == ReconcileStatus.Settled && answer.Pending.IsEmpty, Describe(answer));
            Assert.Equal(new[] { "job-1", "job-2", "job-3" }, RetiredJobs(world));
            Assert.Contains("RetireInputs,SealEvidenceSource,PublishReview", Course(world));
        }

        // [Constraint] AuxiliaryCleanup after the seal: a stale grant is Busy, never CleanupOwed, and no call follows
        //   under the lost grant: a frame removal refused for a stale grant, and a scratch duty's ProcessVideo that
        //   answers StaleAuthority. Twins: any other refusal or an unavailable encoder still leaves only that duty
        //   Pending(CleanupOwed).
        [Fact]
        public void ReconcileExecution_AnswersBusyAfterTheSeal_WhenAuxiliaryCleanupFindsTheGrantStale()
        {
            var frames = new RecoveryWorld { HandoffBound = true, FramesDutyOpen = true };
            frames.Frames.OnRemove = r => new FrameCleanupAnswer(FrameCleanupStatus.Refused, 0, FrameCleanupRefusal.StaleGrant);
            ReconcileAnswer staleFrames = frames.Subject().ReconcileExecution(Request(frames), CancellationToken.None);
            Assert.True(staleFrames.Status == ReconcileStatus.Busy && staleFrames.Pending.IsEmpty, "frames: " + Describe(staleFrames));
            Assert.EndsWith("PublishReview,RemoveExecutionFrames,Release", Course(frames));
            Assert.True(frames.Held == null, "frames: not released");

            var scratch = new RecoveryWorld { JobDone = true };
            scratch.Video.OnProcess = r => Answered(VideoProcessingStatus.StaleAuthority);
            ReconcileAnswer staleScratch = scratch.Subject().ReconcileExecution(Request(scratch), CancellationToken.None);
            Assert.True(staleScratch.Status == ReconcileStatus.Busy && staleScratch.Pending.IsEmpty, "scratch: " + Describe(staleScratch));
            Assert.Equal(new[] { "job-1" }, ProcessedJobs(scratch));
            Assert.EndsWith("PublishReview,ProcessVideo,Release", Course(scratch));
            Assert.True(scratch.Held == null, "scratch: not released");

            var otherFrames = new RecoveryWorld { HandoffBound = true, FramesDutyOpen = true };
            otherFrames.Frames.OnRemove = r => new FrameCleanupAnswer(FrameCleanupStatus.Refused, 0, FrameCleanupRefusal.LiveGrant);
            ReconcileAnswer owedFrames = otherFrames.Subject().ReconcileExecution(Request(otherFrames), CancellationToken.None);
            Assert.True(owedFrames.Status == ReconcileStatus.Pending && owedFrames.Pending.SequenceEqual(new[] { ReconcilePending.CleanupOwed }), "other frames: " + Describe(owedFrames));

            var unavailable = new RecoveryWorld { JobDone = true };
            unavailable.Video.OnProcess = r => Answered(VideoProcessingStatus.Unavailable);
            ReconcileAnswer owedScratch = unavailable.Subject().ReconcileExecution(Request(unavailable), CancellationToken.None);
            Assert.True(owedScratch.Status == ReconcileStatus.Pending && owedScratch.Pending.SequenceEqual(new[] { ReconcilePending.CleanupOwed }), "unavailable scratch: " + Describe(owedScratch));
        }

        // [Constraint] RetireInputs after the job pass: a Completed job's inputs are sent for retirement while its
        //   sibling stays unresolved (Uncertain), then the attempt stops before the seal. Which inputs go is the
        //   inventory's retention decision, scripted here by its rule (an input a non-terminal job still references is
        //   kept, PinnedByNonTerminalJob): over distinct inputs the input is retired; over an input shared with the
        //   pending sibling the caller still sends it unfiltered and accepts the Partial answer, the input kept.
        [Fact]
        public void ReconcileExecution_RetiresACompletedJobsInputs_WhileAStuckSiblingStaysUnresolved()
        {
            foreach (bool shared in new[] { false, true })
            {
                var world = new RecoveryWorld { JobCount = 2 };
                if (shared) world.FramesOf = n => n == 1 ? new[] { "frame-1", "frame-2" } : new[] { "frame-1", "input-2" };
                world.Video.OnProcess = r => RecoveryWorld.Number(r.Job) == 1 ? Answered(VideoProcessingStatus.Uncertain) : world.Complete(r.Job);
                world.Jobs.OnRetireInputs = r =>
                {
                    var kept = r.Inputs.Where(i => Enumerable.Range(1, world.JobCount).Any(n => world.DispositionOf(n) == JobDisposition.Pending && world.FramesOf(n).Contains(i.ItemId))).ToImmutableArray();
                    var retired = r.Inputs.Where(i => !kept.Contains(i)).ToImmutableArray();
                    return new RetireInputsAnswer(kept.IsEmpty ? RetireInputsStatus.Retired : RetireInputsStatus.Partial, retired, ImmutableArray<EvidenceReference>.Empty, kept.Select(i => new KeptInput(i, KeepReason.PinnedByNonTerminalJob)).ToImmutableArray(), EvidenceRefusal.None);
                };
                ReconcileAnswer answer = world.Subject().ReconcileExecution(Request(world), CancellationToken.None);
                Assert.True(answer.Status == ReconcileStatus.Pending && answer.Pending.SequenceEqual(new[] { ReconcilePending.JobsPending }), shared + ": " + Describe(answer));
                RetireInputsRequest request = world.Calls.Requests<RetireInputsRequest>("RetireInputs").Single();
                Assert.True(request.Job.JobId == "job-2" && request.VerifiedOutput.ItemId == "output-2", shared + ": retired job");
                Assert.Equal(shared ? new[] { "frame-1", "input-2" } : new[] { "input-2" }, request.Inputs.Select(i => i.ItemId).ToArray());
                Assert.EndsWith("RetireInputs,Release", Course(world));
            }
        }

        // [Constraint] repeated censuses against the encoder's declared course (Root F3 ruling): job 1 is encoded once,
        //   its finalized candidate retained, and later calls only recheck its unfinished qualification (Uncertain
        //   twice, then Completed); job 2's output is positively over its bound and recorded Irrecoverable by the
        //   encoder, so it is never processed again; job 3 completes at once. Each attempt hands job 1 the exact
        //   listed job, and only its completion records its scratch, so the third census settles and publishes.
        [Fact]
        public void ReconcileExecution_SettlesAcrossCensuses_WithoutReencodingARetainedCandidate()
        {
            var world = new RecoveryWorld { JobCount = 3 };
            int encodes = 0, rechecks = 0;
            world.Video.OnProcess = r =>
            {
                switch (RecoveryWorld.Number(r.Job))
                {
                    case 1:
                        if (encodes == 0) encodes++;
                        else rechecks++;
                        return rechecks < 2 ? Answered(VideoProcessingStatus.Uncertain) : world.Complete(r.Job);
                    case 2:
                        world.Settle(2, JobDisposition.Irrecoverable);
                        return new VideoProcessingAnswer(VideoProcessingStatus.Irrecoverable, null, PendingReason.None, "output over its bound", CleanupOutcome.Removed);
                    default: return world.Complete(r.Job);
                }
            };
            var subject = world.Subject();
            ReconcileAnswer first = subject.ReconcileExecution(Request(world), CancellationToken.None);
            Assert.True(first.Status == ReconcileStatus.Pending && first.Pending.SequenceEqual(new[] { ReconcilePending.JobsPending }), "first: " + Describe(first));
            Assert.Equal(new[] { "job-1", "job-2", "job-3" }, ProcessedJobs(world));
            Assert.Equal("duty-scratch-2=Removed,duty-scratch-3=Removed", Recorded(world));

            ReconcileAnswer second = subject.ReconcileExecution(Request(world), CancellationToken.None);
            Assert.True(second.Status == ReconcileStatus.Pending, "second: " + Describe(second));
            ReconcileAnswer third = subject.ReconcileExecution(Request(world), CancellationToken.None);
            Assert.True(third.Status == ReconcileStatus.Settled && third.Publication != null, "third: " + Describe(third));

            Assert.Equal(new[] { "job-1", "job-2", "job-3", "job-1", "job-1" }, ProcessedJobs(world));
            Assert.True(encodes == 1 && rechecks == 2, "encodes " + encodes + ", rechecks " + rechecks);
            JobRef listed = RecoveryFacts.Job(1);
            Assert.True(world.Calls.Requests<ProcessVideoRequest>("ProcessVideo").Where(r => r.Job.JobId == "job-1").All(r => r.Job.ExecutionId == listed.ExecutionId && r.Job.TriggerId == listed.TriggerId && r.Job.AcceptedRevision == listed.AcceptedRevision), "job 1 was not the listed job");
            Assert.Equal("duty-scratch-2=Removed,duty-scratch-3=Removed,duty-scratch-1=Removed", Recorded(world));
            Assert.Equal(JobDisposition.Irrecoverable, world.DispositionOf(2));
        }

        // [Constraint] Cleanup is recorded Observed only when every recorded participant was established exited; a
        //   refused adoption or a retirement still owed records Unknown and stops owed before any inventory step (an
        //   owed retirement is retried on exit under its own cut); no recorded participant records Observed without
        //   adopting anything; a reused PID with another start time is a different participant.
        [Fact]
        public void ReconcileExecution_RecordsCleanupObserved_OnlyWhenEveryParticipantIsEstablishedExited()
        {
            var refused = new RecoveryWorld();
            refused.Processes.OnRegister = r => new RegisterResult(RegisterStatus.Refused, null, OwnedRefusal.AcquisitionBusy);
            var retireOwed = new RecoveryWorld();
            retireOwed.Processes.OnRetire = r => new RetireOwnedResult(RetireOwnedStatus.Owed, ImmutableArray.Create(new ProcessRef(5100, RecoveryFacts.ChromeRoot().StartTime, r.Scope)));
            foreach (RecoveryWorld world in new[] { refused, retireOwed })
            {
                ReconcileAnswer answer = world.Subject().ReconcileExecution(Request(world), CancellationToken.None);
                LifecycleFact fact = world.Calls.Requests<LifecycleRequest>("RecordRecoveredCleanup").Single().Fact;
                Assert.True(fact.Effect == ObservedEffect.Unknown && fact.Identity == "recovered-cleanup:7:Unknown", "recorded " + fact.Effect);
                Assert.True(answer.Status == ReconcileStatus.Pending && answer.Pending.SequenceEqual(new[] { ReconcilePending.ReleaseOwed }), answer.Status + ": " + string.Join(",", answer.Pending));
                Assert.EndsWith(world == retireOwed ? "RecordRecoveredCleanup,Retire,Release" : "RecordRecoveredCleanup,Release", Course(world));
            }

            var none = new RecoveryWorld { Snapshot = RecoveryFacts.History(null, null) };
            ReconcileAnswer settled = none.Subject().ReconcileExecution(Request(none), CancellationToken.None);
            Assert.Equal(ObservedEffect.Observed, none.Calls.Requests<LifecycleRequest>("RecordRecoveredCleanup").Single().Fact.Effect);
            Assert.True(settled.Status == ReconcileStatus.Settled && !none.Calls.Operations.Contains("Register") && !none.Calls.Operations.Contains("Retire"), Course(none));

            var reused = new RecoveryWorld
            {
                Snapshot = RecoveryFacts.History(null, null, RecoveryFacts.Participant(RecoveryFacts.ChromeRoot(), 2), RecoveryFacts.Participant(new ParticipantIdentity(RecoveryFacts.ChromeRoot().Pid, RecoveryFacts.ChromeRoot().StartTime.AddMinutes(2), "BrowserMember"), 3)),
            };
            reused.Subject().ReconcileExecution(Request(reused), CancellationToken.None);
            RegisterRequest[] both = reused.Calls.Requests<RegisterRequest>("Register");
            Assert.True(both.Length == 2 && both[0].ExpectedStartTime != both[1].ExpectedStartTime && both.All(r => r.Pid == RecoveryFacts.ChromeRoot().Pid), "a reused PID with another start time was skipped: " + both.Length);
        }

        [Fact]
        public void ReconcileExecution_DoesNotAdoptAProcess_OnlyAssociatedWithABoundaryObservation()
        {
            var process = new ParticipantIdentity(7002, RecoveryFacts.Start.AddMinutes(-2), "BrowserMember");
            var loss = new LifecycleFact("loss:1", LifecycleFactKind.BoundaryObservation, BoundaryKind.Chrome,
                BoundaryObservationKind.StopObserved, ObservedEffect.None, TerminalDeliveryStanding.None, null,
                process, null, null, null, null, OwnClosureScope.None, null, new ObservedSession("session-1", 3), null, 2);
            var world = new RecoveryWorld { Snapshot = RecoveryFacts.History(null, null, loss) };

            ReconcileAnswer answer = world.Subject().ReconcileExecution(Request(world), CancellationToken.None);

            Assert.Equal(ReconcileStatus.Settled, answer.Status);
            Assert.Empty(world.Calls.Requests<RegisterRequest>("Register"));
            Assert.Empty(world.Calls.Requests<RetireOwnedRequest>("Retire"));
            Assert.Equal(ObservedEffect.Observed, world.Calls.Requests<LifecycleRequest>("RecordRecoveredCleanup").Single().Fact.Effect);
        }

        // [Constraint] a Register refused because the adoption scope is already retired (a retry under a reused grant)
        //   is never counted exited: Unknown is recorded and the attempt stops Pending(ReleaseOwed), but Retire is
        //   still called on that same scope so its earlier retirement keeps terminating and releasing.
        [Fact]
        public void ReconcileExecution_RetiresARetiredScopeAgain_WithoutCountingItsParticipantExited()
        {
            var world = new RecoveryWorld();
            world.Processes.OnRegister = r => r.Pid == RecoveryFacts.ChromeRoot().Pid
                ? new RegisterResult(RegisterStatus.Refused, null, OwnedRefusal.RetiredScope)
                : new RegisterResult(RegisterStatus.AlreadyExited, null, OwnedRefusal.None);
            ReconcileAnswer answer = world.Subject().ReconcileExecution(Request(world), CancellationToken.None);
            LifecycleFact fact = world.Calls.Requests<LifecycleRequest>("RecordRecoveredCleanup").Single().Fact;
            Assert.True(fact.Effect == ObservedEffect.Unknown, "recorded " + fact.Effect);
            Assert.True(answer.Status == ReconcileStatus.Pending && answer.Pending.SequenceEqual(new[] { ReconcilePending.ReleaseOwed }), answer.Status + ": " + string.Join(",", answer.Pending));
            Assert.Equal("execution-1/recovery-7-1", world.Calls.Requests<RetireOwnedRequest>("Retire").Single().Scope.ScopeId);
            Assert.EndsWith("Register,Register,Retire,RecordRecoveredCleanup,Release", Course(world));
        }

        // [Constraint] an observation time whose second UTC reading is earlier than its first is recorded Unavailable,
        //   never as an Observed interval.
        [Fact]
        public void ReconcileExecution_RecordsAnInvertedUtcBracket_AsUnavailable()
        {
            var world = new RecoveryWorld { SubjectClock = new BackwardClock(RecoveryFacts.Start) };
            world.Subject().ReconcileExecution(Request(world), CancellationToken.None);
            BoundaryLossRequest loss = world.Calls.Requests<BoundaryLossRequest>("RecordBoundaryLoss").Single();
            Assert.Equal(Disposition.Unavailable, loss.Observed.UtcDisposition);
        }

        private sealed class BackwardClock : TimeProvider
        {
            private DateTimeOffset _next;
            internal BackwardClock(DateTimeOffset start) { _next = start; }
            public override DateTimeOffset GetUtcNow() { DateTimeOffset now = _next; _next = _next.AddSeconds(-1); return now; }
        }

        // [Constraint] auxiliary cleanup never stops the course: an open temporary-frame duty whose removal is
        //   Incomplete is recorded Remaining and reported Pending(CleanupOwed); removal Removed closes it and settles.
        [Fact]
        public void ReconcileExecution_KeepsAuxiliaryCleanupOwed_WithoutStoppingTheCourse()
        {
            var incomplete = new RecoveryWorld { FramesDutyOpen = true };
            int removals = 0;
            incomplete.Frames.OnRemove = r => ++removals == 1 ? new FrameCleanupAnswer(FrameCleanupStatus.Removed, 0, FrameCleanupRefusal.None) : new FrameCleanupAnswer(FrameCleanupStatus.Incomplete, 3, FrameCleanupRefusal.None);
            ReconcileAnswer owed = incomplete.Subject().ReconcileExecution(Request(incomplete), CancellationToken.None);
            Assert.True(owed.Status == ReconcileStatus.Pending && owed.Pending.SequenceEqual(new[] { ReconcilePending.CleanupOwed }), owed.Status + ": " + string.Join(",", owed.Pending));
            CleanupRequest frames = incomplete.Calls.Requests<CleanupRequest>("RecordCleanup").Single(c => c.DutyId == "duty-frames-1");
            Assert.Equal(CleanupOutcome.Remaining, frames.Outcome);
            Assert.EndsWith("RemoveExecutionFrames,RecordCleanup,Release", Course(incomplete));

            var removed = new RecoveryWorld { FramesDutyOpen = true };
            removed.Finalization.OnCleanup = r => { if (r.DutyId == "duty-frames-1") removed.FramesDutyOpen = false; else removed.ScratchRecorded = true; return new CleanupAnswer(CleanupStatus.Done, EvidenceRefusal.None); };
            ReconcileAnswer settled = removed.Subject().ReconcileExecution(Request(removed), CancellationToken.None);
            Assert.True(settled.Status == ReconcileStatus.Settled, settled.Status + ": " + string.Join(",", settled.Pending));
            Assert.Equal(CleanupOutcome.Removed, removed.Calls.Requests<CleanupRequest>("RecordCleanup").Single(c => c.DutyId == "duty-frames-1").Outcome);
        }

        // [Constraint] temporary frames never block the handoff: removal Incomplete, Unfinished or Unavailable binds it
        //   with TemporaryFramesRemoved false (so the inventory records the duty) and the course continues; only
        //   Removed or AlreadyAbsent binds with true.
        [Fact]
        public void ReconcileExecution_BindsTheHandoff_WithFramesRemovedOnlyWhenRemovalWasEstablished()
        {
            var rows = new[]
            {
                new { Removal = FrameCleanupStatus.Removed, Removed = true },
                new { Removal = FrameCleanupStatus.AlreadyAbsent, Removed = true },
                new { Removal = FrameCleanupStatus.Incomplete, Removed = false },
                new { Removal = FrameCleanupStatus.Unfinished, Removed = false },
                new { Removal = FrameCleanupStatus.Unavailable, Removed = false },
            };
            foreach (var row in rows)
            {
                var world = new RecoveryWorld();
                world.Frames.OnRemove = r => new FrameCleanupAnswer(row.Removal, row.Removed ? 0 : 2, FrameCleanupRefusal.None);
                ReconcileAnswer answer = world.Subject().ReconcileExecution(Request(world), CancellationToken.None);
                Assert.True(world.Calls.Requests<HandoffRequest>("BindHandoff").Single().TemporaryFramesRemoved == row.Removed, row.Removal + " bound with the wrong flag");
                Assert.True(answer.Status == ReconcileStatus.Settled && world.Calls.Operations.Contains("PublishReview"), row.Removal + ": " + answer.Status);
            }
        }

        // [Constraint] no activation to reconcile (the record reads Absent) settles with nothing written: only the
        //   acquisition, the read and the release; a revision with no activation that holds a terminal is inconsistent
        //   and Unavailable, also with nothing written.
        [Fact]
        public void ReconcileExecution_SettlesWithNothingWritten_WhenTheRecordIsAbsent()
        {
            var world = new RecoveryWorld();
            world.History.OnRead = r => new ReadExecutionResult(ReadExecutionStatus.ExecutionAbsent, ReadUnavailableReason.None, RefusalExplanation.None);
            ReconcileAnswer answer = world.Subject().ReconcileExecution(Request(world), CancellationToken.None);
            Assert.True(answer.Status == ReconcileStatus.Settled && Course(world) == "Acquire,Release", Course(world));

            var inconsistent = new RecoveryWorld();
            inconsistent.History.OnRead = r => RecoveryFacts.ReadHistory(r, new RecoveryHistoryCase(null, 3, ImmutableArray<CommandFact>.Empty, ImmutableArray<LifecycleFact>.Empty, RecoveryFacts.Terminal(), null));
            ReconcileAnswer unread = inconsistent.Subject().ReconcileExecution(Request(inconsistent), CancellationToken.None);
            Assert.True(unread.Status == ReconcileStatus.Unavailable && Course(inconsistent) == "Acquire,Release", "inconsistent: " + unread.Status + " " + Course(inconsistent));

            foreach (string only in new[] { "closure", "command", "event" })
            {
                var single = new RecoveryWorld();
                var commands = only == "command" ? ImmutableArray.Create(new CommandFact(null, default(CommandStage), null, null, default(UncertaintyKind), null, default(ContinuationKind), 0, 2)) : ImmutableArray<CommandFact>.Empty;
                var events = only == "event" ? ImmutableArray.Create(RecoveryFacts.Cleanup(ObservedEffect.Unknown, 2)) : ImmutableArray<LifecycleFact>.Empty;
                single.History.OnRead = r => RecoveryFacts.ReadHistory(r, new RecoveryHistoryCase(null, 3, commands, events, null, only == "closure" ? new CommandRecordingClosure(2, null) : null));
                ReconcileAnswer singleAnswer = single.Subject().ReconcileExecution(Request(single), CancellationToken.None);
                Assert.True(singleAnswer.Status == ReconcileStatus.Unavailable && Course(single) == "Acquire,Release", only + "-only: " + singleAnswer.Status + " " + Course(single));
            }

        }

        // [Constraint] every neighbour call of the attempt carries the caller's own token and the request's cut; the
        //   release, owned cleanup, instead gets its own fresh 5 s cut stamped when it starts and no caller token.
        [Fact]
        public void ReconcileExecution_ForwardsTheCallersTokenAndCut_ToEveryNeighbourCall()
        {
            using (var source = new CancellationTokenSource())
            {
                var world = new RecoveryWorld { FramesDutyOpen = true };
                world.Finalization.OnCleanup = r => { if (r.DutyId == "duty-frames-1") world.FramesDutyOpen = false; else world.ScratchRecorded = true; return new CleanupAnswer(CleanupStatus.Done, EvidenceRefusal.None); };
                world.Subject().ReconcileExecution(Request(world), source.Token);
                Assert.True(world.Calls.All.Count >= 22, Course(world));
                foreach (NeighbourCall call in world.Calls.All)
                {
                    if (call.Operation == "Release") continue;
                    Assert.True(call.Token == source.Token, call.Operation + " dropped the token");
                    Assert.True(SameCut(world, CutOf(call.Request)), call.Operation + " passed another cut");
                }
                NeighbourCall release = world.Calls.All.Single(c => c.Operation == "Release");
                MonotonicCut releaseCut = ((ReleaseRequest)release.Request).Cut;
                Assert.True(!release.Token.CanBeCanceled && releaseCut.Bound == TimeSpan.FromSeconds(5) && releaseCut.EntryTimestamp >= world.RequestCut.EntryTimestamp, "release cut or token");
            }
        }

        // [Constraint] release is owned cleanup: after an attempt whose cut lapsed (the clock passes the request's 30 s
        //   while the history read acts, which answers Expired), the release still runs under its own fresh cut and the
        //   scripted authority, which refuses a lapsed cut as the real one does, answers Released; nothing is owed.
        [Fact]
        public void ReconcileExecution_StillReleases_AfterTheAttemptsCutLapsed()
        {
            var world = new RecoveryWorld();
            world.History.OnRead = r => { world.Clock.Advance(TimeSpan.FromSeconds(31)); return new ReadExecutionResult(ReadExecutionStatus.Expired, ReadUnavailableReason.None, RefusalExplanation.None); };
            ReconcileAnswer answer = world.Subject().ReconcileExecution(Request(world), CancellationToken.None);
            Assert.True(answer.Status == ReconcileStatus.Expired && answer.Pending.IsEmpty, answer.Status + ": " + string.Join(",", answer.Pending));
            Assert.Equal("Acquire,Release", Course(world));
            Assert.True(world.RequestCut.Lapsed(world.Clock.GetElapsedTime(world.RequestCut.EntryTimestamp)), "the attempt's cut did not lapse");
        }

        // [Constraint] a withdrawal mid-attempt (the history read answers Cancelled after the caller withdrew) still
        //   releases, under a token the caller cannot withdraw; the public answer stays Cancelled with nothing owed.
        [Fact]
        public void ReconcileExecution_StillReleases_AfterTheCallerWithdrew()
        {
            using (var source = new CancellationTokenSource())
            {
                var world = new RecoveryWorld();
                world.History.OnRead = r => { source.Cancel(); return new ReadExecutionResult(ReadExecutionStatus.Cancelled, ReadUnavailableReason.None, RefusalExplanation.None); };
                ReconcileAnswer answer = world.Subject().ReconcileExecution(Request(world), source.Token);
                Assert.True(answer.Status == ReconcileStatus.Cancelled && answer.Pending.IsEmpty, answer.Status + ": " + string.Join(",", answer.Pending));
                NeighbourCall release = world.Calls.All.Single(c => c.Operation == "Release");
                Assert.False(release.Token.IsCancellationRequested);
                Assert.True(world.Held == null, "the grant was not released");
            }
        }

        // [Constraint] an unconfirmed release keeps the exact grant: the next attempt releases that same grant again
        //   before acquiring (the authority answers Busy while a release closes), stays Pending(ReleaseOwed) and
        //   acquires nothing while it is still unconfirmed, and acquires anew only after Released.
        [Fact]
        public void ReconcileExecution_ReleasesTheRetainedGrant_BeforeAcquiringAgain()
        {
            var world = new RecoveryWorld { NextRelease = AuthorityReleaseStatus.Owed };
            var subject = world.Subject();
            var holder = new LaterWriterReconciliationHolder(world);
            ReconcileAnswer first = holder.Run(subject);
            Assert.True(first.Status == ReconcileStatus.Pending && first.Pending.SequenceEqual(new[] { ReconcilePending.ReleaseOwed }), first.Status + ": " + string.Join(",", first.Pending));
            WriterGrant held = world.Calls.Requests<ReleaseRequest>("Release").Single().Grant;
            Assert.Equal(AcquireStatus.Busy, world.AcquireAnswer(new AcquireRequest(RecoveryFacts.Binding(), "another", GrantPurpose.Recovery, world.RequestCut)).Status);

            world.NextRelease = AuthorityReleaseStatus.Retained;
            ReconcileAnswer stillOwed = holder.Run(subject);
            Assert.True(stillOwed.Status == ReconcileStatus.Pending && stillOwed.Pending.SequenceEqual(new[] { ReconcilePending.ReleaseOwed }), "retained again: " + stillOwed.Status);
            Assert.Equal(new[] { "Release" }, holder.Course);

            ReconcileAnswer drained = holder.Run(subject);
            Assert.True(drained.Status == ReconcileStatus.Settled, "after release: " + drained.Status + " " + string.Join(",", drained.Pending));
            Assert.Equal("Release,Acquire", string.Join(",", holder.Course.Take(2)));
            Assert.Same(held, world.Calls.Requests<ReleaseRequest>("Release").Skip(1).First().Grant);
        }

        // [Constraint] an absent history settles nothing while the grant's release is unconfirmed:
        //   Pending(ReleaseOwed).
        [Fact]
        public void ReconcileExecution_IsNeverSettled_WhileTheReleaseIsOwed()
        {
            var world = new RecoveryWorld { NextRelease = AuthorityReleaseStatus.Owed };
            world.History.OnRead = r => new ReadExecutionResult(ReadExecutionStatus.ExecutionAbsent, ReadUnavailableReason.None, RefusalExplanation.None);
            ReconcileAnswer answer = world.Subject().ReconcileExecution(Request(world), CancellationToken.None);
            Assert.True(answer.Status == ReconcileStatus.Pending && answer.Pending.SequenceEqual(new[] { ReconcilePending.ReleaseOwed }), answer.Status + ": " + string.Join(",", answer.Pending));
        }

        // [Constraint] an exceptional exit still retires the retained scope and releases the grant, under their own
        //   cuts, and the primary failure propagates unchanged.
        [Fact]
        public void ReconcileExecution_CleansUpRetainedOwnership_OnAnExceptionalExit()
        {
            var world = new RecoveryWorld();
            int retires = 0;
            world.Processes.OnRetire = r => new RetireOwnedResult(++retires == 1 ? RetireOwnedStatus.Owed : RetireOwnedStatus.Retired, ImmutableArray<ProcessRef>.Empty);
            var primary = new InvalidOperationException("record failed");
            world.Recovery.OnCleanup = r => { throw primary; };
            InvalidOperationException thrown = Assert.Throws<InvalidOperationException>(() => world.Subject().ReconcileExecution(Request(world), CancellationToken.None));
            Assert.Same(primary, thrown);
            Assert.EndsWith("Retire,RecordRecoveredCleanup,Retire,Release", Course(world));
            RetireOwnedRequest[] retired = world.Calls.Requests<RetireOwnedRequest>("Retire");
            Assert.True(retired.Length == 2 && retired[1].Scope.ScopeId == retired[0].Scope.ScopeId && retired[1].Cut.Bound == TimeSpan.FromSeconds(5), "scope cleanup");
            Assert.True(world.Held == null, "the grant was not released");
        }

        // [Constraint] an adoption interrupted with its retirement owed keeps that scope: a later writer (epoch 8)
        //   first drains the old cohort to Retired, then acquires and adopts into a new scope, never reopening the old
        //   one.
        [Fact]
        public void ReconcileExecution_DrainsAnInterruptedAdoption_BeforeANewCohortUnderALaterEpoch()
        {
            var world = new RecoveryWorld();
            world.Processes.OnRetire = r => new RetireOwnedResult(RetireOwnedStatus.Owed, ImmutableArray<ProcessRef>.Empty);
            var subject = world.Subject();
            ReconcileAnswer interrupted = subject.ReconcileExecution(Request(world), CancellationToken.None);
            Assert.True(interrupted.Status == ReconcileStatus.Pending && interrupted.Pending.SequenceEqual(new[] { ReconcilePending.ReleaseOwed }), interrupted.Status + ": " + string.Join(",", interrupted.Pending));

            world.Calls.Clear();
            world.Epoch = 8;
            world.Processes.OnRetire = r => new RetireOwnedResult(RetireOwnedStatus.Retired, ImmutableArray<ProcessRef>.Empty);
            world.Processes.OnRegister = r => new RegisterResult(RegisterStatus.AlreadyExited, null, OwnedRefusal.None);
            ReconcileAnswer later = subject.ReconcileExecution(Request(world), CancellationToken.None);
            Assert.True(later.Status == ReconcileStatus.Settled, later.Status + ": " + string.Join(",", later.Pending));
            Assert.Equal("Retire,Acquire", string.Join(",", world.Calls.Operations.Take(2)));
            Assert.Equal("execution-1/recovery-7-1", world.Calls.Requests<RetireOwnedRequest>("Retire").First().Scope.ScopeId);
            Assert.True(world.Calls.Requests<RegisterRequest>("Register").All(r => r.Scope.ScopeId == "execution-1/recovery-8-1"), "the later grant did not start a distinct scope");
            Assert.Equal(ObservedEffect.Observed, world.Calls.Requests<LifecycleRequest>("RecordRecoveredCleanup").Single().Fact.Effect);
        }

        // [Constraint] healthy progress leaves nothing retained: the next attempt starts with its acquisition.
        [Fact]
        public void ReconcileExecution_RetainsNothing_AfterHealthyProgress()
        {
            var world = new RecoveryWorld();
            var subject = world.Subject();
            Assert.Equal(ReconcileStatus.Settled, subject.ReconcileExecution(Request(world), CancellationToken.None).Status);
            world.Calls.Clear();
            subject.ReconcileExecution(Request(world), CancellationToken.None);
            Assert.Equal("Acquire", world.Calls.Operations.First());
        }

        // [Constraint] a cleanup fault on a normal exit never replaces the attempt's answer: the history read answered
        //   Expired and the owned Release then throws, so the attempt still answers Expired, with ReleaseOwed, and the
        //   grant stays retained (still live at the authority); the next attempt drains it first (Release, then
        //   Acquire). A fault in the drain before an acquisition likewise answers Pending(ReleaseOwed) and acquires
        //   nothing.
        [Fact]
        public void ReconcileExecution_KeepsItsAnswer_AndRetainsTheGrant_WhenItsReleaseFaultsOnANormalExit()
        {
            var world = new RecoveryWorld();
            world.History.OnRead = r => new ReadExecutionResult(ReadExecutionStatus.Expired, ReadUnavailableReason.None, RefusalExplanation.None);
            int releases = 0;
            world.Authority.OnRelease = r => { if (++releases <= 2) throw new InvalidOperationException("release fault"); return world.ReleaseAnswer(r); };
            var subject = world.Subject();

            ReconcileAnswer faulted = subject.ReconcileExecution(Request(world), CancellationToken.None);
            Assert.True(faulted.Status == ReconcileStatus.Expired && faulted.Pending.SequenceEqual(new[] { ReconcilePending.ReleaseOwed }), faulted.Status + ": " + string.Join(",", faulted.Pending));
            Assert.NotNull(world.Held);

            world.Calls.Clear();
            ReconcileAnswer draining = subject.ReconcileExecution(Request(world), CancellationToken.None);
            Assert.True(draining.Status == ReconcileStatus.Pending && draining.Pending.SequenceEqual(new[] { ReconcilePending.ReleaseOwed }), draining.Status + ": " + string.Join(",", draining.Pending));
            Assert.Equal("Release", Course(world));

            world.Calls.Clear();
            world.History.OnRead = r => world.CurrentHistory(r);
            subject.ReconcileExecution(Request(world), CancellationToken.None);
            Assert.StartsWith("Release,Acquire", Course(world));
        }

        // [Constraint] on an exceptional exit whose own Release also faults, the primary failure propagates unchanged
        //   and the grant stays retained, so the next attempt drains it before acquiring.
        [Fact]
        public void ReconcileExecution_PropagatesThePrimaryFailure_AndRetainsTheGrant_WhenItsReleaseAlsoFaults()
        {
            var world = new RecoveryWorld();
            var primary = new InvalidOperationException("primary");
            var healthyCleanup = world.Recovery.OnCleanup;
            world.Recovery.OnCleanup = r => { throw primary; };
            int releases = 0;
            world.Authority.OnRelease = r => { if (++releases == 1) throw new InvalidOperationException("release fault"); return world.ReleaseAnswer(r); };
            var subject = world.Subject();
            InvalidOperationException thrown = Assert.Throws<InvalidOperationException>(() => subject.ReconcileExecution(Request(world), CancellationToken.None));
            Assert.Same(primary, thrown);
            Assert.NotNull(world.Held);

            world.Recovery.OnCleanup = healthyCleanup;
            world.Calls.Clear();
            ReconcileAnswer next = subject.ReconcileExecution(Request(world), CancellationToken.None);
            Assert.True(Course(world).StartsWith("Release,Acquire"), "course: " + Course(world) + " " + next.Status);
        }

        // [Constraint] a fault in the scope retirement never skips the grant's release: the primary failure propagates
        //   and the grant is released.
        [Fact]
        public void ReconcileExecution_StillReleasesTheGrant_WhenTheScopeRetireFaults()
        {
            var world = new RecoveryWorld();
            var primary = new InvalidOperationException("primary");
            world.Recovery.OnCleanup = r => { throw primary; };
            int retires = 0;
            world.Processes.OnRetire = r => { if (++retires == 1) return new RetireOwnedResult(RetireOwnedStatus.Owed, ImmutableArray<ProcessRef>.Empty); throw new InvalidOperationException("retire fault"); };
            InvalidOperationException thrown = Assert.Throws<InvalidOperationException>(() => world.Subject().ReconcileExecution(Request(world), CancellationToken.None));
            Assert.Same(primary, thrown);
            Assert.True(world.Held == null, "grant not released after a scope retire fault");
        }

        // [Constraint] a Release answered StaleAuthority (a later writer holds a newer epoch) clears the retained
        //   grant: nothing is owed, and the next attempt starts with its own acquisition.
        [Fact]
        public void ReconcileExecution_ClearsTheGrant_WhenItsReleaseAnswersStaleAuthority()
        {
            var world = new RecoveryWorld();
            world.Authority.OnRelease = r => new ReleaseResult(AuthorityReleaseStatus.StaleAuthority, 0);
            var subject = world.Subject();
            ReconcileAnswer first = subject.ReconcileExecution(Request(world), CancellationToken.None);
            Assert.True(first.Pending.IsEmpty, "pending " + string.Join(",", first.Pending));
            world.Calls.Clear();
            subject.ReconcileExecution(Request(world), CancellationToken.None);
            Assert.True(Course(world).StartsWith("Acquire"), Course(world));
        }

        // [Constraint] after the attempt's cut lapsed and its caller withdrew during adoption, the adoption scope is
        //   still retired under its own 5 s cut and with no caller token, the grant is released, and the attempt
        //   answers Cancelled (Register's answer).
        [Fact]
        public void ReconcileExecution_RetiresTheScopeUnderItsOwnCutAndNoToken_AfterLapseAndWithdrawal()
        {
            using (var source = new CancellationTokenSource())
            {
                var world = new RecoveryWorld();
                world.Processes.OnRegister = r => { source.Cancel(); world.Clock.Advance(TimeSpan.FromSeconds(31)); return new RegisterResult(RegisterStatus.Cancelled, null, OwnedRefusal.None); };
                ReconcileAnswer answer = world.Subject().ReconcileExecution(Request(world), source.Token);
                Assert.Equal(ReconcileStatus.Cancelled, answer.Status);
                NeighbourCall retire = world.Calls.All.Single(c => c.Operation == "Retire");
                Assert.False(retire.Token.CanBeCanceled);
                RetireOwnedRequest retired = (RetireOwnedRequest)retire.Request;
                Assert.True(retired.Cut.Bound == TimeSpan.FromSeconds(5) && retired.Cut.EntryTimestamp == world.Clock.GetTimestamp(), "scope retire cut");
                Assert.True(world.Held == null);
            }
        }

        // [Constraint] retained ownership is kept per binding: with a release owed for one binding, a binding that
        //   differs from it only in its execution id, or only in its activation id, has no retained entry and goes
        //   straight to its own Acquire; the first binding's entry stays and its next attempt drains it first.
        [Fact]
        public void ReconcileExecution_KeepsRetainedOwnershipPerBinding_ForBindingsDifferingOnlyInExecutionOrActivation()
        {
            var world = new RecoveryWorld { NextRelease = AuthorityReleaseStatus.Owed };
            var subject = world.Subject();
            Assert.Equal(ReconcileStatus.Pending, subject.ReconcileExecution(Request(world), CancellationToken.None).Status);

            ExecutionBinding binding = RecoveryFacts.Binding();
            var others = new[]
            {
                new ExecutionBinding(binding.Root, "execution-2", binding.ActivationId),
                new ExecutionBinding(binding.Root, binding.ExecutionId, "activation-2"),
            };
            Func<AcquireRequest, AcquireResult> healthy = world.Authority.OnAcquire;
            world.Authority.OnAcquire = r => new AcquireResult(AcquireStatus.Busy, null, AuthorityRefusal.None);
            foreach (ExecutionBinding other in others)
            {
                world.Calls.Clear();
                ReconcileAnswer answer = subject.ReconcileExecution(new ReconcileRequest(other, world.RequestCut), CancellationToken.None);
                Assert.True(answer.Status == ReconcileStatus.Busy && Course(world) == "Acquire", other.ExecutionId + "/" + other.ActivationId + ": " + Course(world));
            }

            world.Authority.OnAcquire = healthy;
            world.Calls.Clear();
            world.NextRelease = AuthorityReleaseStatus.Released;
            subject.ReconcileExecution(Request(world), CancellationToken.None);
            Assert.StartsWith("Release,Acquire", Course(world));
        }

        private sealed class LaterWriterReconciliationHolder
        {
            private readonly RecoveryWorld _world;
            internal LaterWriterReconciliationHolder(RecoveryWorld world) { _world = world; }
            internal string[] Course { get; private set; }

            internal ReconcileAnswer Run(global::Mega.TestExecution.Settles_ExecutionObligations.Reconciles_ExecutionsAsLaterWriter.LaterWriterReconciliation subject)
            {
                int before = _world.Calls.All.Count;
                ReconcileAnswer answer = subject.ReconcileExecution(new ReconcileRequest(RecoveryFacts.Binding(), _world.RequestCut), CancellationToken.None);
                Course = _world.Calls.Operations.Skip(before).ToArray();
                return answer;
            }
        }

        private static WriterGrant GrantOf(object request)
        {
            if (request is BoundaryLossRequest) return ((BoundaryLossRequest)request).RecoveryGrant;
            if (request is CloseRecordingRequest) return ((CloseRecordingRequest)request).Grant;
            if (request is LifecycleRequest) return ((LifecycleRequest)request).Grant;
            if (request is RetireProducerRequest) return ((RetireProducerRequest)request).Grant;
            if (request is RemoveFramesRequest) return ((RemoveFramesRequest)request).Grant;
            if (request is HandoffRequest) return ((HandoffRequest)request).Grant;
            if (request is ProcessVideoRequest) return ((ProcessVideoRequest)request).Grant;
            if (request is CleanupRequest) return ((CleanupRequest)request).Grant;
            if (request is RetireInputsRequest) return ((RetireInputsRequest)request).Grant;
            if (request is SealRequest) return ((SealRequest)request).Grant;
            if (request is PublishRequest) return ((PublishRequest)request).Grant;
            if (request is ReleaseRequest) return ((ReleaseRequest)request).Grant;
            return null;
        }

        private static MonotonicCut CutOf(object request)
        {
            if (request is AcquireRequest) return ((AcquireRequest)request).Cut;
            if (request is ReadExecutionRequest) return ((ReadExecutionRequest)request).Cut;
            if (request is ReadEvidenceRequest) return ((ReadEvidenceRequest)request).Cut;
            if (request is RegisterRequest) return ((RegisterRequest)request).Cut;
            if (request is RetireOwnedRequest) return ((RetireOwnedRequest)request).Cut;
            if (request is BoundaryLossRequest) return ((BoundaryLossRequest)request).Cut;
            if (request is CloseRecordingRequest) return ((CloseRecordingRequest)request).Cut;
            if (request is LifecycleRequest) return ((LifecycleRequest)request).Cut;
            if (request is RetireProducerRequest) return ((RetireProducerRequest)request).Cut;
            if (request is RemoveFramesRequest) return ((RemoveFramesRequest)request).Cut;
            if (request is HandoffRequest) return ((HandoffRequest)request).Cut;
            if (request is ProcessVideoRequest) return ((ProcessVideoRequest)request).Cut;
            if (request is CleanupRequest) return ((CleanupRequest)request).Cut;
            if (request is RetireInputsRequest) return ((RetireInputsRequest)request).Cut;
            if (request is SealRequest) return ((SealRequest)request).Cut;
            if (request is PublishRequest) return ((PublishRequest)request).Cut;
            if (request is ReleaseRequest) return ((ReleaseRequest)request).Cut;
            throw new InvalidOperationException("no cut on " + request);
        }
    }
}
