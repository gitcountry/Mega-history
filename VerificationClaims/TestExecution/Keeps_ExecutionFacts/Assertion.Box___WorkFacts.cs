//◆ Proves the 7 owed background/recovery/publication promises through the current public ExecutionFactsBox.
//◆ Best-known arts: crash-consistency testing; explicit resource ownership; real exclusive-handle recovery gate.
//◇ Minimal sufficiency: Accepted facts carry work; no separate durable queue database is planned.
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Xunit;

namespace Mega.Tests.TestExecution.Keeps_ExecutionFacts
{
    public sealed class WorkFactsTest
    {
        //◆ Preserve attempt id and its actual output; Busy, scarcity, corruption and unknown exit stay distinct.
        [Fact]
        public void RecordProgress_PreservesAttemptAndActualReasonWithoutInventingCompletion()
        {
            using (var arrangement = new BoxArrangement("record-progress"))
            {
                ExecutionFactsOffer offer = OpenRecoveryWithClosedWindows(arrangement, "win-1");
                Assert.Equal(FactWriteStatus.Committed,
                    offer.Work.DefineRecoveredJob(DefinedJob("job-P", "win-1"), arrangement.Cut(), CancellationToken.None)
                        .Status);

                JobProgress busy = Progress(arrangement, "job-P", "attempt-1", JobStanding.Processing, "busy");
                Assert.Equal(FactWriteStatus.Committed,
                    offer.Work.RecordProgress(busy, arrangement.Cut(), CancellationToken.None).Status);
                JobProgress busyRetry = Progress(arrangement, "job-P", "attempt-1", JobStanding.Processing, "busy");
                Assert.NotSame(busy, busyRetry);
                Assert.Equal(FactWriteStatus.Existing,
                    offer.Work.RecordProgress(busyRetry, arrangement.Cut(), CancellationToken.None).Status);

                //◇ Each differing nonterminal observation is its own fact, never a conflict of the first.
                Assert.Equal(FactWriteStatus.Committed, offer.Work.RecordProgress(
                    Progress(arrangement, "job-P", "attempt-1", JobStanding.Processing, "scarcity"),
                    arrangement.Cut(), CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Committed, offer.Work.RecordProgress(
                    Progress(arrangement, "job-P", "attempt-1", JobStanding.Processing, "corruption"),
                    arrangement.Cut(), CancellationToken.None).Status);

                QualifiedArtifact output = Artifact(arrangement, "art-progress", "job-P");
                Assert.Equal(FactWriteStatus.Committed,
                    offer.Work.RecordArtifact(output, arrangement.Cut(), CancellationToken.None).Status);
                JobProgress terminal = Progress(arrangement, "job-P", "attempt-2", JobStanding.Completed, "encoded",
                    output);
                Assert.Equal(FactWriteStatus.Committed,
                    offer.Work.RecordProgress(terminal, arrangement.Cut(), CancellationToken.None).Status);
                JobProgress terminalRetry = Progress(arrangement, "job-P", "attempt-2", JobStanding.Completed,
                    "encoded", output);
                Assert.NotSame(terminal, terminalRetry);
                Assert.Equal(FactWriteStatus.Existing,
                    offer.Work.RecordProgress(terminalRetry, arrangement.Cut(), CancellationToken.None).Status);

                //◆ Exactly one terminal slot per job: a differing terminal observation conflicts, even from
                //◆  another attempt.
                FactWriteAnswer differingTerminal = offer.Work.RecordProgress(
                    Progress(arrangement, "job-P", "attempt-3", JobStanding.Irrecoverable, "unknown exit"),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Conflict, differingTerminal.Status);

                FactWriteAnswer undefinedJob = offer.Work.RecordProgress(
                    Progress(arrangement, "job-Q", "attempt-1", JobStanding.Processing, "busy"), arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Refused, undefinedJob.Status);
                Assert.Equal(RecordFault.PrerequisiteMissing, undefinedJob.Fault);

                List<JobProgress> observations = ReadEvidence(arrangement, offer, arrangement.Binding)
                    .Where(f => f.Kind == EvidenceFactKind.JobProgress && f.JobProgress.JobId == "job-P")
                    .Select(f => f.JobProgress).ToList();
                Assert.Equal(4, observations.Count);
                Assert.Contains(observations, p => p.Reason == "busy" && p.Standing == JobStanding.Processing);
                Assert.Contains(observations, p => p.Reason == "scarcity");
                Assert.Contains(observations, p => p.Reason == "corruption");
                JobProgress readTerminal = observations.Single(p => p.Standing == JobStanding.Completed);
                Assert.Equal("attempt-2", readTerminal.AttemptId);
                Assert.Equal("art-progress", readTerminal.Output.ArtifactId);
                Assert.Equal(4100, readTerminal.Worker.Pid);
            }
        }

        //◆ Preserve exact qualification/source/output; RecordProgress binds the attempt, not QualifiedArtifact.
        [Fact]
        public void RecordArtifact_PreservesQualificationSourceAndArtifactIdentity()
        {
            using (var arrangement = new BoxArrangement("record-artifact"))
            {
                ExecutionFactsOffer offer = OpenRecoveryWithClosedWindows(arrangement, "win-1");
                Assert.Equal(FactWriteStatus.Committed,
                    offer.Work.DefineRecoveredJob(DefinedJob("job-A", "win-1"), arrangement.Cut(), CancellationToken.None)
                        .Status);

                //◇ A still carries no video job, so an absent JobId is lawful; it is never invented here.
                QualifiedArtifact noJob = Artifact(arrangement, "art-1", null);
                Assert.Equal(FactWriteStatus.Committed,
                    offer.Work.RecordArtifact(noJob, arrangement.Cut(), CancellationToken.None).Status);
                QualifiedArtifact withJob = Artifact(arrangement, "art-2", "job-A");
                Assert.Equal(FactWriteStatus.Committed,
                    offer.Work.RecordArtifact(withJob, arrangement.Cut(), CancellationToken.None).Status);
                FactWriteAnswer undefinedJob = offer.Work.RecordArtifact(Artifact(arrangement, "art-3", "job-Z"),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Refused, undefinedJob.Status);
                Assert.Equal(RecordFault.PrerequisiteMissing, undefinedJob.Fault);

                ImmutableArray<RecordedEvidence> facts = ReadEvidence(arrangement, offer, arrangement.Binding);
                QualifiedArtifact readNoJob = facts.Single(f => f.Kind == EvidenceFactKind.QualifiedArtifact
                    && f.Artifact.ArtifactId == "art-1").Artifact;
                Assert.Null(readNoJob.JobId);
                AssertArtifact(noJob, readNoJob);
                QualifiedArtifact readWithJob = facts.Single(f => f.Kind == EvidenceFactKind.QualifiedArtifact
                    && f.Artifact.ArtifactId == "art-2").Artifact;
                Assert.Equal("job-A", readWithJob.JobId);

                QualifiedArtifact retry = Artifact(arrangement, "art-1", null);
                Assert.NotSame(noJob, retry);
                Assert.Equal(FactWriteStatus.Existing,
                    offer.Work.RecordArtifact(retry, arrangement.Cut(), CancellationToken.None).Status);

                FactWriteAnswer foreign = offer.Work.RecordArtifact(
                    Artifact(arrangement, "art-1", null, commandExecutionId: "other-execution"), arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Refused, foreign.Status);
                Assert.Equal(RecordFault.ForeignBinding, foreign.Fault);

                var mutations = new List<KeyValuePair<string, QualifiedArtifact>>
                {
                    new KeyValuePair<string, QualifiedArtifact>("Representation",
                        Artifact(arrangement, "art-1", null, representation: "Webm")),
                    new KeyValuePair<string, QualifiedArtifact>("QualificationRule",
                        Artifact(arrangement, "art-1", null, qualificationRule: "rule-2")),
                    new KeyValuePair<string, QualifiedArtifact>("RelativePath",
                        Artifact(arrangement, "art-1", null, relativePath: "out/other.mp4")),
                    new KeyValuePair<string, QualifiedArtifact>("Content.Sha256",
                        Artifact(arrangement, "art-1", null, sha256: "sha-other")),
                    new KeyValuePair<string, QualifiedArtifact>("SourceDigest",
                        Artifact(arrangement, "art-1", null, sourceDigest: "src-other")),
                };
                foreach (KeyValuePair<string, QualifiedArtifact> mutation in mutations)
                {
                    FactWriteAnswer answer = offer.Work.RecordArtifact(mutation.Value, arrangement.Cut(),
                        CancellationToken.None);
                    Assert.True(FactWriteStatus.Conflict == answer.Status,
                        mutation.Key + " expected Conflict but was " + answer.Status);
                }
            }
        }

        //◆ Compare observed absence/failure facts: an established absence is kept and replays, a changed payload
        //◆ conflicts, and an unestablished removal opens no key. Actual selective deletion and healthy progress
        //◆ belong to Worker.
        [Fact]
        public void RecordAbsence_PreservesObservedDeletionOutcomeWithoutInventingSuccess()
        {
            using (var arrangement = new BoxArrangement("record-absence"))
            {
                ExecutionFactsOffer offer = OpenRecoveryWithClosedWindows(arrangement, "win-1", "win-2");
                Assert.Equal(FactWriteStatus.Committed,
                    offer.Work.DefineRecoveredJob(DefinedJob("job-B", "win-1"), arrangement.Cut(), CancellationToken.None)
                        .Status);
                Assert.Equal(FactWriteStatus.Committed,
                    offer.Work.DefineRecoveredJob(DefinedJob("job-C", "win-2"), arrangement.Cut(), CancellationToken.None)
                        .Status);

                FactWriteAnswer beforeTerminal = offer.Work.RecordAbsence(
                    Absence(arrangement, "frame-early", "job-B"), arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Refused, beforeTerminal.Status);
                Assert.Equal(RecordFault.PrerequisiteMissing, beforeTerminal.Fault);

                //◆ An irrecoverable job never produced a qualified output for the frame to stand in for.
                Assert.Equal(FactWriteStatus.Committed, offer.Work.RecordProgress(
                    Progress(arrangement, "job-B", "attempt-1", JobStanding.Irrecoverable, "encode failed"),
                    arrangement.Cut(), CancellationToken.None).Status);
                FactWriteAnswer irrecoverable = offer.Work.RecordAbsence(
                    Absence(arrangement, "frame-irrecoverable", "job-B"), arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Refused, irrecoverable.Status);
                Assert.Equal(RecordFault.PrerequisiteMissing, irrecoverable.Fault);

                QualifiedArtifact output = Artifact(arrangement, "art-C", "job-C");
                Assert.Equal(FactWriteStatus.Committed,
                    offer.Work.RecordArtifact(output, arrangement.Cut(), CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Committed, offer.Work.RecordProgress(
                    Progress(arrangement, "job-C", "attempt-2", JobStanding.Completed, "encoded", output),
                    arrangement.Cut(), CancellationToken.None).Status);

                //◆ An ESTABLISHED absence opens this frame's terminal key, which is the only observation that
                //◆  may: a row for an input that is in fact still there would end its reclamation durably.
                InputAbsence baseline = Absence(arrangement, "frame-2", "job-C",
                    disposition: Disposition.Absent, reason: "removed after encode");
                Assert.Equal(FactWriteStatus.Committed,
                    offer.Work.RecordAbsence(baseline, arrangement.Cut(), CancellationToken.None).Status);

                InputAbsence retry = Absence(arrangement, "frame-2", "job-C",
                    disposition: Disposition.Absent, reason: "removed after encode");
                Assert.NotSame(baseline, retry);
                Assert.Equal(FactWriteStatus.Existing,
                    offer.Work.RecordAbsence(retry, arrangement.Cut(), CancellationToken.None).Status);

                FactWriteAnswer differing = offer.Work.RecordAbsence(
                    Absence(arrangement, "frame-2", "job-C", disposition: Disposition.Unavailable,
                        reason: "could not verify removal"), arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Conflict, differing.Status);

                InputAbsence read = ReadEvidence(arrangement, offer, arrangement.Binding)
                    .Single(f => f.Kind == EvidenceFactKind.InputAbsence && f.InputAbsence.FrameId == "frame-2")
                    .InputAbsence;
                Assert.Equal(baseline.RelativePath, read.RelativePath);
                Assert.Equal(baseline.CompletedJobId, read.CompletedJobId);
                Assert.Equal(baseline.Absence, read.Absence);
                Assert.Equal(baseline.Reason, read.Reason);

                //◆ And a removal nothing established may not OPEN a key of its own: an unavailable observation
                //◆  of a frame with no row yet is refused, and the prefix does not grow by it. Only the new key
                //◆  is refused — the accepted key above kept its own exact replay and conflict law.
                FactWriteAnswer unestablished = offer.Work.RecordAbsence(
                    Absence(arrangement, "frame-3", "job-C", disposition: Disposition.Unavailable,
                        reason: "the removal was denied while the input was held"),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Refused, unestablished.Status);
                Assert.Equal(RecordFault.Invalid, unestablished.Fault);
                Assert.DoesNotContain(ReadEvidence(arrangement, offer, arrangement.Binding),
                    f => f.Kind == EvidenceFactKind.InputAbsence && f.InputAbsence.FrameId == "frame-3");
            }
        }

        //◆ A stale heartbeat, missing reply or ordinary process-name absence is not recovery permission.
        [Fact]
        public void RecordRecoveredLifecycle_RequiresVerifiedEndOfExactLiveOwnership()
        {
            using (var arrangement = new BoxArrangement("recovered-lifecycle"))
            {
                ExecutionBinding binding = arrangement.Binding;
                ExecutionFactsOffer live = arrangement.Offer();
                Assert.Equal(RecordOpenStatus.Opened, live.Control.Open(binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);

                //◆ An ordinary live course, with nothing observed about a prior owner's end, may not record a
                //◆  recovered fact.
                FactWriteAnswer onLive = live.Work.RecordRecoveredLifecycle(
                    Lifecycle(arrangement, "life-1", LifecycleFactKind.LiveOwnershipEnded),
                    Terminal(arrangement, "life-1"), arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Refused, onLive.Status);
                Assert.Equal(RecordFault.PrerequisiteMissing, onLive.Fault);

                //◇ The real exclusive handle still governs a Recovery purpose: it cannot bypass a live writer by
                //◇  naming itself recovery.
                ExecutionFactsOffer contender = arrangement.Offer();
                RecordOpenAnswer busy = contender.Control.Open(binding, RecordOpenPurpose.Recovery,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordOpenStatus.Busy, busy.Status);

                RecordCloseAnswer closed = live.Control.Close(arrangement.Cut(), CancellationToken.None);
                Assert.True(closed.CommandsClosed && closed.EvidenceClosed);

                ExecutionFactsOffer successor = arrangement.Offer();
                Assert.Equal(RecordOpenStatus.Opened, successor.Control.Open(binding, RecordOpenPurpose.Recovery,
                    arrangement.Cut(), CancellationToken.None).Status);

                LifecycleFact baseline = Lifecycle(arrangement, "life-1", LifecycleFactKind.LiveOwnershipEnded);
                Assert.Equal(FactWriteStatus.Committed, successor.Work.RecordRecoveredLifecycle(baseline,
                    Terminal(arrangement, "life-1"), arrangement.Cut(), CancellationToken.None).Status);

                LifecycleFact read = ReadCommands(arrangement, successor, binding)
                    .Single(f => f.Kind == CommandFactKind.Lifecycle && f.Lifecycle.Identity == "life-1").Lifecycle;
                Assert.Equal(LifecycleFactKind.LiveOwnershipEnded, read.Kind);
                Assert.Equal(BoundaryKind.Runner, read.Boundary);
                Assert.Equal(BoundaryObservationKind.ProcessExitObserved, read.Observation);
                Assert.Equal(baseline.ParticipantId, read.ParticipantId);
                Assert.Equal(baseline.Participant.Pid, read.Participant.Pid);
                Assert.Equal(baseline.Revision, read.Revision);

                LifecycleFact retry = Lifecycle(arrangement, "life-1", LifecycleFactKind.LiveOwnershipEnded);
                Assert.NotSame(baseline, retry);
                Assert.Equal(FactWriteStatus.Existing, successor.Work.RecordRecoveredLifecycle(retry,
                    Terminal(arrangement, "life-1"), arrangement.Cut(), CancellationToken.None).Status);

                LifecycleFact changed = Lifecycle(arrangement, "life-1", LifecycleFactKind.LiveOwnershipEnded,
                    participantId: "runner-2");
                Assert.Equal(FactWriteStatus.Conflict, successor.Work.RecordRecoveredLifecycle(changed,
                    Terminal(arrangement, "life-1"), arrangement.Cut(), CancellationToken.None).Status);
            }
        }

        //◆ Exact closed membership survives writer reopen; an accepted definition converges on retry.
        [Fact]
        public void DefineRecoveredJob_EnforcesClosedMembershipAndPreservesExactRetryAcrossReopen()
        {
            using (var arrangement = new BoxArrangement("recovered-job"))
            {
                ExecutionBinding binding = arrangement.Binding;
                ExecutionFactsOffer live = arrangement.Offer();
                Assert.Equal(RecordOpenStatus.Opened, live.Control.Open(binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Committed,
                    live.Capture.RecordWindow(Window(arrangement, "win-1"), arrangement.Cut(),
                        CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Committed,
                    live.Capture.RecordWindow(Window(arrangement, "win-omitted"), arrangement.Cut(),
                        CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Committed, live.Capture.CloseCapture(
                    new CaptureClosure("close-1", 1L, arrangement.Observed(800000L), CaptureClosureReason.Ended,
                        ImmutableArray.Create("win-1"), ImmutableArray<string>.Empty, ImmutableArray<string>.Empty),
                    arrangement.Cut(), CancellationToken.None).Status);

                //◆ An ordinary live course may not define a recovered job either.
                FactWriteAnswer onLive = live.Work.DefineRecoveredJob(DefinedJob("job-R", "win-1"),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Refused, onLive.Status);
                Assert.Equal(RecordFault.PrerequisiteMissing, onLive.Fault);

                RecordCloseAnswer closed = live.Control.Close(arrangement.Cut(), CancellationToken.None);
                Assert.True(closed.CommandsClosed && closed.EvidenceClosed);

                ExecutionFactsOffer successor = arrangement.Offer();
                Assert.Equal(RecordOpenStatus.Opened, successor.Control.Open(binding, RecordOpenPurpose.Recovery,
                    arrangement.Cut(), CancellationToken.None).Status);

                FactWriteAnswer omitted = successor.Work.DefineRecoveredJob(
                    DefinedJob("job-omitted", "win-omitted"), arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Refused, omitted.Status);
                Assert.Equal(RecordFault.PrerequisiteMissing, omitted.Fault);

                VideoJob baseline = DefinedJob("job-R", "win-1");
                Assert.Equal(FactWriteStatus.Committed,
                    successor.Work.DefineRecoveredJob(baseline, arrangement.Cut(), CancellationToken.None).Status);

                RecordCloseAnswer settled = successor.Control.Close(arrangement.Cut(), CancellationToken.None);
                Assert.True(settled.CommandsClosed && settled.EvidenceClosed);
                successor = arrangement.Offer();
                Assert.Equal(RecordOpenStatus.Opened, successor.Control.Open(binding, RecordOpenPurpose.Recovery,
                    arrangement.Cut(), CancellationToken.None).Status);
                omitted = successor.Work.DefineRecoveredJob(DefinedJob("job-omitted", "win-omitted"),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Refused, omitted.Status);
                Assert.Equal(RecordFault.PrerequisiteMissing, omitted.Fault);

                VideoJob retry = DefinedJob("job-R", "win-1");
                Assert.NotSame(baseline, retry);
                Assert.Equal(FactWriteStatus.Existing,
                    successor.Work.DefineRecoveredJob(retry, arrangement.Cut(), CancellationToken.None).Status);

                ImmutableArray<RecordedEvidence> facts = ReadEvidence(arrangement, successor, binding);
                Assert.Equal(1, facts.Count(f => f.Kind == EvidenceFactKind.Job && f.Job.JobId == "job-R"));
                VideoJob read = facts.Single(f => f.Kind == EvidenceFactKind.Job && f.Job.JobId == "job-R").Job;
                Assert.Equal<string>(baseline.WindowIds, read.WindowIds);

                FactWriteAnswer changed = successor.Work.DefineRecoveredJob(
                    new VideoJob("job-R", "profile-2", "clock-1", 1L, 2L, ImmutableArray.Create("win-1")),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Conflict, changed.Status);
            }
        }

        //◆ No circular digest or mutable source substitution; changed source bytes stay visibly invalid.
        [Fact]
        public void Finalize_BindsStableEvidenceAndReturnsItsActualPostAppendCommandsDigest()
        {
            using (var arrangement = new BoxArrangement("finalize"))
            {
                ExecutionBinding binding = arrangement.Binding;
                ExecutionFactsOffer offer = arrangement.Offer();
                Assert.Equal(RecordOpenStatus.Opened, offer.Control.Open(binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Committed,
                    offer.Capture.RecordWindow(Window(arrangement, "win-1"), arrangement.Cut(),
                        CancellationToken.None).Status);
                FactWriteAnswer closedCapture = offer.Capture.CloseCapture(
                    new CaptureClosure("close-1", 1L, arrangement.Observed(800000L), CaptureClosureReason.Ended,
                        ImmutableArray.Create("win-1"), ImmutableArray<string>.Empty, ImmutableArray<string>.Empty),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, closedCapture.Status);
                RecordPrefix evidencePrefix = closedCapture.Prefix;

                TerminalBasis basis = new TerminalBasis(BasisKind.Lifecycle, "life-A");
                Assert.Equal(FactWriteStatus.Committed, offer.Commands.RecordLifecycle(
                    Lifecycle(arrangement, "life-A", LifecycleFactKind.NormalEnd),
                    new TerminalProposal(TerminalOutcome.Succeeded, 0L, arrangement.Observed(950000L), basis),
                    arrangement.Cut(), CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Committed, offer.Commands.CloseRecording(
                    new RecordingClosure("close-rec-1", basis, arrangement.Observed(950010L)), arrangement.Cut(),
                    CancellationToken.None).Status);

                //◆ Nothing is stable to publish before finalization.
                FactWriteAnswer beforeFinalize = offer.Work.RecordPublication(
                    Publication(arrangement, "pub-early",
                        new RecordPrefix(binding, RecordStream.Commands, "commands", 1L, 1L, "digest"),
                        PublicationScope.Local, "stage", PublicationStanding.Verified),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Refused, beforeFinalize.Status);
                Assert.Equal(RecordFault.PrerequisiteMissing, beforeFinalize.Fault);

                FinalizedFact finalizedFact = new FinalizedFact("final-1", basis, evidencePrefix,
                    EvidenceCompleteness.Complete, ObservedEffect.None, arrangement.Observed(950020L));
                FactWriteAnswer finalized = offer.Work.Finalize(finalizedFact, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, finalized.Status);
                RecordPrefix boundaryAfterFinalize = finalized.Prefix;

                SourceRead sources = offer.Read.ReadSources(arrangement.Root, binding, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, sources.Status);
                Assert.NotNull(sources.Finalized);
                Assert.Equal("final-1", sources.Finalized.Identity);
                Assert.Equal(BasisKind.Lifecycle, sources.Finalized.Terminal.Kind);
                Assert.Equal("life-A", sources.Finalized.Terminal.FactId);
                Assert.Equal(EvidenceCompleteness.Complete, sources.Finalized.Completeness);
                Assert.Equal(evidencePrefix.End, sources.Finalized.Evidence.End);
                Assert.Equal(boundaryAfterFinalize.End, sources.FinalizedCommands.End);

                //◆ A later operational append grows Commands without moving the stable Evidence boundary.
                Assert.Equal(FactWriteStatus.Committed, offer.Work.RecordPublication(
                    Publication(arrangement, "pub-1", boundaryAfterFinalize, PublicationScope.Local, "local-stage",
                        PublicationStanding.Verified, evidencePrefix), arrangement.Cut(), CancellationToken.None)
                    .Status);

                SourceRead grown = offer.Read.ReadSources(arrangement.Root, binding, arrangement.Cut(),
                    CancellationToken.None);
                Assert.True(grown.Commands.End > grown.FinalizedCommands.End);
                Assert.Equal(boundaryAfterFinalize.End, grown.FinalizedCommands.End);

                //◆ An exact retry's Existing answer carries whatever Commands has grown to by then, never a
                //◆  circular restatement of the row that produced it.
                FactWriteAnswer retry = offer.Work.Finalize(finalizedFact, arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Existing, retry.Status);
                Assert.Equal(grown.Commands.End, retry.Prefix.End);

                FactWriteAnswer changed = offer.Work.Finalize(
                    new FinalizedFact("final-1", new TerminalBasis(BasisKind.Lifecycle, "life-other"),
                        evidencePrefix, EvidenceCompleteness.Complete, ObservedEffect.None,
                        arrangement.Observed(950040L)),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Conflict, changed.Status);
            }
        }

        //◆ Preserve exact source identity and reject conflicting facts; Worker owns actual publication effects.
        [Fact]
        public void RecordPublication_ConvergesForExactSourceBindingAfterCrash()
        {
            using (var arrangement = new BoxArrangement("record-publication"))
            {
                ExecutionBinding binding = arrangement.Binding;
                ExecutionFactsOffer offer = arrangement.Offer();
                Assert.Equal(RecordOpenStatus.Opened, offer.Control.Open(binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);

                TerminalBasis basis = new TerminalBasis(BasisKind.Lifecycle, "life-pub");
                Assert.Equal(FactWriteStatus.Committed, offer.Commands.RecordLifecycle(
                    Lifecycle(arrangement, "life-pub", LifecycleFactKind.NormalEnd),
                    new TerminalProposal(TerminalOutcome.Succeeded, 0L, arrangement.Observed(960000L), basis),
                    arrangement.Cut(), CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Committed, offer.Commands.CloseRecording(
                    new RecordingClosure("close-rec-pub", basis, arrangement.Observed(960010L)), arrangement.Cut(),
                    CancellationToken.None).Status);
                //◇ Evidence is never touched by this course: Owed with a null Evidence prefix is the truthful
                //◇  absence of a source this writer never established, not an invented empty one.
                FactWriteAnswer finalized = offer.Work.Finalize(
                    new FinalizedFact("final-pub", basis, null, EvidenceCompleteness.Owed, ObservedEffect.None,
                        arrangement.Observed(960020L)), arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, finalized.Status);
                RecordPrefix finalizedCommands = finalized.Prefix;

                PublicationFact baseline = Publication(arrangement, "pub-1", finalizedCommands,
                    PublicationScope.Local, "local-dest", PublicationStanding.Verified);
                Assert.Equal(FactWriteStatus.Committed,
                    offer.Work.RecordPublication(baseline, arrangement.Cut(), CancellationToken.None).Status);

                PublicationFact retry = Publication(arrangement, "pub-1", finalizedCommands, PublicationScope.Local,
                    "local-dest", PublicationStanding.Verified);
                Assert.NotSame(baseline, retry);
                Assert.Equal(FactWriteStatus.Existing,
                    offer.Work.RecordPublication(retry, arrangement.Cut(), CancellationToken.None).Status);

                FactWriteAnswer changed = offer.Work.RecordPublication(
                    Publication(arrangement, "pub-1", finalizedCommands, PublicationScope.Local, "other-dest",
                        PublicationStanding.Verified), arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Conflict, changed.Status);

                //◆ Local readiness and a configured destination's own outcome are two separate accepted facts.
                PublicationFact configured = Publication(arrangement, "pub-2", finalizedCommands,
                    PublicationScope.Configured, "remote-dest", PublicationStanding.Failed,
                    reason: "network unreachable");
                Assert.Equal(FactWriteStatus.Committed,
                    offer.Work.RecordPublication(configured, arrangement.Cut(), CancellationToken.None).Status);

                RecordPrefix mismatched = new RecordPrefix(binding, RecordStream.Commands,
                    finalizedCommands.SourceId, finalizedCommands.End + 1L, finalizedCommands.LastSequence,
                    finalizedCommands.ChainDigest);
                FactWriteAnswer foreignPrefix = offer.Work.RecordPublication(
                    Publication(arrangement, "pub-3", mismatched, PublicationScope.Local, "local-dest",
                        PublicationStanding.Verified), arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Conflict, foreignPrefix.Status);
                Assert.Equal(RecordFault.ForeignBinding, foreignPrefix.Fault);

                ImmutableArray<RecordedCommand> facts = ReadCommands(arrangement, offer, binding);
                PublicationFact readLocal = facts.Single(f => f.Kind == CommandFactKind.Publication
                    && f.Publication.Identity == "pub-1").Publication;
                Assert.Equal("local-dest", readLocal.Destination);
                Assert.Equal(PublicationStanding.Verified, readLocal.Standing);
                PublicationFact readConfigured = facts.Single(f => f.Kind == CommandFactKind.Publication
                    && f.Publication.Identity == "pub-2").Publication;
                Assert.Equal(PublicationScope.Configured, readConfigured.Scope);
                Assert.Equal("network unreachable", readConfigured.Reason);
            }
        }

        //◆ One real course that recorded the supplied windows and sealed them under a single capture closure.
        private static ExecutionFactsOffer OpenRecoveryWithClosedWindows(BoxArrangement arrangement,
            params string[] windowIds)
        {
            ExecutionFactsOffer offer = arrangement.Offer();
            Assert.Equal(RecordOpenStatus.Opened, offer.Control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                arrangement.Cut(), CancellationToken.None).Status);
            foreach (string windowId in windowIds)
                Assert.Equal(FactWriteStatus.Committed,
                    offer.Capture.RecordWindow(Window(arrangement, windowId), arrangement.Cut(),
                        CancellationToken.None).Status);
            Assert.Equal(FactWriteStatus.Committed, offer.Capture.CloseCapture(
                new CaptureClosure("close-1", 1L, arrangement.Observed(800000L), CaptureClosureReason.Ended,
                    ImmutableArray.CreateRange(windowIds), ImmutableArray<string>.Empty,
                    ImmutableArray<string>.Empty), arrangement.Cut(), CancellationToken.None).Status);
            RecordCloseAnswer closed = offer.Control.Close(arrangement.Cut(), CancellationToken.None);
            Assert.True(closed.CommandsClosed && closed.EvidenceClosed);
            ExecutionFactsOffer recovery = arrangement.Offer();
            Assert.Equal(RecordOpenStatus.Opened, recovery.Control.Open(arrangement.Binding, RecordOpenPurpose.Recovery,
                arrangement.Cut(), CancellationToken.None).Status);
            return recovery;
        }

        private static WindowFact Window(BoxArrangement arrangement, string windowId)
        {
            CommandReference command = new CommandReference(arrangement.Binding.ExecutionId, "adm-setup", 1L);
            FrameReference frame = new FrameReference("frame-setup", "frames/setup.png",
                new ContentBinding(10L, "sha-setup"), new ObservedSession("session-1", 1), arrangement.Observed(1L),
                arrangement.Observed(2L), FrameRepresentation.Observed, 1L);
            return new WindowFact(windowId, command, TriggerClass.BlockingFailure,
                new EvidenceObligation(EvidenceSourceKind.BrowserFrames, EvidenceRequirement.Required,
                    TriggerClass.BlockingFailure),
                "profile-setup", arrangement.Observed(3L), arrangement.Observed(4L), false,
                arrangement.Observed(5L), ImmutableArray.Create(frame), ImmutableArray<MissingExtent>.Empty, null);
        }

        private static VideoJob DefinedJob(string jobId, params string[] windowIds)
        {
            return new VideoJob(jobId, "profile-1", "clock-1", 1L, 2L, ImmutableArray.CreateRange(windowIds));
        }

        private static JobProgress Progress(BoxArrangement arrangement, string jobId, string attemptId,
            JobStanding standing, string reason, QualifiedArtifact output = null)
        {
            return new JobProgress(jobId, attemptId, standing,
                new ParticipantIdentity(4100, arrangement.Moment(3), "worker"),
                new ParticipantIdentity(4200, arrangement.Moment(4), "encoder"), reason, output,
                arrangement.Observed(910000L));
        }

        private static QualifiedArtifact Artifact(BoxArrangement arrangement, string artifactId, string jobId,
            string representation = "Mp4", string qualificationRule = "rule-1",
            string relativePath = "out/art.mp4", string sha256 = "sha-art", string sourceDigest = "src-art",
            string commandExecutionId = null)
        {
            CommandReference command = commandExecutionId == null
                ? null : new CommandReference(commandExecutionId, "adm-art", 1L);
            return new QualifiedArtifact(artifactId, jobId, command, representation, qualificationRule,
                relativePath, new ContentBinding(500L, sha256), sourceDigest, arrangement.Observed(920000L));
        }

        private static void AssertArtifact(QualifiedArtifact expected, QualifiedArtifact actual)
        {
            Assert.NotNull(actual);
            Assert.Equal(expected.ArtifactId, actual.ArtifactId);
            Assert.Equal(expected.JobId, actual.JobId);
            Assert.Equal(expected.Representation, actual.Representation);
            Assert.Equal(expected.QualificationRule, actual.QualificationRule);
            Assert.Equal(expected.RelativePath, actual.RelativePath);
            Assert.Equal(expected.Content.Length, actual.Content.Length);
            Assert.Equal(expected.Content.Sha256, actual.Content.Sha256);
            Assert.Equal(expected.SourceDigest, actual.SourceDigest);
        }

        private static InputAbsence Absence(BoxArrangement arrangement, string frameId, string completedJobId,
            Disposition disposition = Disposition.Observed, string reason = "removed after encode")
        {
            return new InputAbsence(frameId, "in/" + frameId + ".png", completedJobId, disposition, reason,
                arrangement.Observed(930000L));
        }

        private static LifecycleFact Lifecycle(BoxArrangement arrangement, string identity,
            LifecycleFactKind kind, string participantId = "runner-1")
        {
            return new LifecycleFact(identity, kind, BoundaryKind.Runner, BoundaryObservationKind.ProcessExitObserved,
                ObservedEffect.Observed, TerminalDeliveryStanding.None, participantId,
                new ParticipantIdentity(5100, arrangement.Moment(5), "runner"), null, arrangement.Observed(940000L),
                arrangement.Observed(940010L), arrangement.Observed(940020L), OwnClosureScope.Execution,
                new ObservedSession("session-1", 1), new ObservedSession("session-1", 1), 1L);
        }

        private static TerminalProposal Terminal(BoxArrangement arrangement, string factId)
        {
            return new TerminalProposal(TerminalOutcome.Interrupted, 0L, arrangement.Observed(940030L),
                new TerminalBasis(BasisKind.Lifecycle, factId));
        }

        private static PublicationFact Publication(BoxArrangement arrangement, string identity,
            RecordPrefix commands, PublicationScope scope, string destination, PublicationStanding standing,
            RecordPrefix evidence = null, string reason = null)
        {
            return new PublicationFact(identity, commands, evidence, scope, destination, standing, reason,
                arrangement.Observed(970000L));
        }

        //◆ Every accepted Evidence fact of one execution, read through the public bounded reader, with the real
        //◆  reader's own close answer observed.
        private static ImmutableArray<RecordedEvidence> ReadEvidence(BoxArrangement arrangement,
            ExecutionFactsOffer offer, ExecutionBinding binding)
        {
            SourceRead sources = offer.Read.ReadSources(arrangement.Root, binding, arrangement.Cut(),
                CancellationToken.None);
            Assert.Equal(RecordReadStatus.Read, sources.Status);
            IEvidenceFactReader reader;
            Assert.Equal(RecordReadStatus.Read, offer.Read.OpenEvidence(arrangement.Root, sources.Evidence,
                out reader, out _, out _, arrangement.Cut(), CancellationToken.None));
            EvidencePage page = reader.ReadNext(50, arrangement.MaximumRowBytes * 8, arrangement.Cut(),
                CancellationToken.None);
            Assert.Equal(RecordReadStatus.Read, page.Status);
            Assert.Equal(ReaderCloseStatus.Retired, reader.Close(arrangement.Cut(), CancellationToken.None).Status);
            return page.Facts;
        }

        //◆ Every accepted Commands fact of one execution, read through the public bounded reader, with the real
        //◆  reader's own close answer observed.
        private static ImmutableArray<RecordedCommand> ReadCommands(BoxArrangement arrangement,
            ExecutionFactsOffer offer, ExecutionBinding binding)
        {
            SourceRead sources = offer.Read.ReadSources(arrangement.Root, binding, arrangement.Cut(),
                CancellationToken.None);
            Assert.Equal(RecordReadStatus.Read, sources.Status);
            ICommandFactReader reader;
            Assert.Equal(RecordReadStatus.Read, offer.Read.OpenCommands(arrangement.Root, sources.Commands,
                out reader, arrangement.Cut(), CancellationToken.None));
            CommandPage page = reader.ReadNext(50, arrangement.MaximumRowBytes * 8, arrangement.Cut(),
                CancellationToken.None);
            Assert.Equal(RecordReadStatus.Read, page.Status);
            Assert.Equal(ReaderCloseStatus.Retired, reader.Close(arrangement.Cut(), CancellationToken.None).Status);
            return page.Facts;
        }
    }
}
