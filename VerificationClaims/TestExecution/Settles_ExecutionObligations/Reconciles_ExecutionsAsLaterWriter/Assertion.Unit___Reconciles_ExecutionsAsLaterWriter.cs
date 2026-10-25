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

        private static ReconcileRequest Request() { return new ReconcileRequest(RecoveryFacts.Binding(), RecoveryFacts.Cut()); }

        private static bool SameCut(MonotonicCut cut) { return cut.EntryTimestamp == RecoveryFacts.Cut().EntryTimestamp && cut.Bound == RecoveryFacts.Cut().Bound; }

        private static string Course(RecoveryWorld world) { return string.Join(",", world.Calls.Operations); }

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
            ReconcileAnswer answer = world.Subject().ReconcileExecution(Request(), CancellationToken.None);

            Assert.True(answer.Status == ReconcileStatus.Settled && answer.Pending.IsEmpty, answer.Status + ": " + string.Join(",", answer.Pending));
            Assert.Equal("namespace-1", answer.Publication.NamespaceName);
            Assert.Equal("Acquire,ReadExecution,RecordBoundaryLoss,CloseCommandRecording,Register,Register,Retire,RecordRecoveredCleanup,"
                + "ReadEvidence,RetireProducer,RemoveExecutionFrames,BindHandoff,ReadEvidence,ProcessVideo,ReadEvidence,RecordCleanup,"
                + "ReadEvidence,RetireInputs,SealEvidenceSource,PublishReview,ReadEvidence,Release", Course(world));

            AcquireRequest acquire = world.Calls.Requests<AcquireRequest>("Acquire").Single();
            Assert.True(acquire.Holder == Holder && acquire.Purpose == GrantPurpose.Recovery && acquire.Binding.ExecutionId == RecoveryFacts.ExecutionId);
            ReadExecutionRequest read = world.Calls.Requests<ReadExecutionRequest>("ReadExecution").Single();
            Assert.True(read.ExpectedRevision == 0 && string.IsNullOrEmpty(read.ExpectedTerminalIdentity));

            BoundaryLossRequest loss = world.Calls.Requests<BoundaryLossRequest>("RecordBoundaryLoss").Single();
            Assert.True(loss.RecoveryGrant.Epoch == RecoveryFacts.RecoveryEpoch && loss.Observed.UtcDisposition == Disposition.Observed && loss.Observed.UtcBefore == RecoveryFacts.Start && loss.Observed.ClockDomain == "");

            RegisterRequest[] registered = world.Calls.Requests<RegisterRequest>("Register");
            Assert.Equal(new[] { RecoveryFacts.ChromeRoot().Pid, RecoveryFacts.RuntimeHost().Pid }, registered.Select(r => r.Pid).ToArray());
            Assert.True(registered.All(r => r.Scope.ScopeId == "execution-1/recovery-7") && registered[0].ExpectedStartTime == RecoveryFacts.ChromeRoot().StartTime);
            Assert.Equal("execution-1/recovery-7", world.Calls.Requests<RetireOwnedRequest>("Retire").Single().Scope.ScopeId);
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
        //   those writes and touches no process: only the reads, the idempotent publication and the release.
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
            ReconcileAnswer answer = world.Subject().ReconcileExecution(Request(), CancellationToken.None);

            Assert.True(answer.Status == ReconcileStatus.Settled, answer.Status + ": " + string.Join(",", answer.Pending));
            Assert.Equal("Acquire,ReadExecution,ReadEvidence,ReadEvidence,ReadEvidence,RetireInputs,PublishReview,ReadEvidence,Release", Course(world));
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
            ReconcileAnswer lost = world.Subject().ReconcileExecution(Request(), CancellationToken.None);
            Assert.True(lost.Status == ReconcileStatus.Pending && lost.Pending.SequenceEqual(new[] { ReconcilePending.UncertainCommit }), lost.Status + ": " + string.Join(",", lost.Pending));
            Assert.EndsWith("RetireProducer,Release", Course(world));

            world.Epoch = 8;
            world.Snapshot = RecoveryFacts.History(RecoveryFacts.Terminal(), new CommandRecordingClosure(10, null), RecoveryFacts.Cleanup(ObservedEffect.Observed, 11));
            ReconcileAnswer retry = world.Subject().ReconcileExecution(Request(), CancellationToken.None);
            Assert.True(retry.Status == ReconcileStatus.Settled, retry.Status + ": " + string.Join(",", retry.Pending));

            RetireProducerRequest[] requests = world.Calls.Requests<RetireProducerRequest>("RetireProducer");
            Assert.Equal(2, requests.Length);
            Assert.Equal(new long[] { RecoveryFacts.RecoveryEpoch, 8 }, requests.Select(r => r.Grant.Epoch).ToArray());
            AssertProducerLostGap(Assert.Single(requests[0].FinalGaps), RecoveryFacts.ProducerLostGeneration2, "first sending");
            AssertProducerLostGap(Assert.Single(requests[1].FinalGaps), RecoveryFacts.ProducerLostGeneration2, "later writer's resend");
            Assert.Equal(1, world.Calls.Requests<HandoffRequest>("BindHandoff").Length);

            var generation3 = new RecoveryWorld { ProducerGeneration = 3 };
            generation3.Subject().ReconcileExecution(Request(), CancellationToken.None);
            RetireProducerRequest other = generation3.Calls.Requests<RetireProducerRequest>("RetireProducer").Single();
            Assert.Equal(3, other.Producer.Generation);
            AssertProducerLostGap(Assert.Single(other.FinalGaps), RecoveryFacts.ProducerLostGeneration3, "generation 3");
            Assert.NotEqual(RecoveryFacts.ProducerLostGeneration2, other.FinalGaps[0].GapId);
        }

        // [Constraint] the first step that does not establish its fact stops the attempt with its mapped answer; the
        //   grant is still released, and nothing after that step runs (a lapse, a lost reply, a stale grant, a refusal,
        //   an owed handoff, a pending job, a seal not ready, an incomplete publication). A Failed publication is the
        //   durable finalization outcome and discharges; an unconfirmed release makes a finished attempt Pending.
        [Fact]
        public void ReconcileExecution_StopsAtTheFirstUnestablishedStep_AndStillReleases()
        {
            var rows = new[]
            {
                new { Name = "history lapsed", Setup = (Action<RecoveryWorld>)(w => w.History.OnRead = r => new ReadExecutionResult(ReadExecutionStatus.Expired, null, ReadUnavailableReason.None, RefusalExplanation.None)), Status = ReconcileStatus.Expired, Pending = new ReconcilePending[0], Last = "ReadExecution" },
                new { Name = "loss reply lost", Setup = (Action<RecoveryWorld>)(w => w.Recovery.OnBoundaryLoss = r => new BoundaryLossAnswer(BoundaryLossStatus.Uncertain, null, RefusalExplanation.None)), Status = ReconcileStatus.Pending, Pending = new[] { ReconcilePending.UncertainCommit }, Last = "RecordBoundaryLoss" },
                new { Name = "loss stale grant", Setup = (Action<RecoveryWorld>)(w => w.Recovery.OnBoundaryLoss = r => new BoundaryLossAnswer(BoundaryLossStatus.StaleAuthority, null, RefusalExplanation.None)), Status = ReconcileStatus.Busy, Pending = new ReconcilePending[0], Last = "RecordBoundaryLoss" },
                new { Name = "loss refused", Setup = (Action<RecoveryWorld>)(w => w.Recovery.OnBoundaryLoss = r => new BoundaryLossAnswer(BoundaryLossStatus.Refused, null, RefusalExplanation.Invalid)), Status = ReconcileStatus.Refused, Pending = new ReconcilePending[0], Last = "RecordBoundaryLoss" },
                new { Name = "closure reply lost", Setup = (Action<RecoveryWorld>)(w => w.Recovery.OnClose = r => new CloseRecordingAnswer(CloseRecordingStatus.Uncertain, null)), Status = ReconcileStatus.Pending, Pending = new[] { ReconcilePending.UncertainCommit }, Last = "CloseCommandRecording" },
                new { Name = "producer refused", Setup = (Action<RecoveryWorld>)(w => w.Intake.OnRetire = r => new ProducerAnswer(ProducerStatus.Refused, 0, EvidenceRefusal.Conflict)), Status = ReconcileStatus.Refused, Pending = new ReconcilePending[0], Last = "RetireProducer" },
                new { Name = "handoff owed", Setup = (Action<RecoveryWorld>)(w => w.Finalization.OnBind = r => new HandoffAnswer(HandoffStatus.Owed, null, HandoffOwedReason.ProducersNotRetired, EvidenceRefusal.None)), Status = ReconcileStatus.Pending, Pending = new[] { ReconcilePending.ReleaseOwed }, Last = "BindHandoff" },
                new { Name = "job pending", Setup = (Action<RecoveryWorld>)(w => w.Video.OnProcess = r => new VideoProcessingAnswer(VideoProcessingStatus.Pending, null, PendingReason.CpuBusy, null, null)), Status = ReconcileStatus.Pending, Pending = new[] { ReconcilePending.JobsPending }, Last = "ProcessVideo" },
                new { Name = "seal jobs", Setup = (Action<RecoveryWorld>)(w => w.Finalization.OnSeal = r => new SealAnswer(SealStatus.NotReady, null, ImmutableArray.Create(SealNotReadyReason.JobsNotTerminal), EvidenceRefusal.None)), Status = ReconcileStatus.Pending, Pending = new[] { ReconcilePending.JobsPending }, Last = "SealEvidenceSource" },
                new { Name = "seal payload", Setup = (Action<RecoveryWorld>)(w => w.Finalization.OnSeal = r => new SealAnswer(SealStatus.NotReady, null, ImmutableArray.Create(SealNotReadyReason.PayloadUnverified), EvidenceRefusal.None)), Status = ReconcileStatus.Pending, Pending = new[] { ReconcilePending.SealNotReady }, Last = "SealEvidenceSource" },
                new { Name = "publication incomplete", Setup = (Action<RecoveryWorld>)(w => w.Publication.OnPublish = r => new PublicationResult(PublicationStatus.Incomplete, null, null)), Status = ReconcileStatus.Pending, Pending = new[] { ReconcilePending.PublishIncomplete }, Last = "PublishReview" },
                new { Name = "publication failed", Setup = (Action<RecoveryWorld>)(w => w.Publication.OnPublish = r => new PublicationResult(PublicationStatus.Failed, null, new PublicationFailure(PublicationFailureReason.SourcePayloadLost, ImmutableArray<EvidenceReference>.Empty, RecoveryFacts.ManifestDigest))), Status = ReconcileStatus.Settled, Pending = new ReconcilePending[0], Last = "ReadEvidence" },
                new { Name = "release unconfirmed", Setup = (Action<RecoveryWorld>)(w => w.Authority.OnRelease = r => new ReleaseResult(AuthorityReleaseStatus.Owed, 1)), Status = ReconcileStatus.Pending, Pending = new[] { ReconcilePending.ReleaseOwed }, Last = "ReadEvidence" },
            };
            foreach (var row in rows)
            {
                var world = new RecoveryWorld();
                row.Setup(world);
                ReconcileAnswer answer = world.Subject().ReconcileExecution(Request(), CancellationToken.None);
                string[] course = world.Calls.Operations;
                Assert.True(row.Status == answer.Status, row.Name + ": " + answer.Status);
                Assert.True(row.Pending.SequenceEqual(answer.Pending), row.Name + ": " + string.Join(",", answer.Pending));
                Assert.True(course[course.Length - 1] == "Release" && course[course.Length - 2] == row.Last, row.Name + ": " + string.Join(",", course));
            }

            var busy = new RecoveryWorld();
            busy.Authority.OnAcquire = r => new AcquireResult(AcquireStatus.Busy, null, AuthorityRefusal.None);
            ReconcileAnswer held = busy.Subject().ReconcileExecution(Request(), CancellationToken.None);
            Assert.True(held.Status == ReconcileStatus.Busy && Course(busy) == "Acquire", "busy: " + Course(busy));
        }

        // [Constraint] Cleanup is recorded Observed only when every recorded participant was established exited; a
        //   refused adoption or a retirement still owed records Unknown and stops owed before any inventory step; no
        //   recorded participant records Observed without adopting anything.
        [Fact]
        public void ReconcileExecution_RecordsCleanupObserved_OnlyWhenEveryParticipantIsEstablishedExited()
        {
            var refused = new RecoveryWorld();
            refused.Processes.OnRegister = r => new RegisterResult(RegisterStatus.Refused, null, OwnedRefusal.AcquisitionBusy);
            var retireOwed = new RecoveryWorld();
            retireOwed.Processes.OnRetire = r => new RetireOwnedResult(RetireOwnedStatus.Owed, ImmutableArray.Create(new ProcessRef(5100, RecoveryFacts.ChromeRoot().StartTime, r.Scope)));
            foreach (RecoveryWorld world in new[] { refused, retireOwed })
            {
                ReconcileAnswer answer = world.Subject().ReconcileExecution(Request(), CancellationToken.None);
                LifecycleFact fact = world.Calls.Requests<LifecycleRequest>("RecordRecoveredCleanup").Single().Fact;
                Assert.True(fact.Effect == ObservedEffect.Unknown && fact.Identity == "recovered-cleanup:7:Unknown", "recorded " + fact.Effect);
                Assert.True(answer.Status == ReconcileStatus.Pending && answer.Pending.SequenceEqual(new[] { ReconcilePending.ReleaseOwed }), answer.Status + ": " + string.Join(",", answer.Pending));
                Assert.EndsWith("RecordRecoveredCleanup,Release", Course(world));
            }

            var none = new RecoveryWorld { Snapshot = RecoveryFacts.History(null, null) };
            ReconcileAnswer settled = none.Subject().ReconcileExecution(Request(), CancellationToken.None);
            Assert.Equal(ObservedEffect.Observed, none.Calls.Requests<LifecycleRequest>("RecordRecoveredCleanup").Single().Fact.Effect);
            Assert.True(settled.Status == ReconcileStatus.Settled && !none.Calls.Operations.Contains("Register") && !none.Calls.Operations.Contains("Retire"), Course(none));
        }

        // [Constraint] auxiliary cleanup never stops the course: an open temporary-frame duty whose removal is
        //   Incomplete is recorded Remaining and reported Pending(CleanupOwed); removal Removed closes it and settles.
        [Fact]
        public void ReconcileExecution_KeepsAuxiliaryCleanupOwed_WithoutStoppingTheCourse()
        {
            var incomplete = new RecoveryWorld { FramesDutyOpen = true };
            int removals = 0;
            incomplete.Frames.OnRemove = r => ++removals == 1 ? new FrameCleanupAnswer(FrameCleanupStatus.Removed, 0, FrameCleanupRefusal.None) : new FrameCleanupAnswer(FrameCleanupStatus.Incomplete, 3, FrameCleanupRefusal.None);
            ReconcileAnswer owed = incomplete.Subject().ReconcileExecution(Request(), CancellationToken.None);
            Assert.True(owed.Status == ReconcileStatus.Pending && owed.Pending.SequenceEqual(new[] { ReconcilePending.CleanupOwed }), owed.Status + ": " + string.Join(",", owed.Pending));
            CleanupRequest frames = incomplete.Calls.Requests<CleanupRequest>("RecordCleanup").Single(c => c.DutyId == "duty-frames-1");
            Assert.Equal(CleanupOutcome.Remaining, frames.Outcome);
            Assert.EndsWith("RemoveExecutionFrames,RecordCleanup,Release", Course(incomplete));

            var removed = new RecoveryWorld { FramesDutyOpen = true };
            removed.Finalization.OnCleanup = r => { if (r.DutyId == "duty-frames-1") removed.FramesDutyOpen = false; else removed.ScratchRecorded = true; return new CleanupAnswer(CleanupStatus.Done, EvidenceRefusal.None); };
            ReconcileAnswer settled = removed.Subject().ReconcileExecution(Request(), CancellationToken.None);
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
                ReconcileAnswer answer = world.Subject().ReconcileExecution(Request(), CancellationToken.None);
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
            world.History.OnRead = r => new ReadExecutionResult(ReadExecutionStatus.Absent, null, ReadUnavailableReason.None, RefusalExplanation.None);
            ReconcileAnswer answer = world.Subject().ReconcileExecution(Request(), CancellationToken.None);
            Assert.True(answer.Status == ReconcileStatus.Settled && Course(world) == "Acquire,ReadExecution,Release", Course(world));

            var inconsistent = new RecoveryWorld();
            inconsistent.History.OnRead = r => RecoveryFacts.Found(new ExecutionSnapshot(null, 3, ImmutableArray<CommandFact>.Empty, ImmutableArray<LifecycleFact>.Empty, RecoveryFacts.Terminal(), null));
            ReconcileAnswer unread = inconsistent.Subject().ReconcileExecution(Request(), CancellationToken.None);
            Assert.True(unread.Status == ReconcileStatus.Unavailable && Course(inconsistent) == "Acquire,ReadExecution,Release", "inconsistent: " + unread.Status + " " + Course(inconsistent));
        }

        // [Constraint] every neighbour call of the whole course carries the caller's own token and the request's cut.
        [Fact]
        public void ReconcileExecution_ForwardsTheCallersTokenAndCut_ToEveryNeighbourCall()
        {
            using (var source = new CancellationTokenSource())
            {
                var world = new RecoveryWorld { FramesDutyOpen = true };
                world.Finalization.OnCleanup = r => { if (r.DutyId == "duty-frames-1") world.FramesDutyOpen = false; else world.ScratchRecorded = true; return new CleanupAnswer(CleanupStatus.Done, EvidenceRefusal.None); };
                world.Subject().ReconcileExecution(Request(), source.Token);
                Assert.True(world.Calls.All.Count >= 22, Course(world));
                foreach (NeighbourCall call in world.Calls.All)
                {
                    Assert.True(call.Token == source.Token, call.Operation + " dropped the token");
                    Assert.True(SameCut(CutOf(call.Request)), call.Operation + " passed another cut");
                }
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
