//◆ Proves the later writer's course custody and open standings.
//◆ Best-known arts: idempotency testing; deterministic fault injection; narrow collaboration.
//◇ Minimal sufficiency: One accepted-fact fold replaces catalog, census, projection and grant adapters.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Computes_ValueDigests;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Mega.TestExecutionReview.Serves_ReviewReads;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecution.Settles_ExecutionObligations;
using Mega.TestExecution.Settles_ExecutionObligations.Reconciles_ExecutionsAsLaterWriter;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Xunit;

namespace Mega.Tests.TestExecution.Settles_ExecutionObligations.Reconciles_ExecutionsAsLaterWriter
{
    //◆ Proof scope: course taking, retention, the course's own open standing and Retire's observed closes, over
    //◆ a controlled record course. A scripted answer is no native exclusion and no released handle, so the real
    //◆ later-writer custody stays a real-Record claim elsewhere.
    public sealed class FactDrivenRecoveryTest
    {
        //◆ Crash after windows/closure and before job append; recovery derives the same JobIds through the
        //◆ actual pure port.
        [Fact]
        public void ReconcileExecution_RebuildsClosedJobsWithTheSameWindowUnionRule()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var union = new ScriptedWindowUnion();
            read.ScriptRows(Rows(WindowRow(1, "window-a"), WindowRow(2, "window-b"),
                CaptureClosedRow(3, ImmutableArray.Create(new[] { "window-a", "window-b" }))),
                RecordReadStatus.End);
            union.ScriptJobs(Jobs("job-1"));
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, union);
            Reached(recovery, Request(Binding("exec-01", "activation-01")));
            //◆ The union decided the job set once, from exactly the closed capture's own window set, and the
            //◆  record holds exactly the ids it derived. No job identity is computed here.
            Assert.Equal(1, union.Merges);
            Assert.Equal(new[] { "window-a", "window-b" }, WindowIds(union.Merged));
            Assert.Equal(new[] { "job-1" }, offers.Created[0].DefinedJobs);
        }

        //◆ The dead attempt remains verbatim; successor status follows actual writer/exclusion lifetime.
        [Fact]
        public void ReconcileExecution_PreservesOriginalFailedAttemptWithoutForgedDeferral()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var video = new ScriptedVideo();
            Settling(read, ProgressRow(4, "job-1", "attempt-1", JobStanding.Irrecoverable));
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, Union(), new ScriptedOutcomePolicy(),
                Assessed(), video, new ScriptedWorkFiles());
            Reached(recovery, Request(Binding("exec-01", "activation-01")));
            //◆ An original irrecoverable attempt is never re-verified, re-encoded or restated as pending: the
            //◆  media surface is not even asked, for either operation, and nothing about that job is appended.
            Assert.Empty(video.Verifications);
            Assert.Empty(video.Encodes);
            Assert.DoesNotContain("progress:job-1/Pending", offers.Created[0].Appends);
            Assert.Empty(offers.Created[0].Progress);
        }

        //◆ Resource/unknown failure remains Pending; only established corruption or unsupported promised
        //◆ profile is irrecoverable.
        [Fact]
        public void ReconcileExecution_SeparatesNativeScarcityFromDefiniteCorruption()
        {
            var scarce = new RecordCourseOffers();
            var scarceRead = new ScriptedRecordRead();
            var busy = new ScriptedVideo();
            Settling(scarceRead, ProgressRow(4, "job-1", "attempt-1", JobStanding.Processing));
            Reached(Recovery(scarce, new RecoveryCustody(), scarceRead, Union(), new ScriptedOutcomePolicy(),
                Assessed(), busy, new ScriptedWorkFiles()), Request(Binding("exec-01", "activation-01")));
            //◆ Scarcity is not a standing this record learns: the attempt keeps its own, and nothing is
            //◆  appended for an encoder that was merely busy.
            Assert.Single(busy.Verifications);
            Assert.Empty(scarce.Created[0].Progress);

            var corrupt = new RecordCourseOffers();
            var corruptRead = new ScriptedRecordRead();
            var definite = new ScriptedVideo();
            definite.ScriptAnswer(ScriptedVideo.Irrecoverable("the published output's own bytes are invalid"));
            Settling(corruptRead, ProgressRow(4, "job-1", "attempt-1", JobStanding.Processing));
            Reached(Recovery(corrupt, new RecoveryCustody(), corruptRead, Union(), new ScriptedOutcomePolicy(),
                Assessed(), definite, new ScriptedWorkFiles()), Request(Binding("exec-01", "activation-01")));
            //◆ Established corruption is recorded as this job's own irrecoverable standing, carrying the
            //◆  verifier's own reason rather than one invented here.
            JobProgress written = Assert.Single(corrupt.Created[0].Progress);
            Assert.Equal(JobStanding.Irrecoverable, written.Standing);
            Assert.Equal("attempt-1", written.AttemptId);
            Assert.Equal("the published output's own bytes are invalid", written.Reason);
        }

        [Fact]
        public void ReconcileExecution_UsesOneFactFoldAndBoundedSelectedPayloadReads()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            Finished(read);
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, Union(),
                new ScriptedOutcomePolicy(), Assessed(), new ScriptedVideo(), new ScriptedWorkFiles());
            Assert.Equal(ReconcileStatus.Settled,
                recovery.ReconcileExecution(Request(Binding("exec-01", "activation-01")),
                    CancellationToken.None).Status);
            //◆ One pass discovers ITS OWN prefix pair once and walks each stream exactly once, whatever it then
            //◆  assesses, finalizes or publishes. No arm re-reads this execution's own streams.
            //◇ Reads of the configured NAMESPACE are a different, bounded piece of work: establishing what
            //◇ already stands at the publication target read-only. They are counted separately and subtracted
            //◇ here, so this claim stays exactly "one fold of the origin" rather than a total that would hide
            //◇ a second origin read behind a namespace one.
            Assert.Equal(1, read.SourceReads - read.NamespaceReads);
            Assert.Equal(1, read.NamespaceReads);
            Assert.Equal(1, read.Opened.Count);
            Assert.Equal(1, read.OpenedCommands.Count);
            //◆ Both cursors were closed inside that same pass, so no read is in flight while it writes.
            Assert.Equal(1, read.Opened[0].Closes);
            Assert.Equal(1, read.OpenedCommands[0].Closes);
        }

        //◆ Same identity/value converges; changed job/output/source conflicts and cannot replace accepted
        //◆ meaning.
        [Fact]
        public void ReconcileExecution_RetriesExactAcceptedFactsAcrossLostReplies()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            //◆ The record already holds this execution's finalization and both publications, which is what a
            //◆  lost reply leaves behind: the first pass was accepted and only its answer was lost.
            Settled(read);
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, Union(),
                new ScriptedOutcomePolicy(), Assessed(), new ScriptedVideo(), new ScriptedWorkFiles());
            ReconcileAnswer again = recovery.ReconcileExecution(
                Request(Binding("exec-01", "activation-01")), CancellationToken.None);
            Assert.Equal(ReconcileStatus.Settled, again.Status);
            //◆ An exact retry appends nothing at all: no second finalization, no second publication, and no
            //◆  job, artifact or absence over the ones already accepted.
            Assert.Empty(offers.Created[0].Appends);
            Assert.Empty(offers.Created[0].Finalized);
            Assert.Empty(offers.Created[0].Publications);
            Assert.Empty(offers.Created[0].DefinedJobs);
        }

        //◆ Crash across verify/commit/delete; failed deletion stays owed and retained stills/shared consumers
        //◆ remain intact.
        [Fact]
        public void ReconcileExecution_RecordsVerifiedArtifactBeforeObservedInputAbsence()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var video = new ScriptedVideo();
            var files = new ScriptedWorkFiles();
            //◆ The producer's own shape, binding the exact bytes this job's accepted standing already names.
            video.ScriptAnswer(ScriptedVideo.Verified("C:\\data\\exec-01\\videos\\job-1-attempt-1.mp4",
                PublishedBytes()));
            Settling(read, ProgressRow(4, "job-1", "attempt-1", JobStanding.Processing));
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, Union(),
                new ScriptedOutcomePolicy(), Assessed(), video, files);
            ExecutionBinding binding = Binding("exec-01", "activation-01");
            Reached(recovery, Request(binding));
            //◆ The artifact this record will name is appended before the completion that stands on it.
            Assert.Equal(new[] { "artifact:video/job-1.mp4", "progress:job-1/Completed" },
                offers.Created[0].Appends);
            //◆ No input was reclaimed on a completion this pass only proposed: the frame is removed in a later
            //◆  pass, once the record itself holds that accepted completion.
            Assert.Empty(files.Removed);

            //◆ That accepted completion now stands, and the one frame it stands in for is reclaimed exactly
            //◆  once, while the frame a retained still also consumes is left intact.
            var after = new RecordCourseOffers();
            var afterRead = new ScriptedRecordRead();
            var afterFiles = new ScriptedWorkFiles();
            Settling(afterRead, ProgressRow(4, "job-1", "attempt-1", JobStanding.Completed),
                StillRow(5, "still-1", "frame-b"));
            Reached(Recovery(after, new RecoveryCustody(), afterRead, Union(), new ScriptedOutcomePolicy(),
                Assessed(), new ScriptedVideo(), afterFiles), Request(binding));
            Assert.Equal(new[] { "frame-a" }, afterFiles.Removed);
            Assert.Equal(new[] { "absence:frame-a" }, after.Created[0].Appends);
        }

        [Fact]
        public void ReconcileExecution_RemovesAFrameOnce_WhenTwoAcceptedWindowsShareIt()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var files = new ScriptedWorkFiles();
            VideoJob job = Job("job-1", "window-a", "window-b");
            read.ScriptRows(Rows(WindowRow(1, "window-a", "frame-a"), WindowRow(2, "window-b", "frame-a"),
                CaptureClosedRow(3, job.WindowIds), JobRow(4, job),
                ProgressRow(5, job.JobId, "attempt-1", JobStanding.Completed)), RecordReadStatus.End);
            read.ScriptCommandRows(CommandRows(LifecycleRow(1, "cause-1", null, Latched("term-1", "cause-1"))),
                RecordReadStatus.End);
            var union = new ScriptedWindowUnion();
            union.ScriptJobs(ImmutableArray.Create(job));
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, union,
                new ScriptedOutcomePolicy(), Assessed(), new ScriptedVideo(), files);

            Reached(recovery, Request(Binding("exec-01", "activation-01")));

            Assert.Equal(new[] { "frame-a" }, files.Removed);
            Assert.Equal(new[] { "absence:frame-a" }, Assert.Single(offers.Created).Appends);
            Assert.Equal(ReconcileStatus.Settled, recovery.Retire(Healthy(), CancellationToken.None).Status);
        }


        //◆ Use the shared pure Review assessment, then exact stable source pair; no Finalized prerequisite for
        //◆ its own input.
        [Fact]
        public void ReconcileExecution_ComputesCompletenessBeforeFinalizedWithoutCycle()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var completeness = new ScriptedCompleteness();
            var files = new ScriptedWorkFiles();
            completeness.ScriptAssessment(ScriptedCompleteness.Established(EvidenceCompleteness.Degraded));
            Finished(read);
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, Union(),
                new ScriptedOutcomePolicy(), completeness, new ScriptedVideo(), files);
            Assert.Equal(ReconcileStatus.Settled,
                recovery.ReconcileExecution(Request(Binding("exec-01", "activation-01")),
                    CancellationToken.None).Status);
            //◆ The shared assessor decided once, from this execution's own frozen policy and the rows both
            //◆  folds read. Finalized is NOT one of its inputs, so there is no cycle to break.
            CompletenessFacts asked = Assert.Single(completeness.Asked);
            Assert.Equal("policy-digest-01", asked.Policy.Digest);
            Assert.Equal(new[] { "window-a" }, WindowCoverageIds(asked.Windows));
            Assert.Equal(new[] { "job-1" }, JobIds(asked.Jobs));
            Assert.True(asked.CaptureClosed);
            Assert.Single(asked.Commands);
            //◆ The finalization carries that exact assessed completeness and the accepted Evidence prefix, and
            //◆  the publications follow it rather than preceding it.
            FinalizedFact bound = Assert.Single(offers.Created[0].Finalized);
            Assert.Equal(EvidenceCompleteness.Degraded, bound.Completeness);
            Assert.Equal(RecordStream.Evidence, bound.Evidence.Stream);
            //◆ And the recording's own logical closure precedes that finalization, because the record states
            //◆  a closed recording as the prerequisite a finalization stands on.
            Assert.Equal(new[] { "recording-closed:recovered-recording-closed-exec-01",
                "handoff:recovered-handoff-exec-01",
                "finalized:recovered-finalized-exec-01",
                "publication:Local/Verified", "publication:Configured/Verified" }, offers.Created[0].Appends);
            //◆ The local copy was asked for the exact final Commands boundary the finalization itself answered,
            //◆  into this execution's own stage, and the configured namespace went to the destination.
            Assert.Equal(new[] { Destination }, files.Published);
            Assert.Equal(new[] { "C:\\published\\.staging-exec-01" }, offers.Created[0].Stages);
        }

        //◆ The coverage this recovery hands the shared assessor states an unestablished command observation as
        //◆  unestablished. An admission-only command carries no observation of its own, and its admission START
        //◆  is not one: handing that over would state a command observed at the instant it was admitted, which
        //◆  no observer recorded, and a consumer comparing an interval against it cannot tell the difference.
        //◇ Review's own read of this same carrier already answers null for this exact input
        //◇ (ReviewRetrieval.CoverageOf), so the two producers of one assessed value agree only this way.
        [Fact]
        public void ReconcileExecution_StatesAnUnobservedCommandAsUnestablished_InTheCoverageItAssesses()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var completeness = new ScriptedCompleteness();
            ObservationTime started = Finding(5500000L);
            Finished(read);
            //◆ The one command this prefix holds was admitted and never observed again — no result and no
            //◆  observations — and its admission start IS recorded, so a substitution has a real value
            //◆  available to make and this case fails if the coverage carries it.
            read.ScriptCommandRows(CommandRows(
                CommandRow(1, AdmittedOnly("admission-1", 1, started)),
                LifecycleRow(2, "cause-1", null, Latched("term-1", "cause-1"))), RecordReadStatus.End);
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, Union(),
                new ScriptedOutcomePolicy(), completeness, new ScriptedVideo(), new ScriptedWorkFiles());
            Reached(recovery, Request(Binding("exec-01", "activation-01")));

            Assert.True(completeness.Asked.Count == 1, "the shared assessor was asked "
                + completeness.Asked.Count + " times, so this case never reached the coverage it is about");
            CommandCoverage covered = Assert.Single(Assert.Single(completeness.Asked).Commands);
            Assert.Equal("admission-1", covered.Command.AdmissionId);
            Assert.Equal(CommandStage.Admitted, covered.Stage);
            Assert.Null(covered.Observed);
        }

        //◆ The closure this settlement authors carries the EXACT accepted terminal basis the facts already
        //◆ elected, this worker's own single reading, and an identity deterministic from the execution alone.
        //◇ No live normal end, no exit instant and no process claim: one logical closure of a recording whose
        //◇ producer stopped without closing it.
        [Fact]
        public void ReconcileExecution_ClosesTheRecordingOnItsOwnAcceptedTerminalBasis_BeforeFinalizing()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var files = new ScriptedWorkFiles();
            Finished(read);
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, Union(),
                new ScriptedOutcomePolicy(), Assessed(), new ScriptedVideo(), files);
            Assert.Equal(ReconcileStatus.Settled, recovery.ReconcileExecution(
                Request(Binding("exec-01", "activation-01")), CancellationToken.None).Status);
            RecordingClosure closed = Assert.Single(offers.Created[0].Closures);
            Assert.Equal("recovered-recording-closed-exec-01", closed.Identity);
            //◆ The accepted terminal's own basis, not a restated or invented one.
            Assert.Equal(BasisKind.Lifecycle, closed.Terminal.Kind);
            Assert.Equal("cause-1", closed.Terminal.FactId);
            //◆ This worker's own reading, and the SAME reading the finalization carries: one clock read per pass.
            Assert.NotNull(closed.Observed);
            Assert.Same(closed.Observed, Assert.Single(offers.Created[0].Finalized).Observed);
        }

        //◆ A closure this record already holds is PRESERVED: nothing is authored over it, whoever established
        //◆ it, and the finalization still proceeds on it.
        //◇ This is also the restart path: an accepted closure is read back from the Commands prefix rather than
        //◇ from any memory of the process that wrote it.
        [Fact]
        public void ReconcileExecution_AuthorsNoClosure_WhenItsRecordAlreadyHoldsOne()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            Finished(read);
            //◆ Both halves of this arrangement state the same world: the prefix holds a closure, so the course
            //◆  that must honour a finalization's prerequisite knows it stands too.
            offers.ScriptRecordingAlreadyClosed();
            read.ScriptCommandRows(CommandRows(
                CommandRow(1, Accepted("admission-1", 1, CommandStage.Completed, CommandIntent.EnterText,
                    Session("session-1", 1), ObjectiveResultKind.Failed)),
                LifecycleRow(2, "cause-1", null, Latched("term-1", "cause-1")),
                ClosureRow(3, "closure-of-its-own-producer")), RecordReadStatus.End);
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, Union(),
                new ScriptedOutcomePolicy(), Assessed(), new ScriptedVideo(), new ScriptedWorkFiles());
            Assert.Equal(ReconcileStatus.Settled, recovery.ReconcileExecution(
                Request(Binding("exec-01", "activation-01")), CancellationToken.None).Status);
            Assert.Empty(offers.Created[0].Closures);
            //◆ The finalization still happened, so the existing closure was taken as the prerequisite it is.
            Assert.Single(offers.Created[0].Finalized);
            Assert.DoesNotContain("recording-closed:recovered-recording-closed-exec-01",
                offers.Created[0].Appends);
        }

        //◆ A closure whose acknowledgement was lost is submitted AGAIN with its own payload — same identity and
        //◆ same observation — because a newer instant under that one identity is a different payload for the
        //◆ same key, which this record conflicts on for ever. The host clock genuinely advances between passes.
        [Fact]
        public void ReconcileExecution_ResubmitsTheSameClosurePayload_WhenItsAcknowledgementWasLost()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var host = new ScriptedHostObservation();
            host.ScriptAdvancing();
            //◆ The first closure is never acknowledged; the next one is accepted.
            offers.ScriptClosureAnswers(ScriptedCourse.Unacknowledged(), ScriptedCourse.Accepted());
            Finished(read);
            var custody = new RecoveryCustody();
            IRecovery recovery = Recovery(offers, custody, read, Union(), new ScriptedOutcomePolicy(),
                Assessed(), new ScriptedVideo(), new ScriptedWorkFiles(), new ScriptedQualifier(),
                new ScriptedProcessRead(), host);
            ExecutionBinding binding = Binding("exec-01", "activation-01");
            //◆ The uncertain closure is this pass's answer, and nothing is finalized on it.
            Assert.NotEqual(ReconcileStatus.Settled,
                recovery.ReconcileExecution(Request(binding), CancellationToken.None).Status);
            Assert.Single(offers.Created[0].Closures);
            Assert.Empty(offers.Created[0].Finalized);

            Assert.Equal(ReconcileStatus.Settled,
                recovery.ReconcileExecution(Request(binding), CancellationToken.None).Status);
            //◆ Two submissions of ONE business fact, not two facts: same identity, same basis, same instant.
            Assert.Equal(2, offers.Created[0].Closures.Count);
            RecordingClosure first = offers.Created[0].Closures[0];
            RecordingClosure again = offers.Created[0].Closures[1];
            Assert.Equal(first.Identity, again.Identity);
            Assert.Equal(first.Terminal.FactId, again.Terminal.FactId);
            Assert.Same(first.Observed, again.Observed);
            //◆ The clock really did move between the passes, so that sameness is the mechanism's own.
            Assert.Equal(2, host.Reads);
            Assert.Single(offers.Created[0].Finalized);
        }

        //◆ The stage carries the PAYLOADS the accepted pair names, not only the pair. Every retained qualified
        //◆ artifact that prefix holds is copied beside it, before any namespace is sealed.
        [Fact]
        public void ReconcileExecution_StagesEveryRetainedPayloadTheAcceptedPairNames_BeforeSealingIt()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var files = new ScriptedWorkFiles();
            Staging(read);
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, Union(),
                new ScriptedOutcomePolicy(), Assessed(), new ScriptedVideo(), files);
            Assert.Equal(ReconcileStatus.Settled, recovery.ReconcileExecution(
                Request(Binding("exec-01", "activation-01")), CancellationToken.None).Status);
            //◆ Exactly the artifacts the prefix names, by their own recorded relative paths, in order. Never a
            //◆  wildcard sweep and never an unqualified frame.
            Assert.Equal(new[] { "videos/job-1.mp4", "stills/still-1.jpg" }, files.Staged);
            //◆ Verified only once both the pair and its payloads stand, and the configured seal follows.
            Assert.Equal(new[] { "recording-closed:recovered-recording-closed-exec-01",
                "handoff:recovered-handoff-exec-01",
                "finalized:recovered-finalized-exec-01",
                "publication:Local/Verified", "publication:Configured/Verified" }, offers.Created[0].Appends);
            Assert.Equal(new[] { Destination }, files.Published);
        }

        //◆ A payload that cannot be copied prevents a Verified publication: the local standing is Failed, NO
        //◆ configured namespace is attempted over it, and the answer names the obligation instead of settling.
        //◇ AlreadyPresent is not success either — a stage name taken whose bytes were never verified against
        //◇ the accepted binding is exactly the retry that must not turn green.
        [Fact]
        public void ReconcileExecution_PublishesNoConfiguredNamespace_WhenARetainedPayloadCannotBeStaged()
        {
            foreach (OutputPublicationStanding unusable in new[]
                { OutputPublicationStanding.Refused, OutputPublicationStanding.Unknown,
                    OutputPublicationStanding.AlreadyPresent })
            {
                var offers = new RecordCourseOffers();
                var read = new ScriptedRecordRead();
                var files = new ScriptedWorkFiles();
                files.ScriptStagedPayloads(OutputPublicationStanding.Published, unusable);
                Staging(read);
                IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, Union(),
                    new ScriptedOutcomePolicy(), Assessed(), new ScriptedVideo(), files);
                ReconcileAnswer answer = recovery.ReconcileExecution(
                    Request(Binding("exec-01", "activation-01")), CancellationToken.None);
                Assert.True(answer.Status == ReconcileStatus.Pending,
                    unusable + " answered " + answer.Status + ": " + answer.Reason);
                //◆ Both payloads were still attempted, so the refusal is the copy's own answer and not an
                //◆  early exit that never asked for the second one.
                Assert.Equal(new[] { "videos/job-1.mp4", "stills/still-1.jpg" }, files.Staged);
                //◆ NO publication fact is recorded for an unresolved standing. Its identity is fixed for this
                //◆  execution, so a Failed payload under it would conflict with the Verified one for ever and
                //◆  the arm could never complete. The obligation is answered instead.
                Assert.Equal(new[] { "recording-closed:recovered-recording-closed-exec-01",
                    "handoff:recovered-handoff-exec-01",
                    "finalized:recovered-finalized-exec-01" }, offers.Created[0].Appends);
                Assert.Empty(offers.Created[0].Publications);
                //◆ Nothing was sealed into the configured destination, so no FOREIGN namespace is ever
                //◆  touched. This execution's OWN partial stage is a different matter: it is released so the
                //◆  next pass copies into an empty one, which is exactly what unblocks the retry.
                Assert.Empty(files.Published);
                Assert.Equal(new[] { "C:\\published\\.staging-exec-01" }, files.RemovedStages);
            }
        }

        //◆ A rename whose reply was lost has already moved this execution's directory into its namespace, so a
        //◆ retry finds the namespace standing and no stage to seal. That is a CONVERGED publication: it is
        //◆ established READ-ONLY from the configured parent with this execution's own original binding, and
        //◆ nothing is published, copied or repaired a second time.
        [Fact]
        public void ReconcileExecution_ConvergesOnItsOwnConfiguredNamespace_WhenTheRenameReplyWasLost()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var files = new ScriptedWorkFiles();
            Staging(read);
            //◆ Its local copy was already verified and recorded before the rename, which is exactly the state
            //◆  a lost rename reply leaves behind, so this pass stages nothing again.
            Staged(read);
            //◆ Its own exact pair and finalization already stand under the configured parent, and both of the
            //◆  payloads its prefix names are exactly the accepted bytes there.
            read.ScriptPublishedNamespace(read.PublishedPair(Binding("exec-01", "activation-01")));
            files.ScriptPublishedPayloads(Disposition.Observed);
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, Union(),
                new ScriptedOutcomePolicy(), Assessed(), new ScriptedVideo(), files);
            Assert.Equal(ReconcileStatus.Settled, recovery.ReconcileExecution(
                Request(Binding("exec-01", "activation-01")), CancellationToken.None).Status);
            //◆ Established by reading, not by publishing: no staged namespace was submitted at all.
            Assert.Empty(files.Published);
            Assert.True(read.NamespaceReads > 0, "the namespace must be established by its own public read");
            //◆ Each payload its own prefix names was asked about, by its own recorded relative path.
            Assert.Equal(new[] { "videos/job-1.mp4", "stills/still-1.jpg" }, files.Verified);
            //◆ Nothing was copied into the published namespace: a copy could fill a payload that is missing.
            Assert.Empty(files.Staged);
            //◆ ONLY the configured standing is newly recorded. This recording was already closed and already
            //◆  finalized, so nothing closes or finalizes a second time.
            Assert.Equal(new[] { "publication:Configured/Verified" }, offers.Created[0].Appends);
            //◆ And the emptied stage shell is given back by this caller, which owns it.
            Assert.Single(files.RemovedStages);
        }

        //◆ A namespace that is NOT this execution's own finished work never becomes green and is never
        //◆ modified: a payload that is absent, and one that cannot be established, both leave the arm owed
        //◆ with no publication fact recorded — and a later pass that finds it whole settles once.
        [Fact]
        public void ReconcileExecution_PublishesNothing_WhenTheConfiguredNamespaceIsNotItsOwnWork()
        {
            foreach (Disposition unusable in new[] { Disposition.Absent, Disposition.Unavailable })
            {
                var offers = new RecordCourseOffers();
                var read = new ScriptedRecordRead();
                var files = new ScriptedWorkFiles();
                Staging(read);
                Staged(read);
                read.ScriptPublishedNamespace(read.PublishedPair(Binding("exec-01", "activation-01")));
                files.ScriptPublishedPayloads(unusable);
                //◆ The seal itself answers AlreadyPresent, so the only question is what actually stands there.
                files.ScriptNamespace(OutputPublicationStanding.AlreadyPresent);
                IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, Union(),
                    new ScriptedOutcomePolicy(), Assessed(), new ScriptedVideo(), files);
                ReconcileAnswer answer = recovery.ReconcileExecution(
                    Request(Binding("exec-01", "activation-01")), CancellationToken.None);
                Assert.True(answer.Status == ReconcileStatus.Pending,
                    unusable + " answered " + answer.Status + ": " + answer.Reason);
                //◆ NO publication fact at all under its fixed identity, so a later healthy pass can still
                //◆  record the settled standing instead of conflicting with an unresolved one.
                Assert.Empty(offers.Created[0].Publications);
                Assert.DoesNotContain("publication:Configured/Verified", offers.Created[0].Appends);
                //◆ The namespace was left exactly as it stands: nothing copied into it and nothing removed.
                Assert.Empty(files.Staged);
                Assert.Empty(files.RemovedStages);
            }
        }

        //◆ A copy that did not verify leaves this execution's OWN partial stage, which the record refuses to
        //◆ extend or overwrite. So that stage is RELEASED before the obligation is answered, and the next
        //◆ pass copies into an empty one and settles — instead of meeting the same partial stage for ever.
        [Fact]
        public void ReconcileExecution_ReleasesItsOwnPartialStage_SoTheNextPassCanCopyAndSettle()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var files = new ScriptedWorkFiles();
            var video = new ScriptedVideo();
            Staging(read);
            //◆ The first pass places the video payload and then fails on the still, so what stands in the
            //◆  stage is a partial copy of its own making.
            files.ScriptStagedPayloads(OutputPublicationStanding.Published, OutputPublicationStanding.Refused);
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, Union(),
                new ScriptedOutcomePolicy(), Assessed(), video, files);
            ExecutionBinding binding = Binding("exec-01", "activation-01");
            ReconcileAnswer owed = recovery.ReconcileExecution(Request(binding), CancellationToken.None);
            Assert.Equal(ReconcileStatus.Pending, owed.Status);
            //◆ Its own partial stage was given back, observed, before this answer: that is what unblocks the
            //◆  retry. Nothing was published and no publication standing was recorded.
            Assert.Single(files.RemovedStages);
            Assert.Contains("released", owed.Reason);
            Assert.Empty(files.Published);
            Assert.Empty(offers.Created[0].Publications);

            //◆ The next pass copies into an empty stage and settles. No encode is repeated for it.
            files.ScriptStagedPayloads(OutputPublicationStanding.Published);
            Assert.Equal(ReconcileStatus.Settled,
                recovery.ReconcileExecution(Request(binding), CancellationToken.None).Status);
            Assert.Empty(video.Encodes);
            Assert.Equal(new[] { Destination }, files.Published);
            Assert.Equal(new[] { PublicationScope.Local, PublicationScope.Configured },
                Scoped(offers.Created[0].Publications));
        }

        //◆ A durable local Verified fact is a PAST verification, not proof that the transient stage still
        //◆ stands. So when the stage is gone and the configured namespace is NOT this execution's own work,
        //◆ the stage is rebuilt once from the already sealed origin and sealed again — rather than skipping
        //◆ the copy for ever because a past fact exists.
        //◇ Rebuilt from the same stable prefixes and the same recorded artifacts: nothing is re-encoded, and
        //◇ the local fact is never appended a second time under its own fixed identity.
        [Fact]
        public void ReconcileExecution_RebuildsItsOwnStage_WhenAPastLocalFactOutlivedIt()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var files = new ScriptedWorkFiles();
            var video = new ScriptedVideo();
            Staging(read);
            Staged(read);
            //◆ Nothing stands at the namespace, and the FIRST seal refuses because the stage it expected is
            //◆  gone. Once the stage is rebuilt, the second seal publishes it.
            files.ScriptNamespaces(OutputPublicationStanding.Refused, OutputPublicationStanding.Published);
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, Union(),
                new ScriptedOutcomePolicy(), Assessed(), video, files);
            Assert.Equal(ReconcileStatus.Settled, recovery.ReconcileExecution(
                Request(Binding("exec-01", "activation-01")), CancellationToken.None).Status);
            //◆ The stage was rebuilt: both payloads its own prefix names were placed again, from the record.
            Assert.Equal(new[] { "videos/job-1.mp4", "stills/still-1.jpg" }, files.Staged);
            //◆ Nothing was re-encoded to do it.
            Assert.Empty(video.Encodes);
            //◆ Sealed on the second submission, and the local fact was NOT appended again.
            Assert.Equal(2, files.Published.Count);
            Assert.Equal(new[] { "publication:Configured/Verified" }, offers.Created[0].Appends);
            //◆ A rebuild is a bounded step, not a retry loop: the namespace is read ONLY while establishing
            //◆  whether it already holds this work, which this scripted path needs twice (before and after
            //◆  the first refused seal), never unboundedly.
            Assert.True(read.NamespaceReads <= 3,
                "a rebuild must stay a small bounded cost, not an unbounded retry loop: "
                    + read.NamespaceReads + " namespace reads");
            //◆ And this execution's OWN prefix pair is folded exactly once, whatever the configured arm then
            //◆  does to converge: no rebuild re-reads the origin.
            Assert.Equal(1, read.SourceReads - read.NamespaceReads);
        }

        //◆ A genuinely EMPTY retained artifact membership is the known fact that only the pair must stand in
        //◆ the namespace, so the pair alone converges it and nothing is asked about or staged.
        //◇ The UNREAD (missing membership) case is treated as unestablished rather than empty in the same
        //◇ place, because this answer gates an irreversible Verified standing. That negative is not reachable
        //◇ through this seam: a pass with no artifact membership also has no evidence prefix, so the prefix
        //◇ comparison refuses first. The distinction is held in source and stated here, not faked as a case.
        [Fact]
        public void ReconcileExecution_ConvergesOnThePairAlone_WhenItsPrefixNamesNoRetainedPayload()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var files = new ScriptedWorkFiles();
            Finished(read);
            Staged(read);
            read.ScriptPublishedNamespace(read.PublishedPair(Binding("exec-01", "activation-01")));
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, Union(),
                new ScriptedOutcomePolicy(), Assessed(), new ScriptedVideo(), files);
            Assert.Equal(ReconcileStatus.Settled, recovery.ReconcileExecution(
                Request(Binding("exec-01", "activation-01")), CancellationToken.None).Status);
            //◆ Nothing to verify, so nothing was asked about, and no payload was staged or published.
            Assert.Empty(files.Verified);
            Assert.Empty(files.Staged);
            Assert.Empty(files.Published);
            Assert.Equal(new[] { "publication:Configured/Verified" }, offers.Created[0].Appends);
        }

        [Fact]
        public void ReadRetainedBindings_ListsOnlyActualUnclosedNativeCourses()
        {
            var offers = new RecordCourseOffers();
            var custody = new RecoveryCustody();
            IRecovery recovery = Recovery(offers, custody);
            Assert.Empty(recovery.ReadRetainedBindings());
            Reached(recovery, Request(Binding("exec-01", "activation-01")));
            Reached(recovery, Request(Binding("exec-02", "activation-01")));
            //◆ Exactly the taken courses, once each: an exact retry takes no second course and grows no list.
            Reached(recovery, Request(Binding("exec-01", "activation-01")));
            Assert.Equal(new[] { "exec-01", "exec-02" }, Executions(recovery.ReadRetainedBindings()));
            Assert.Equal(2, offers.Created.Count);
            //◆ A confirmed Close is the only thing that shortens it.
            Assert.Equal(ReconcileStatus.Settled, recovery.Retire(Healthy(), CancellationToken.None).Status);
            Assert.Empty(recovery.ReadRetainedBindings());
        }

        [Fact]
        public void Retire_DisclosesEveryUnclosedCourseWithoutClearingTimedOutNativeCustody()
        {
            var offers = new RecordCourseOffers();
            var custody = new RecoveryCustody();
            IRecovery recovery = Recovery(offers, custody);
            Reached(recovery, Request(Binding("exec-01", "activation-01")));
            Reached(recovery, Request(Binding("exec-02", "activation-01")));
            ScriptedCourse held = offers.Created[0];
            ScriptedCourse healthy = offers.Created[1];
            held.ScriptClose(ScriptedCourse.StillHeld(RecordFault.Busy));
            ReconcileAnswer disclosed = recovery.Retire(Healthy(), CancellationToken.None);
            Assert.Equal(ReconcileStatus.Pending, disclosed.Status);
            Assert.True(disclosed.NativeCustodyOwed);
            Assert.Equal(new[] { ReconcilePending.NativeCustodyOwed }, disclosed.Pending);
            //◆ The independently healthy course closed in the same pass; only the held one stays retained.
            Assert.Equal(1, healthy.Closes);
            Assert.Equal(new[] { "exec-01" }, Executions(recovery.ReadRetainedBindings()));
            //◆ A lapsed cut and a withdrawn caller still attempt the close and still cannot clear the custody.
            Assert.Equal(ReconcileStatus.Pending, recovery.Retire(Lapsed, CancellationToken.None).Status);
            using (var withdrawn = new CancellationTokenSource())
            {
                withdrawn.Cancel();
                Assert.Equal(ReconcileStatus.Pending, recovery.Retire(Healthy(), withdrawn.Token).Status);
            }
            Assert.Equal(new[] { "exec-01" }, Executions(recovery.ReadRetainedBindings()));
            //◆ Once that owner's own Close actually observes both streams closed, custody clears.
            held.ScriptClose(ScriptedCourse.BothClosed());
            Assert.Equal(ReconcileStatus.Settled, recovery.Retire(Healthy(), CancellationToken.None).Status);
            Assert.Empty(recovery.ReadRetainedBindings());
        }

        [Fact]
        public void Retire_WithholdsFrameSweepAfterMediaFailureAndReportsIndependentDebtFirst()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var cleanup = new ScriptedFrameCleanup();
            var encoder = new ScriptedVideoRetirement();
            var qualifier = new ScriptedQualificationRetirement();
            encoder.ScriptStatus(VideoRetirementStatus.Failed);
            qualifier.ScriptStatus(QualificationRetirement.Owed);
            Settling(read, StillRow(5, "still-1", "frame-b"));
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, Union(), Assessed(),
                new ScriptedWorkFiles(), cleanup, encoder, qualifier);
            Reached(recovery, Request(Binding("exec-01", "activation-01")));
            ScriptedCourse course = Assert.Single(offers.Created);
            course.ScriptClose(ScriptedCourse.StillHeld(RecordFault.Busy));

            ReconcileAnswer owed = recovery.Retire(Healthy(), CancellationToken.None);
            Assert.Equal(ReconcileStatus.Pending, owed.Status);
            Assert.True(owed.NativeCustodyOwed);
            Assert.Single(recovery.ReadRetainedBindings());
            Assert.Empty(cleanup.Swept);

            course.ScriptClose(ScriptedCourse.BothClosed());
            Assert.True(recovery.Retire(Healthy(), CancellationToken.None).NativeCustodyOwed);
            Assert.Empty(recovery.ReadRetainedBindings());

            qualifier.ScriptStatus(QualificationRetirement.Retired);
            ReconcileAnswer residue = recovery.Retire(Healthy(), CancellationToken.None);
            Assert.Equal(ReconcileStatus.Unavailable, residue.Status);
            Assert.False(residue.NativeCustodyOwed);
            Assert.Equal(new[] { ReconcilePending.CleanupOwed }, residue.Pending);
            Assert.Empty(cleanup.Swept);
        }

        //◆ An owner this execution's own prefix never established evidence for still takes and opens its
        //◆  course, folds its own facts, and says exactly which arm it could not reach — here, its real
        //◆  completeness assessor's own unestablished answer — instead of finalizing on an unassessed prefix.
        //◆ Pending keeps NativeCustodyOwed true, so the course it opened is disclosed rather than abandoned,
        //◆  and Retire still closes exactly what that pass opened.
        [Fact]
        public void ReconcileExecution_TakesAndOpensItsCourse_ThenNamesTheArmItCannotReach()
        {
            var offers = new RecordCourseOffers();
            var custody = new RecoveryCustody();
            IRecovery recovery = Recovery(offers, custody);
            ExecutionBinding binding = Binding("exec-01", "activation-01");
            ReconcileAnswer owed = recovery.ReconcileExecution(Request(binding), CancellationToken.None);
            Assert.Equal(ReconcileStatus.Pending, owed.Status);
            Assert.True(owed.NativeCustodyOwed);
            Assert.Contains(ReconcilePending.NativeCustodyOwed, owed.Pending);
            Assert.Contains("evidence completeness is not established", owed.Reason);
            ScriptedCourse course = Assert.Single(offers.Created);
            Assert.Equal(1, course.Opens);
            Assert.Equal(RecordOpenPurpose.Recovery, course.OpenedPurpose);
            Assert.Same(binding, course.OpenedBinding);
            Assert.Equal(new[] { "exec-01" }, Executions(recovery.ReadRetainedBindings()));
            Assert.Equal(ReconcileStatus.Settled, recovery.Retire(Healthy(), CancellationToken.None).Status);
            Assert.Equal(1, course.Closes);
        }

        [Fact]
        public void ReconcileExecution_ReportsTheCoursesOwnOpenStanding_AndKeepsTheRetainedCustody()
        {
            var refusals = new[]
            {
                RecordOpenStatus.Busy, RecordOpenStatus.Refused, RecordOpenStatus.Unavailable,
                RecordOpenStatus.Expired, RecordOpenStatus.Cancelled,
            };
            var expected = new[]
            {
                ReconcileStatus.Busy, ReconcileStatus.Refused, ReconcileStatus.Unavailable,
                ReconcileStatus.Expired, ReconcileStatus.Cancelled,
            };
            for (int i = 0; i < refusals.Length; i++)
            {
                var offers = new RecordCourseOffers();
                var custody = new RecoveryCustody();
                offers.ScriptOpen(ScriptedCourse.Unopened(refusals[i], RecordFault.Busy));
                IRecovery recovery = Recovery(offers, custody);
                ReconcileAnswer answer = recovery.ReconcileExecution(
                    Request(Binding("exec-01", "activation-01")), CancellationToken.None);
                Assert.True(answer.Status == expected[i],
                    "open " + refusals[i] + " answered " + answer.Status);
                Assert.True(answer.NativeCustodyOwed, "open " + refusals[i] + " hid its retained custody");
                Assert.Equal(new[] { "exec-01" }, Executions(recovery.ReadRetainedBindings()));
            }
        }

        [Fact]
        public void ReconcileExecution_RefusesAForeignOrIncompleteRequest_AndTakesNoCourse()
        {
            var offers = new RecordCourseOffers();
            var custody = new RecoveryCustody();
            IRecovery recovery = Recovery(offers, custody);
            var refused = new[]
            {
                recovery.ReconcileExecution(null, CancellationToken.None),
                recovery.ReconcileExecution(new ReconcileRequest(null, Healthy()), CancellationToken.None),
                recovery.ReconcileExecution(Request(new ExecutionBinding(null, "exec-01", "activation-01")), CancellationToken.None),
                recovery.ReconcileExecution(Request(Binding("", "activation-01")), CancellationToken.None),
                recovery.ReconcileExecution(Request(new ExecutionBinding(new StorageRoot("C:\\other-root"), "exec-01", "activation-01")), CancellationToken.None),
            };
            for (int i = 0; i < refused.Length; i++)
            {
                Assert.True(refused[i].Status == ReconcileStatus.Refused,
                    "refusal " + i + " answered " + refused[i].Status);
                Assert.False(refused[i].NativeCustodyOwed, "refusal " + i + " claimed custody it never took");
            }
            //◆ An ended cut is reported as itself and still takes no course.
            Assert.Equal(ReconcileStatus.Expired, recovery.ReconcileExecution(
                new ReconcileRequest(Binding("exec-01", "activation-01"), Lapsed), CancellationToken.None).Status);
            using (var withdrawn = new CancellationTokenSource())
            {
                withdrawn.Cancel();
                Assert.Equal(ReconcileStatus.Cancelled, recovery.ReconcileExecution(
                    Request(Binding("exec-01", "activation-01")), withdrawn.Token).Status);
            }
            Assert.Empty(offers.Created);
            Assert.Empty(recovery.ReadRetainedBindings());
        }

        //◆ One execution's held open never gates another's: the second execution takes and opens its own course
        //◆  while the first course's Open has not returned.
        //◇ The first Open is held inside the subject's own call, on this thread, by a scripted course that
        //◇  re-enters the subject before answering. A held call that the subject could only serve by releasing a
        //◇  process-wide gate would deadlock or refuse here instead of answering.
        [Fact]
        public void ReconcileExecution_LetsAnIndependentExecutionTakeAndOpenItsCourse_UnderAHeldOpen()
        {
            var offers = new RecordCourseOffers();
            var custody = new RecoveryCustody();
            IRecovery recovery = Recovery(offers, custody);
            ReconcileAnswer inner = null;
            offers.ScriptOpen(ScriptedCourse.Unopened(RecordOpenStatus.Busy, RecordFault.Busy));
            var reentrant = new ReentrantOpenCourse(() =>
            {
                inner = recovery.ReconcileExecution(Request(Binding("exec-02", "activation-01")),
                    CancellationToken.None);
            });
            custody.Retain(Binding("exec-01", "activation-01"), reentrant, reentrant, reentrant);
            Assert.Equal(ReconcileStatus.Busy, recovery.ReconcileExecution(
                Request(Binding("exec-01", "activation-01")), CancellationToken.None).Status);
            Assert.Equal(1, reentrant.Opens);
            Assert.NotNull(inner);
            Assert.Equal(ReconcileStatus.Busy, inner.Status);
            Assert.True(inner.NativeCustodyOwed);
            Assert.Equal(new[] { "exec-01", "exec-02" }, Executions(recovery.ReadRetainedBindings()));
        }

        [Fact]
        public void ReconcileExecution_ReusesTheCanonicalCourse_AndRefusesAForeignActivationOfTheSameExecution()
        {
            var offers = new RecordCourseOffers();
            var custody = new RecoveryCustody();
            IRecovery recovery = Recovery(offers, custody);
            offers.ScriptOpen(ScriptedCourse.Unopened(RecordOpenStatus.Busy, RecordFault.Busy));
            Assert.Equal(ReconcileStatus.Busy, recovery.ReconcileExecution(
                Request(Binding("exec-01", "activation-01")), CancellationToken.None).Status);
            Assert.Equal(ReconcileStatus.Busy, recovery.ReconcileExecution(
                Request(Binding("exec-01", "activation-01")), CancellationToken.None).Status);
            ScriptedCourse canonical = Assert.Single(offers.Created);
            Assert.Equal(2, canonical.Opens);
            ReconcileAnswer foreign = recovery.ReconcileExecution(
                Request(Binding("exec-01", "activation-02")), CancellationToken.None);
            Assert.Equal(ReconcileStatus.Busy, foreign.Status);
            Assert.True(foreign.NativeCustodyOwed);
            //◆ The foreign activation's constructed course was never retained and never opened.
            Assert.Equal(2, offers.Created.Count);
            Assert.Equal(0, offers.Created[1].Opens);
            Assert.Equal(new[] { "exec-01" }, Executions(recovery.ReadRetainedBindings()));
        }

        [Fact]
        public void ReconcileExecution_AnswersUnavailable_WhenNoUsableCourseIsConstructed()
        {
            var offers = new RecordCourseOffers();
            var custody = new RecoveryCustody();
            offers.ScriptNoCourse();
            IRecovery recovery = Recovery(offers, custody);
            ReconcileAnswer answer = recovery.ReconcileExecution(
                Request(Binding("exec-01", "activation-01")), CancellationToken.None);
            Assert.Equal(ReconcileStatus.Unavailable, answer.Status);
            Assert.False(answer.NativeCustodyOwed);
            Assert.Empty(recovery.ReadRetainedBindings());
        }

        [Fact]
        public void ReconcileExecution_RebuildsEachClosedCaptureJobOnce_FromOneForwardEvidenceFold()
        {
            var offers = new RecordCourseOffers();
            var custody = new RecoveryCustody();
            var read = new ScriptedRecordRead();
            var union = new ScriptedWindowUnion();
            ExecutionBinding binding = Binding("exec-01", "activation-01");
            read.ScriptRows(Rows(WindowRow(1, "window-a"), WindowRow(2, "window-b"),
                CaptureClosedRow(3, ImmutableArray.Create(new[] { "window-a", "window-b" }))),
                RecordReadStatus.End);
            union.ScriptJobs(Jobs("job-1", "job-2"));
            IRecovery recovery = Recovery(offers, custody, read, union);
            Reached(recovery, Request(binding));
            ScriptedCourse course = Assert.Single(offers.Created);
            //◆ Exactly the closed capture's own windows reached the received union, which merged once.
            Assert.Equal(1, union.Merges);
            Assert.Equal(new[] { "window-a", "window-b" }, WindowIds(union.Merged));
            Assert.Equal(new[] { "job-1", "job-2" }, course.DefinedJobs);
            //◆ One cursor, one forward walk, and its close observed before any job was appended.
            ScriptedEvidenceCursor cursor = Assert.Single(read.Opened);
            Assert.Equal(1, cursor.Closes);
            //◆ The cursor was released, so only the course itself still holds custody.
            Assert.Equal(new[] { "exec-01" }, Executions(recovery.ReadRetainedBindings()));
            Assert.Equal(ReconcileStatus.Settled, recovery.Retire(Healthy(), CancellationToken.None).Status);
        }

        [Fact]
        public void ReconcileExecution_AppendsOnlyTheJobsItsAcceptedPrefixDoesNotAlreadyHold()
        {
            var offers = new RecordCourseOffers();
            var custody = new RecoveryCustody();
            var read = new ScriptedRecordRead();
            var union = new ScriptedWindowUnion();
            ExecutionBinding binding = Binding("exec-01", "activation-01");
            read.ScriptRows(Rows(WindowRow(1, "window-a"),
                CaptureClosedRow(2, ImmutableArray.Create(new[] { "window-a" })), JobRow(3, "job-1")),
                RecordReadStatus.End);
            union.ScriptJobs(Jobs("job-1", "job-2"));
            IRecovery recovery = Recovery(offers, custody, read, union);
            Reached(recovery, Request(binding));
            Assert.Equal(new[] { "job-2" }, Assert.Single(offers.Created).DefinedJobs);
            //◆ A record answering Existing for an exact repeat is accepted, not treated as a rejection.
            offers.Created[0].ScriptWrite(new FactWriteAnswer(FactWriteStatus.Existing, RecordFault.None, null));
            Reached(recovery, Request(binding));
            Assert.Equal(new[] { "job-2", "job-2" }, offers.Created[0].DefinedJobs);
        }

        [Fact]
        public void ReconcileExecution_FormsNoJob_ForZeroUnclosedPartialOrUnestablishedCapture()
        {
            ImmutableArray<string> named = ImmutableArray.Create(new[] { "window-a" });
            for (int arrangement = 0; arrangement < 4; arrangement++)
            {
                var offers = new RecordCourseOffers();
                var custody = new RecoveryCustody();
                var read = new ScriptedRecordRead();
                var union = new ScriptedWindowUnion();
                ExecutionBinding binding = Binding("exec-01", "activation-01");
                if (arrangement == 0)
                    read.ScriptRows(Rows(CaptureClosedRow(1, ImmutableArray<string>.Empty)),
                        RecordReadStatus.End);
                else if (arrangement == 1)
                    read.ScriptRows(Rows(WindowRow(1, "window-a")), RecordReadStatus.End);
                else if (arrangement == 2)
                    read.ScriptRows(Rows(CaptureClosedRow(1, named)), RecordReadStatus.End);
                else
                    read.ScriptRows(Rows(WindowRow(1, "window-a"), CaptureClosedRow(2, named)),
                        RecordReadStatus.End);
                //◆ A genuinely empty closed set merges to an empty job set, and an unestablished union stays
                //◆  unestablished; neither becomes a healthy completed job.
                if (arrangement == 0) union.ScriptJobs(Jobs());
                else if (arrangement == 3) union.ScriptJobs(default(ImmutableArray<VideoJob>));
                else union.ScriptJobs(Jobs("job-1"));
                IRecovery recovery = Recovery(offers, custody, read, union);
                Reached(recovery, Request(binding));
                Assert.True(offers.Created[0].DefinedJobs.Count == 0,
                    "arrangement " + arrangement + " appended " + offers.Created[0].DefinedJobs.Count + " job(s)");
            }
        }

        //◆ A read standing other than the accepted end is answered as itself and forms no job, and its cursor is
        //◆  still closed and released.
        [Fact]
        public void ReconcileExecution_AnswersTheReadsOwnStanding_WhenTheFoldCannotReachTheAcceptedEnd()
        {
            var offers = new RecordCourseOffers();
            var custody = new RecoveryCustody();
            var read = new ScriptedRecordRead();
            var union = new ScriptedWindowUnion();
            ExecutionBinding binding = Binding("exec-01", "activation-01");
            read.ScriptRows(Rows(WindowRow(1, "window-a")), RecordReadStatus.Incomplete);
            union.ScriptJobs(Jobs("job-1"));
            IRecovery recovery = Recovery(offers, custody, read, union);
            ReconcileAnswer answer = recovery.ReconcileExecution(Request(binding), CancellationToken.None);
            Assert.Equal(ReconcileStatus.Unavailable, answer.Status);
            Assert.True(answer.NativeCustodyOwed);
            Assert.Equal(0, union.Merges);
            Assert.Equal(0, offers.Created[0].DefinedJobs.Count);
            Assert.Equal(1, Assert.Single(read.Opened).Closes);
            //◆ An Incomplete fold cannot certify cleanup membership, so retirement withholds.
            ReconcileAnswer retirement = recovery.Retire(Healthy(), CancellationToken.None);
            Assert.Equal(ReconcileStatus.Unavailable, retirement.Status);
            Assert.False(retirement.NativeCustodyOwed);
            Assert.Equal(new[] { ReconcilePending.CleanupOwed }, retirement.Pending);
        }

        //◇ A scripted Owed close is a controlled cursor, not an operating-system stall: this discriminates what
        //◇ this custody does with an unobserved close, never that a native close can hang.
        [Fact]
        public void ReconcileExecution_KeepsAnUnreturnedCursorRetained_WhileAnotherBindingStillProgresses()
        {
            var offers = new RecordCourseOffers();
            var custody = new RecoveryCustody();
            var read = new ScriptedRecordRead();
            var union = new ScriptedWindowUnion();
            ExecutionBinding binding = Binding("exec-01", "activation-01");
            read.ScriptRows(Rows(WindowRow(1, "window-a"),
                CaptureClosedRow(2, ImmutableArray.Create(new[] { "window-a" }))), RecordReadStatus.End);
            read.ScriptClose(ScriptedEvidenceCursor.Unreturned(RecordFault.Busy));
            union.ScriptJobs(Jobs("job-1"));
            IRecovery recovery = Recovery(offers, custody, read, union);
            Reached(recovery, Request(binding));
            ScriptedEvidenceCursor cursor = Assert.Single(read.Opened);
            //◆ A competing read of this same course is refused honestly while that cursor is owed.
            Assert.Equal(ReconcileStatus.Busy,
                recovery.ReconcileExecution(Request(binding), CancellationToken.None).Status);
            Assert.Equal(1, read.Opened.Count);
            //◆ An independent execution still takes, folds and finishes its own course beside the owed cursor.
            read.ScriptClose(ScriptedEvidenceCursor.Retired());
            ExecutionBinding other = Binding("exec-02", "activation-01");
            Reached(recovery, Request(other));
            Assert.Equal(new[] { "job-1" }, offers.Created[1].DefinedJobs);
            Assert.Equal(new[] { "exec-01", "exec-02" }, Executions(recovery.ReadRetainedBindings()));
            //◆ The streams closing does not discard the owned cursor: exec-01 stays retained.
            ReconcileAnswer disclosed = recovery.Retire(Healthy(), CancellationToken.None);
            Assert.Equal(ReconcileStatus.Pending, disclosed.Status);
            Assert.True(disclosed.NativeCustodyOwed);
            Assert.Equal(new[] { "exec-01" }, Executions(recovery.ReadRetainedBindings()));
            //◆ Only an actually observed Retired close of that exact cursor releases it.
            cursor.NextClose = ScriptedEvidenceCursor.Retired();
            Assert.Equal(ReconcileStatus.Settled, recovery.Retire(Healthy(), CancellationToken.None).Status);
            Assert.Empty(recovery.ReadRetainedBindings());
        }

        //◆ An open that hands back no cursor leaves no reservation behind, so the same course can be folded
        //◆  again rather than being wedged by a read that never existed.
        [Fact]
        public void ReconcileExecution_LeavesNoReservation_WhenTheEvidenceOpenHandsBackNoCursor()
        {
            var offers = new RecordCourseOffers();
            var custody = new RecoveryCustody();
            var read = new ScriptedRecordRead();
            var union = new ScriptedWindowUnion();
            ExecutionBinding binding = Binding("exec-01", "activation-01");
            //◆ The evidence prefix is established, so the fold does reach the open that hands nothing back.
            read.ScriptRows(Rows(WindowRow(1, "window-a"),
                CaptureClosedRow(2, ImmutableArray.Create(new[] { "window-a" }))), RecordReadStatus.End);
            read.ScriptOpen(RecordReadStatus.Unavailable, true);
            union.ScriptJobs(Jobs("job-1"));
            IRecovery recovery = Recovery(offers, custody, read, union);
            ReconcileAnswer answer = recovery.ReconcileExecution(Request(binding), CancellationToken.None);
            Assert.Equal(ReconcileStatus.Unavailable, answer.Status);
            Assert.True(answer.NativeCustodyOwed);
            Assert.Empty(read.Opened);
            Assert.Equal(0, offers.Created[0].DefinedJobs.Count);
            //◆ The pass was released, so a healthy retry of the same course folds and forms its jobs.
            read.ScriptOpen(RecordReadStatus.Read, false);
            Reached(recovery, Request(binding));
            Assert.Equal(new[] { "job-1" }, offers.Created[0].DefinedJobs);
            Assert.Equal(ReconcileStatus.Settled, recovery.Retire(Healthy(), CancellationToken.None).Status);
        }

        //◇ Admission is checked before the native open, not merely before the cursor, because the course open
        //◇ is itself native work that retirement must already have shut out.
        [Fact]
        public void ReconcileExecution_StartsNoNativeWork_OnceRetirementClosedAdmission()
        {
            var offers = new RecordCourseOffers();
            var custody = new RecoveryCustody();
            var read = new ScriptedRecordRead();
            var union = new ScriptedWindowUnion();
            ExecutionBinding binding = Binding("exec-01", "activation-01");
            //◆ Its streams stay held, so this course remains retained across retirement and a later pass can
            //◆  actually reach it.
            offers.ScriptClose(ScriptedCourse.StillHeld(RecordFault.Busy));
            union.ScriptJobs(Jobs("job-1"));
            IRecovery recovery = Recovery(offers, custody, read, union);
            Reached(recovery, Request(binding));
            ScriptedCourse course = Assert.Single(offers.Created);
            int opensBefore = course.Opens;
            Assert.Equal(ReconcileStatus.Pending, recovery.Retire(Healthy(), CancellationToken.None).Status);
            //◆ Baselined after retirement's own one cleanup read, not before it.
            int sourceReadsBefore = read.SourceReads;
            Assert.Equal(new[] { "exec-01" }, Executions(recovery.ReadRetainedBindings()));
            //◆ Even with evidence now established, nothing native is started after shutdown.
            read.ScriptRows(Rows(WindowRow(1, "window-a"),
                CaptureClosedRow(2, ImmutableArray.Create(new[] { "window-a" }))), RecordReadStatus.End);
            ReconcileAnswer afterShutdown = recovery.ReconcileExecution(Request(binding), CancellationToken.None);
            Assert.Equal(ReconcileStatus.Busy, afterShutdown.Status);
            Assert.Equal(opensBefore, course.Opens);
            Assert.Equal(sourceReadsBefore, read.SourceReads);
            Assert.Empty(read.Opened);
            Assert.Equal(0, course.DefinedJobs.Count);
        }

        //◇ This is the real-box rule: ExecutionFactRecord.Acquire answers Refused/Invalid while its own state
        //◇ says Opened, so a per-pass open would make every retry fail against a real record.
        [Fact]
        public void ReconcileExecution_OpensItsCourseOnce_AndResumesThatAcceptedOpenOnEveryLaterPass()
        {
            var offers = new RecordCourseOffers();
            var custody = new RecoveryCustody();
            var read = new ScriptedRecordRead();
            var union = new ScriptedWindowUnion();
            ExecutionBinding binding = Binding("exec-01", "activation-01");
            read.ScriptRows(Rows(WindowRow(1, "window-a"),
                CaptureClosedRow(2, ImmutableArray.Create(new[] { "window-a" }))), RecordReadStatus.End);
            union.ScriptJobs(Jobs("job-1"));
            IRecovery recovery = Recovery(offers, custody, read, union);
            Reached(recovery, Request(binding));
            Reached(recovery, Request(binding));
            Reached(recovery, Request(binding));
            ScriptedCourse course = Assert.Single(offers.Created);
            //◆ One accepted open for three passes, and one course throughout.
            Assert.Equal(1, course.Opens);
            //◆ Each pass discovered the prefix pair freshly, so an earlier pass's own appends are visible.
            Assert.Equal(3, read.SourceReads);
            Assert.Equal(3, read.Opened.Count);
            Assert.Equal(ReconcileStatus.Settled, recovery.Retire(Healthy(), CancellationToken.None).Status);
        }

        [Fact]
        public void ReconcileExecution_DiscoversThePrefixPairFromTheSourceRead_NotFromTheOpenAnswer()
        {
            var offers = new RecordCourseOffers();
            var custody = new RecoveryCustody();
            var read = new ScriptedRecordRead();
            var union = new ScriptedWindowUnion();
            ExecutionBinding binding = Binding("exec-01", "activation-01");
            union.ScriptJobs(Jobs("job-1"));
            IRecovery recovery = Recovery(offers, custody, read, union);
            //◆ Lazy absence: the pair is established and holds no evidence yet, so nothing is folded or formed.
            Reached(recovery, Request(binding));
            Assert.Equal(1, read.SourceReads);
            Assert.Empty(read.Opened);
            Assert.Equal(0, union.Merges);
            Assert.Equal(0, offers.Created[0].DefinedJobs.Count);
            //◆ A damaged pair is answered as itself and still forms nothing.
            read.ScriptSources(new SourceRead(RecordReadStatus.Incomplete, RecordFault.IncompleteTail, null, null,
                null, null));
            ReconcileAnswer damaged = recovery.ReconcileExecution(Request(binding), CancellationToken.None);
            Assert.Equal(ReconcileStatus.Unavailable, damaged.Status);
            Assert.True(damaged.NativeCustodyOwed);
            Assert.Equal(0, offers.Created[0].DefinedJobs.Count);
            //◆ A pair bound to another execution is refused rather than folded.
            read.ScriptSources(new SourceRead(RecordReadStatus.Read, RecordFault.Missing,
                ScriptedCourse.PrefixFor(Binding("exec-99", "activation-01"), RecordStream.Commands), null,
                null, null));
            Assert.Equal(ReconcileStatus.Refused,
                recovery.ReconcileExecution(Request(binding), CancellationToken.None).Status);
            Assert.Equal(0, offers.Created[0].DefinedJobs.Count);
            Assert.Equal(ReconcileStatus.Settled, recovery.Retire(Healthy(), CancellationToken.None).Status);
        }

        //◇ The earlier guard read the pass flag alone, so a later pass passed admission, opened a second real
        //◇ cursor, could not be given it, and answered Unavailable after orphan-closing it. The refusal has to
        //◇ come before that open, which is what this case discriminates.
        [Fact]
        public void ReconcileExecution_OpensNoSecondCursor_WhileTheFirstOnesCloseIsStillOwed()
        {
            var offers = new RecordCourseOffers();
            var custody = new RecoveryCustody();
            var read = new ScriptedRecordRead();
            var union = new ScriptedWindowUnion();
            ExecutionBinding binding = Binding("exec-01", "activation-01");
            read.ScriptRows(Rows(WindowRow(1, "window-a"),
                CaptureClosedRow(2, ImmutableArray.Create(new[] { "window-a" }))), RecordReadStatus.End);
            read.ScriptClose(ScriptedEvidenceCursor.Unreturned(RecordFault.Busy));
            union.ScriptJobs(Jobs("job-1"));
            IRecovery recovery = Recovery(offers, custody, read, union);
            Reached(recovery, Request(binding));
            ScriptedEvidenceCursor owed = Assert.Single(read.Opened);
            int sourceReadsAfterFirst = read.SourceReads;
            //◆ Busy, not Unavailable: the refusal happens before the open, so nothing native was started.
            ReconcileAnswer second = recovery.ReconcileExecution(Request(binding), CancellationToken.None);
            Assert.Equal(ReconcileStatus.Busy, second.Status);
            Assert.True(second.NativeCustodyOwed);
            Assert.Equal(1, read.Opened.Count);
            Assert.Equal(sourceReadsAfterFirst, read.SourceReads);
            Assert.Equal(1, owed.Closes);
            //◆ The owed cursor is preserved exactly, and only its own observed Retired close releases it.
            Assert.Equal(new[] { "exec-01" }, Executions(recovery.ReadRetainedBindings()));
            owed.NextClose = ScriptedEvidenceCursor.Retired();
            //◆ Retirement opens its own fresh cursor for cleanup; its default close is this reader's own Retired.
            read.ScriptClose(ScriptedEvidenceCursor.Retired());
            Assert.Equal(ReconcileStatus.Settled, recovery.Retire(Healthy(), CancellationToken.None).Status);
            Assert.Empty(recovery.ReadRetainedBindings());
        }

        [Fact]
        public void ReconcileExecution_RetainsNoNewCourse_ForAnUnseenExecutionAfterRetirement()
        {
            var offers = new RecordCourseOffers();
            var custody = new RecoveryCustody();
            var read = new ScriptedRecordRead();
            var union = new ScriptedWindowUnion();
            IRecovery recovery = Recovery(offers, custody, read, union);
            Assert.Equal(ReconcileStatus.Settled, recovery.Retire(Healthy(), CancellationToken.None).Status);
            ReconcileAnswer late = recovery.ReconcileExecution(
                Request(Binding("exec-99", "activation-01")), CancellationToken.None);
            Assert.Equal(ReconcileStatus.Busy, late.Status);
            Assert.Empty(recovery.ReadRetainedBindings());
            //◆ Nothing native was started for it: no course open, no source read, no cursor.
            Assert.Equal(0, offers.Created[0].Opens);
            Assert.Equal(0, read.SourceReads);
            Assert.Empty(read.Opened);
            //◆ A later retirement still answers Settled: the late caller left nothing behind to retire.
            Assert.Equal(ReconcileStatus.Settled, recovery.Retire(Healthy(), CancellationToken.None).Status);
        }

        //◆ An accepted terminal already stands in this execution's own accepted prefix, so the fold proposes
        //◆  nothing over it and appends no lifecycle of its own: the recorded outcome is preserved verbatim.
        [Fact]
        public void ReconcileExecution_PreservesAnAcceptedTerminalAndProposesNothingOverIt()
        {
            var offers = new RecordCourseOffers();
            var custody = new RecoveryCustody();
            var read = new ScriptedRecordRead();
            var outcomes = new ScriptedOutcomePolicy();
            read.ScriptCommandRows(CommandRows(
                CommandRow(1, Accepted("admission-1", 1, CommandStage.Completed, CommandIntent.EnterText,
                    Session("session-1", 1), ObjectiveResultKind.Failed)),
                LifecycleRow(2, "cause-1", null, Latched("term-1", "cause-1"))), RecordReadStatus.End);
            IRecovery recovery = Recovery(offers, custody, read, new ScriptedWindowUnion(), outcomes);
            Reached(recovery, Request(Binding("exec-01", "activation-01")));
            Assert.Empty(outcomes.Proposed);
            Assert.Empty(offers.Created[0].RecoveredCauses);
            //◆ The commands cursor this pass opened is its own, and its close was observed inside that pass.
            Assert.Equal(1, Assert.Single(read.OpenedCommands).Closes);
            Assert.Equal(ReconcileStatus.Settled, recovery.Retire(Healthy(), CancellationToken.None).Status);
        }

        //◆ A cause that positively names a command selects that EXACT reference's latest accepted revision and
        //◆  that command's own succeeded session end; the admitted frontier is still disclosed as the sequence
        //◆  admitted through, and no nearest or newest command is substituted for the named one.
        [Fact]
        public void ReconcileExecution_SelectsTheExactCommandItsCauseNamesWithThatCommandsOwnSessionEnd()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var outcomes = new ScriptedOutcomePolicy();
            //◆ This authority elects a terminal from that cause, so the append this case states is reached.
            outcomes.ScriptDecision(new ExecutionDecision(ContinuationKind.Stop, null,
                new TerminalProposal(TerminalOutcome.Failed, 1L, null,
                    new TerminalBasis(BasisKind.Lifecycle, "cause-1"))));
            read.ScriptCommandRows(CommandRows(
                CommandRow(1, Accepted("admission-1", 1, CommandStage.Completed, CommandIntent.EnterText,
                    Session("session-1", 1), ObjectiveResultKind.Failed)),
                CommandRow(2, Accepted("admission-2", 2, CommandStage.Completed, CommandIntent.EnterText,
                    Session("session-1", 1), ObjectiveResultKind.Succeeded)),
                CommandRow(3, Accepted("admission-3", 3, CommandStage.Completed, CommandIntent.EndSession,
                    Session("session-1", 1), ObjectiveResultKind.Succeeded)),
                LifecycleRow(4, "cause-1", Reference("admission-1", 1), null)), RecordReadStatus.End);
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, new ScriptedWindowUnion(), outcomes);
            Reached(recovery, Request(Binding("exec-01", "activation-01")));
            OutcomeFacts facts = Assert.Single(outcomes.Proposed);
            Assert.Equal("admission-1", facts.PriorCommand.Command.AdmissionId);
            Assert.Equal("admission-3", facts.SessionEndCommand.Command.AdmissionId);
            Assert.Equal(3L, facts.AdmittedThroughSequence);
            //◆ No terminal stands yet, and this pass states that rather than carrying one it did not read.
            Assert.Null(facts.AcceptedTerminal);
            //◆ The election was made FROM the cause this record actually holds, and exactly one row was appended
            //◆  for it: this writer's own takeover observation naming that cause, not the cause rewritten.
            Assert.Equal("cause-1", Assert.Single(outcomes.PendingCauses).Identity);
            Assert.Equal("recovered-ownership-ended-exec-01-cause-1",
                Assert.Single(offers.Created[0].RecoveredCauses));
        }

        //◆ A COMPLETE prefix that does not hold the command its own cause names leaves that cause genuinely
        //◆  unestablished: nothing is proposed, nothing is appended, and the custody stays disclosed.
        //◆ No later pass can establish it either — this walk reached the accepted end, only this exclusive
        //◆  later writer appends here, and it never appends a command — so it is the same durably blocked
        //◆  owed arm rather than a transient read of an untrusted source.
        [Fact]
        public void ReconcileExecution_LeavesACauseUnestablished_WhenItsOwnPrefixDoesNotHoldTheNamedCommand()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var outcomes = new ScriptedOutcomePolicy();
            read.ScriptCommandRows(CommandRows(
                CommandRow(1, Accepted("admission-1", 1, CommandStage.Completed, CommandIntent.EnterText,
                    Session("session-1", 1), ObjectiveResultKind.Succeeded)),
                LifecycleRow(2, "cause-1", Reference("admission-9", 9), null)), RecordReadStatus.End);
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, new ScriptedWindowUnion(), outcomes);
            ReconcileAnswer answer = recovery.ReconcileExecution(
                Request(Binding("exec-01", "activation-01")), CancellationToken.None);
            Assert.Equal(ReconcileStatus.Unavailable, answer.Status);
            //◆ The owed obligation is named exactly, which is what tells its caller this is durably blocked
            //◆  work rather than a read to retry.
            Assert.Equal(new[] { ReconcilePending.FinalizationOwed, ReconcilePending.NativeCustodyOwed },
                answer.Pending);
            Assert.True(answer.NativeCustodyOwed);
            //◆ Nothing was fabricated to finish it: that cause was never put to the authority, no terminal was
            //◆  proposed, no cause or ownership end was authored, and nothing was appended at all.
            Assert.Empty(outcomes.Proposed);
            Assert.Empty(offers.Created[0].RecoveredCauses);
            Assert.Empty(Proposals(offers.Created[0]));
            Assert.Empty(Ended(offers.Created[0]));
            Assert.Empty(offers.Created[0].Appends);
            //◆ And it is no exit from custody: the course this pass took stays retained until an actual
            //◆  observed Close clears it.
            Assert.Equal(new[] { "exec-01" }, Executions(recovery.ReadRetainedBindings()));
            Assert.Equal(ReconcileStatus.Settled, recovery.Retire(Healthy(), CancellationToken.None).Status);
            Assert.Equal(1, offers.Created[0].Closes);
            Assert.Empty(recovery.ReadRetainedBindings());

            //◆ The control that makes this discriminate: the SAME unestablished cause beside one the prefix
            //◆  does hold still elects from the eligible one and appends its ending, so a blocked answer never
            //◆  swallows an execution that has runnable work of its own.
            var mixed = new RecordCourseOffers();
            var mixedRead = new ScriptedRecordRead();
            var mixedOutcomes = new ScriptedOutcomePolicy();
            mixedOutcomes.ScriptDecision(new ExecutionDecision(ContinuationKind.Stop, null,
                new TerminalProposal(TerminalOutcome.Failed, 1L, null,
                    new TerminalBasis(BasisKind.Lifecycle, "cause-2"))));
            mixedRead.ScriptCommandRows(CommandRows(
                CommandRow(1, Accepted("admission-1", 1, CommandStage.Completed, CommandIntent.EnterText,
                    Session("session-1", 1), ObjectiveResultKind.Succeeded)),
                LifecycleRow(2, "cause-1", Reference("admission-9", 9), null),
                LifecycleRow(3, "cause-2", Reference("admission-1", 1), null)), RecordReadStatus.End);
            ReconcileAnswer progressed = Recovery(mixed, new RecoveryCustody(), mixedRead,
                    new ScriptedWindowUnion(), mixedOutcomes)
                .ReconcileExecution(Request(Binding("exec-01", "activation-01")), CancellationToken.None);
            //◇ Runnable Pending on the next arm this arrangement cannot reach, never the blocked answer.
            Assert.Equal(ReconcileStatus.Pending, progressed.Status);
            Assert.Contains("cause-2", Only(mixed.Created[0], LifecycleFactKind.LiveOwnershipEnded).Identity);
        }

        //◆ With no recorded cause the final admitted command is the frontier, answered as its own latest accepted
        //◆  state, and no lifecycle is appended because this pass holds no cause of its own.
        [Fact]
        public void ReconcileExecution_SelectsTheFinalAdmittedCommand_WithoutARecordedCause()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var outcomes = new ScriptedOutcomePolicy();
            read.ScriptCommandRows(CommandRows(
                CommandRow(1, Accepted("admission-1", 1, CommandStage.Completed, CommandIntent.EnterText,
                    Session("session-1", 1), ObjectiveResultKind.Succeeded)),
                CommandRow(2, Accepted("admission-2", 2, CommandStage.Completed, CommandIntent.EndSession,
                    Session("session-1", 1), ObjectiveResultKind.Succeeded))), RecordReadStatus.End);
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, new ScriptedWindowUnion(), outcomes);
            Reached(recovery, Request(Binding("exec-01", "activation-01")));
            OutcomeFacts facts = Assert.Single(outcomes.Proposed);
            Assert.Equal("admission-2", facts.PriorCommand.Command.AdmissionId);
            Assert.Equal(2L, facts.AdmittedThroughSequence);
            Assert.Empty(offers.Created[0].RecoveredCauses);
        }

        //◆ Successive revisions of one command are folded against that same command's own previous state, so one
        //◆  command's history never counts against another's and the later revision is the state carried.
        [Fact]
        public void ReconcileExecution_FoldsEachRevisionAgainstItsOwnCommandsPreviousState()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var outcomes = new ScriptedOutcomePolicy();
            read.ScriptCommandRows(CommandRows(
                CommandRow(1, Accepted("admission-1", 1, CommandStage.Admitted, CommandIntent.EnterText,
                    Session("session-1", 1), null)),
                CommandRow(2, Accepted("admission-2", 2, CommandStage.Admitted, CommandIntent.EnterText,
                    Session("session-1", 1), null)),
                CommandRow(3, Accepted("admission-1", 1, CommandStage.Completed, CommandIntent.EnterText,
                    Session("session-1", 1), ObjectiveResultKind.Succeeded))), RecordReadStatus.End);
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, new ScriptedWindowUnion(), outcomes);
            Reached(recovery, Request(Binding("exec-01", "activation-01")));
            Assert.Equal(3, outcomes.FoldedAccepted.Count);
            //◆ Each command's first revision has no previous state, and the third step's previous state is the
            //◆  first command's own earlier revision, never the command folded just before it.
            Assert.Null(outcomes.FoldedPrevious[0]);
            Assert.Null(outcomes.FoldedPrevious[1]);
            Assert.Equal("admission-1", outcomes.FoldedPrevious[2].Command.AdmissionId);
            Assert.Equal(CommandStage.Admitted, outcomes.FoldedPrevious[2].Stage);
            Assert.Equal(CommandStage.Completed, outcomes.FoldedAccepted[2].Stage);
            //◆ The frontier is still the command of greatest sequence, not the most recently folded row.
            Assert.Equal("admission-2", Assert.Single(outcomes.Proposed).PriorCommand.Command.AdmissionId);
        }

        //◆ A succeeded session end of a DIFFERENT session is not this probe's end: its own session identity and
        //◆  occurrence must match, so no last or global end is accepted in its place.
        [Fact]
        public void ReconcileExecution_RejectsASessionEndOfAnotherSession()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var outcomes = new ScriptedOutcomePolicy();
            read.ScriptCommandRows(CommandRows(
                CommandRow(1, Accepted("admission-1", 1, CommandStage.Completed, CommandIntent.EnterText,
                    Session("session-1", 1), ObjectiveResultKind.Failed)),
                CommandRow(2, Accepted("admission-2", 2, CommandStage.Completed, CommandIntent.EndSession,
                    Session("session-1", 2), ObjectiveResultKind.Succeeded)),
                LifecycleRow(3, "cause-1", Reference("admission-1", 1), null)), RecordReadStatus.End);
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, new ScriptedWindowUnion(), outcomes);
            Reached(recovery, Request(Binding("exec-01", "activation-01")));
            OutcomeFacts facts = Assert.Single(outcomes.Proposed);
            Assert.Equal("admission-1", facts.PriorCommand.Command.AdmissionId);
            //◆ Same session id, different occurrence: a re-entered session's end is another session's end.
            Assert.Null(facts.SessionEndCommand);
        }

        //◆ The lifecycle appended carries the policy's own proposed terminal unchanged, and a record that refuses
        //◆  that append is reported as that same refusal, never as a settled outcome.
        [Fact]
        public void ReconcileExecution_AppendsThePolicysOwnProposedTerminalAndReportsARefusedAppend()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var outcomes = new ScriptedOutcomePolicy();
            var proposal = new TerminalProposal(TerminalOutcome.Failed, 1L, null,
                new TerminalBasis(BasisKind.Lifecycle, "cause-1"));
            outcomes.ScriptDecision(new ExecutionDecision(ContinuationKind.Stop, null, proposal));
            read.ScriptCommandRows(CommandRows(
                CommandRow(1, Accepted("admission-1", 1, CommandStage.Completed, CommandIntent.EnterText,
                    Session("session-1", 1), ObjectiveResultKind.Failed)),
                LifecycleRow(2, "cause-1", Reference("admission-1", 1), null)), RecordReadStatus.End);
            offers.ScriptWrite(new FactWriteAnswer(FactWriteStatus.Refused, RecordFault.None, null));
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, new ScriptedWindowUnion(), outcomes);
            ReconcileAnswer answer = recovery.ReconcileExecution(
                Request(Binding("exec-01", "activation-01")), CancellationToken.None);
            Assert.Equal(ReconcileStatus.Refused, answer.Status);
            Assert.True(answer.NativeCustodyOwed);
            //◆ Exactly one row was appended, and it is this writer's OWN takeover observation naming that cause
            //◆  — never the cause's own identity recorded a second time, which is what the record refuses.
            string appended = Assert.Single(offers.Created[0].RecoveredCauses);
            Assert.Equal("recovered-ownership-ended-exec-01-cause-1", appended);
            Assert.NotEqual("cause-1", appended);
            Assert.Same(proposal, Assert.Single(offers.Created[0].RecoveredTerminals));
        }

        //◆ A job this execution rebuilt and never produced an output for is actually encoded and then published
        //◆  no-replace: the request carries this activation's own frozen terms, only the accepted windows its own
        //◆  set names, and a scratch this worker chose. The artifact of the bytes that were published is
        //◆  recorded BEFORE the completion that stands on it.
        [Fact]
        public void ReconcileExecution_EncodesAndPublishesAJobWithNoOutputOfItsOwn()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var video = new ScriptedVideo();
            var files = new ScriptedWorkFiles();
            video.ScriptEncode(ScriptedVideo.Verified("C:\\data\\exec-01\\.video-scratch\\job-1-a.mp4",
                new ContentBinding(2048, "sha-256-of-the-encoded-output")));
            Settling(read);
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, Union(),
                new ScriptedOutcomePolicy(), Assessed(), video, files);
            Reached(recovery, Request(Binding("exec-01", "activation-01")));
            //◆ One encode of that one job, with the frozen terms and exactly its own accepted window.
            ProcessVideoRequest asked = Assert.Single(video.Encodes);
            Assert.Equal("job-1", asked.Job.JobId);
            Assert.Equal(new[] { "window-a" }, WindowIds(asked.Windows));
            Assert.NotNull(asked.Specification);
            Assert.NotNull(asked.Capture);
            Assert.NotNull(asked.Admission);
            //◆ This prefix establishes no frame-source loss, so the request states an observed none rather than
            //◆ leaving the loss input unestablished, which the encode would refuse.
            Assert.False(asked.Losses.IsDefault);
            Assert.Empty(asked.Losses);
            //◆ The scratch is the one the file surface named for this exact attempt, not a path invented here.
            Assert.Equal(asked.AttemptId, Assert.Single(files.Scratches));
            Assert.Contains(asked.AttemptId, asked.ScratchLocator);
            //◆ The output was published no-replace for that same job and attempt, and only then recorded.
            Assert.Equal(new[] { "job-1/" + asked.AttemptId }, files.PublishedOutputs);
            Assert.Equal(new[] { "artifact:videos/job-1-" + asked.AttemptId + ".mp4",
                "progress:job-1/Completed" }, offers.Created[0].Appends);
            //◆ The artifact names the bytes that were published and binds its own selected producer inputs,
            //◆  which are not the job's profile digest.
            QualifiedArtifact recorded = Assert.Single(offers.Created[0].Artifacts);
            Assert.Equal("sha-256-of-the-encoded-output", recorded.Content.Sha256);
            Assert.Equal(VideoRules.Mp4V1RuleId, recorded.QualificationRule);
            Assert.NotNull(recorded.SourceDigest);
            Assert.NotEqual("profile-digest", recorded.SourceDigest);
        }

        //◆ Of this prefix's own four distinct, independently valued gap shapes, only the BrowserFrames-origin
        //◆  Missing-kind extent reaches the encoder's own loss input; BrowserFrames+Unknown,
        //◆  FailureVideo+Missing and an unestablished (null) origin at Missing are each excluded by their own
        //◆  value, not merely by being absent.
        //◇ Through Recovery's real job path to its real IVideoProcessing port, over the controlled read and
        //◇  encoder substitutes this unit already owns — not a native encode or a durable record pair.
        [Fact]
        public void ReconcileExecution_SelectsOnlyTheBrowserFramesMissingExtentAsTheEncodersLossInput()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var video = new ScriptedVideo();
            var files = new ScriptedWorkFiles();
            video.ScriptEncode(ScriptedVideo.Verified("C:\\data\\exec-01\\.video-scratch\\job-1-a.mp4",
                new ContentBinding(2048, "sha-256-of-the-encoded-output")));
            Settling(read,
                GapRow(4, Gap("gap-browserframes-missing", EvidenceSourceKind.BrowserFrames, GapKind.Missing,
                    Extent("gap-clock-browserframes-missing", 100, "the extent this encode must receive"))),
                GapRow(5, Gap("gap-browserframes-unknown", EvidenceSourceKind.BrowserFrames, GapKind.Unknown,
                    Extent("gap-clock-browserframes-unknown", 200, "excluded: not a Missing-kind extent"))),
                GapRow(6, Gap("gap-failurevideo-missing", EvidenceSourceKind.FailureVideo, GapKind.Missing,
                    Extent("gap-clock-failurevideo-missing", 300, "excluded: not a BrowserFrames-origin extent"))),
                GapRow(7, Gap("gap-nullorigin-missing", null, GapKind.Missing,
                    Extent("gap-clock-nullorigin-missing", 400, "excluded: an unestablished origin"))));
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, Union(),
                new ScriptedOutcomePolicy(), Assessed(), video, files);
            Reached(recovery, Request(Binding("exec-01", "activation-01")));
            //◆ Healthy progress reached beside the narrowed selection: the job still encoded and published.
            ProcessVideoRequest asked = Assert.Single(video.Encodes);
            Assert.Equal("job-1", asked.Job.JobId);
            Assert.Equal(new[] { "artifact:videos/job-1-" + asked.AttemptId + ".mp4",
                "progress:job-1/Completed" }, offers.Created[0].Appends);
            //◆ Exactly one extent reached the request, and it is the BrowserFrames/Missing one by its own
            //◆  independently named domain, tick and reason — not by reference: an equal immutable copy of
            //◆  the same values must pass this exactly as the original object would.
            MissingExtent selected = Assert.Single(asked.Losses);
            Assert.Equal("gap-clock-browserframes-missing", selected.From.ClockDomain);
            Assert.Equal(100L, selected.From.ReceiptTick);
            Assert.Equal("the extent this encode must receive", selected.Reason);
        }

        //◆ The ONE ordinary point this later writer gives its single-writer authority back: this pass bound or
        //◆  found its OWN recovered handoff, the only arm it still owes is accepted materialization no holder of
        //◆  this record writer advances, and nothing of this entry is unreproducible. The course is closed here
        //◆  and the next pass acquires a fresh one; nothing else of this execution is released by it.
        //◆ With no media attempt held the entry goes entirely, so this execution then retains no course and no
        //◆  attempt at all, and the answer says exactly that: the same owed arm, the same reason, and NO
        //◆  custody disclosure beside them.
        //◇ The three rows after it each keep the course, and for three different reasons: the first is the
        //◇ custody predicate itself refusing while a read cursor's close is owed, and the other two are passes
        //◇ whose own answer is not a pending materialization arm at all, which is the first guard. Together
        //◇ they state that neither an unacknowledged closure nor a held completion pair is ever given up.
        [Fact]
        public void ReconcileExecution_GivesItsCourseBackAtThePassBoundary_WhenOnlyAcceptedMaterializationIsStillOwed()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var processes = new ScriptedProcessRead();
            processes.ScriptNoSelf();
            Settling(read);
            ExecutionBinding binding = Binding("exec-01", "activation-01");
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, Union(),
                new ScriptedOutcomePolicy(), Assessed(), new ScriptedVideo(), new ScriptedWorkFiles(),
                new ScriptedQualifier(), processes, new ScriptedHostObservation());
            ReconcileAnswer released = recovery.ReconcileExecution(Request(binding), CancellationToken.None);
            Assert.Equal(ReconcileStatus.Pending, released.Status);
            Assert.Contains(ReconcilePending.JobsPending, released.Pending);
            //◆ The ending pair landed first, in its declared order, and this pass appended nothing else.
            Assert.Equal(new[] { "recording-closed:recovered-recording-closed-exec-01",
                "handoff:recovered-handoff-exec-01" }, offers.Created[0].Appends);
            //◆ The course was given back at this pass's own boundary, with no Retire asked for by anyone.
            Assert.Equal(1, offers.Created[0].Closes);
            Assert.Empty(recovery.ReadRetainedBindings());
            //◆ Nothing native remains, and the answer no longer says that one does.
            Assert.False(released.NativeCustodyOwed);
            Assert.DoesNotContain(ReconcilePending.NativeCustodyOwed, released.Pending);
            //◆ The next pass acquires a FRESH course and opens it once, so the tenure was reacquired rather
            //◆  than resumed on a course that is closed.
            ReconcileAnswer next = recovery.ReconcileExecution(Request(binding), CancellationToken.None);
            Assert.Equal(ReconcileStatus.Pending, next.Status);
            Assert.Equal(2, offers.Created.Count);
            Assert.Equal(1, offers.Created[1].Opens);

            //◆ An owed read cursor's close keeps the course: that cursor is this entry's own state and a later
            //◆  tenure could not be handed it. The pass still answers the same materialization arm.
            var owedCursor = new RecordCourseOffers();
            var cursorRead = new ScriptedRecordRead();
            Settling(cursorRead);
            cursorRead.ScriptClose(ScriptedEvidenceCursor.Unreturned(RecordFault.Busy));
            IRecovery holding = Recovery(owedCursor, new RecoveryCustody(), cursorRead, Union(),
                new ScriptedOutcomePolicy(), Assessed(), new ScriptedVideo(), new ScriptedWorkFiles());
            ReconcileAnswer kept = holding.ReconcileExecution(Request(binding), CancellationToken.None);
            Assert.Equal(ReconcileStatus.Pending, kept.Status);
            Assert.Contains(ReconcilePending.JobsPending, kept.Pending);
            Assert.Equal(0, owedCursor.Created[0].Closes);
            Assert.True(kept.NativeCustodyOwed);
            Assert.Single(holding.ReadRetainedBindings());

            //◆ A closure observation this record never acknowledged keeps it too: the pass answers its own
            //◆  uncertainty rather than a materialization arm, so no boundary is even considered.
            var unacknowledged = new RecordCourseOffers();
            var closureRead = new ScriptedRecordRead();
            Settling(closureRead);
            unacknowledged.ScriptClosureAnswers(ScriptedCourse.Unacknowledged());
            IRecovery uncertain = Recovery(unacknowledged, new RecoveryCustody(), closureRead, Union(),
                new ScriptedOutcomePolicy(), Assessed(), new ScriptedVideo(), new ScriptedWorkFiles());
            ReconcileAnswer owing = uncertain.ReconcileExecution(Request(binding), CancellationToken.None);
            Assert.NotEqual(ReconcileStatus.Settled, owing.Status);
            Assert.Equal(0, unacknowledged.Created[0].Closes);
            Assert.Single(uncertain.ReadRetainedBindings());

            //◆ An authored completion pair whose acknowledgement was lost keeps it: dropping this entry would
            //◆  drop the exact artifact and completion a retry must submit unchanged.
            var heldPair = new RecordCourseOffers();
            var heldRead = new ScriptedRecordRead();
            var video = new ScriptedVideo();
            Settling(heldRead);
            video.ScriptEncode(ScriptedVideo.Verified("C:\\data\\exec-01\\.video-scratch\\job-1-a.mp4",
                new ContentBinding(2048, "sha-256-of-the-held-output")));
            heldPair.ScriptArtifactAnswers(ScriptedCourse.Unacknowledged());
            IRecovery holdingPair = Recovery(heldPair, new RecoveryCustody(), heldRead, Union(),
                new ScriptedOutcomePolicy(), Assessed(), video, new ScriptedWorkFiles());
            ReconcileAnswer pair = holdingPair.ReconcileExecution(Request(binding), CancellationToken.None);
            Assert.NotEqual(ReconcileStatus.Settled, pair.Status);
            Assert.Equal(0, heldPair.Created[0].Closes);
            Assert.Single(holdingPair.ReadRetainedBindings());
        }

        //◆ An ordinary LIVE handoff standing in this prefix is another writer's fact and another writer's
        //◆  tenure: it is preserved untouched, nothing is authored over it, and this pass keeps the course it
        //◆  has exactly as every pass kept it before. Only this recovery's OWN recovered row — its own fixed
        //◆  identity, this exact elected terminal and this accepted activation's own host — makes a boundary.
        //◇ Without that restriction every ordinary pending video in the root would close and replay its own
        //◇ Commands prefix on every pass, which is a cost with no durable step to show for it.
        [Fact]
        public void ReconcileExecution_KeepsItsTenure_WhenTheHandoffStandingInThisPrefixIsAnotherWritersLiveOne()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            ExecutionBinding binding = Binding("exec-01", "activation-01");
            Settling(read);
            read.ScriptCommandRows(CommandRows(
                CommandRow(1, Accepted("admission-1", 1, CommandStage.Completed, CommandIntent.EnterText,
                    Session("session-1", 1), ObjectiveResultKind.Failed)),
                LifecycleRow(2, "cause-1", null, Latched("term-1", "cause-1")),
                ClosureRow(3, "closure-of-its-own-producer"),
                HandoffRow(4, "digest-of-its-own-activation-and-purpose")), RecordReadStatus.End);
            offers.ScriptRecordingAlreadyClosed();
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, Union(),
                new ScriptedOutcomePolicy(), Assessed(), new ScriptedVideo(), new ScriptedWorkFiles());
            ReconcileAnswer kept = recovery.ReconcileExecution(Request(binding), CancellationToken.None);
            Assert.Equal(ReconcileStatus.Pending, kept.Status);
            Assert.Contains(ReconcilePending.JobsPending, kept.Pending);
            //◆ Nothing was authored over that row, and the course is still this worker's.
            Assert.Empty(offers.Created[0].Handoffs);
            Assert.Equal(0, offers.Created[0].Closes);
            Assert.Single(offers.Created);
            Assert.Single(recovery.ReadRetainedBindings());
            Assert.True(kept.NativeCustodyOwed);
        }

        //◆ Membership that is NOT established is named separately and releases nothing: this pass owes the one
        //◆  thing a later pass of its own could still establish, so giving the course back would close and
        //◆  replay a prefix on every pass with no durable step between them.
        //◇ The recovered handoff IS bound here, which is the point: the boundary is selected by the arm this
        //◇ pass actually took and not by the owed enum that arm happens to share with the released ones.
        [Fact]
        public void ReconcileExecution_KeepsItsTenure_WhenItsOwnClosedJobMembershipIsNotEstablished()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var union = new ScriptedWindowUnion();
            union.ScriptJobs(default(ImmutableArray<VideoJob>));
            Settling(read);
            ExecutionBinding binding = Binding("exec-01", "activation-01");
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, union,
                new ScriptedOutcomePolicy(), Assessed(), new ScriptedVideo(), new ScriptedWorkFiles());
            ReconcileAnswer unresolved = recovery.ReconcileExecution(Request(binding), CancellationToken.None);
            Assert.Equal(ReconcileStatus.Pending, unresolved.Status);
            Assert.Contains(ReconcilePending.JobsPending, unresolved.Pending);
            Assert.Contains("membership is not established", unresolved.Reason);
            Assert.Single(offers.Created[0].Handoffs);
            Assert.Equal(0, offers.Created[0].Closes);
            Assert.Single(recovery.ReadRetainedBindings());
            Assert.True(unresolved.NativeCustodyOwed);
        }

        //◆ A boundary close that did NOT observe both streams closed leaves this course open and retained, and
        //◆  the entry now owes that close. A half-closed course can have lost its Evidence while Commands
        //◆  stayed writable, so nothing ordinary runs on it: the owed close is resumed first, idempotently, and
        //◆  only an observed both-closed answer clears the entry for a fresh course.
        //◇ The resumed close that really ends the last native custody answers Pending with no owed item and no
        //◇ custody disclosure, because nothing native remains and a new course is simply still due.
        [Fact]
        public void ReconcileExecution_ResumesItsOwnOwedBoundaryClose_BeforeAnyOrdinaryWorkOnThatCourse()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var processes = new ScriptedProcessRead();
            processes.ScriptNoSelf();
            offers.ScriptClose(ScriptedCourse.StillHeld(RecordFault.Busy));
            Settling(read);
            ExecutionBinding binding = Binding("exec-01", "activation-01");
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, Union(),
                new ScriptedOutcomePolicy(), Assessed(), new ScriptedVideo(), new ScriptedWorkFiles(),
                new ScriptedQualifier(), processes, new ScriptedHostObservation());
            ReconcileAnswer partial = recovery.ReconcileExecution(Request(binding), CancellationToken.None);
            //◆ The boundary close was asked and refused, so this course is still held and still disclosed.
            Assert.Equal(ReconcileStatus.Pending, partial.Status);
            Assert.Equal(1, offers.Created[0].Closes);
            Assert.True(partial.NativeCustodyOwed);
            Assert.Single(recovery.ReadRetainedBindings());

            //◆ The next pass asks that same close again and appends nothing at all on the way to it.
            ReconcileAnswer resumed = recovery.ReconcileExecution(Request(binding), CancellationToken.None);
            Assert.Equal(ReconcileStatus.Pending, resumed.Status);
            Assert.Equal(2, offers.Created[0].Closes);
            Assert.Single(offers.Created);
            Assert.Equal(new[] { "recording-closed:recovered-recording-closed-exec-01",
                "handoff:recovered-handoff-exec-01" }, offers.Created[0].Appends);
            Assert.True(resumed.NativeCustodyOwed);

            //◆ Observed both-closed: the entry goes, with no owed item and no custody left to disclose, and the
            //◆  pass after it opens a second course of its own.
            offers.Created[0].ScriptClose(ScriptedCourse.BothClosed());
            ReconcileAnswer observed = recovery.ReconcileExecution(Request(binding), CancellationToken.None);
            Assert.Equal(ReconcileStatus.Pending, observed.Status);
            Assert.Equal(3, offers.Created[0].Closes);
            Assert.Empty(observed.Pending);
            Assert.False(observed.NativeCustodyOwed);
            Assert.Contains("close is now observed", observed.Reason);
            Assert.Empty(recovery.ReadRetainedBindings());
            recovery.ReconcileExecution(Request(binding), CancellationToken.None);
            Assert.Equal(2, offers.Created.Count);
            Assert.Equal(1, offers.Created[1].Opens);
        }

        //◆ A closure this pass's own earlier tenure authored but never had acknowledged is DISCHARGED by the
        //◆  fold that proves it: the exact row under this writer's own fixed key carrying that same remembered
        //◆  observation. The uncertainty that slot exists for is over, so it no longer vetoes this course's own
        //◆  boundary; a closure under any other key discharges nothing and the slot keeps the course.
        [Fact]
        public void ReconcileExecution_DischargesItsRememberedClosure_WhenALaterFoldProvesThatExactClosure()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var processes = new ScriptedProcessRead();
            processes.ScriptNoSelf();
            offers.ScriptClosureAnswers(ScriptedCourse.Unacknowledged());
            Settling(read);
            ExecutionBinding binding = Binding("exec-01", "activation-01");
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, Union(),
                new ScriptedOutcomePolicy(), Assessed(), new ScriptedVideo(), new ScriptedWorkFiles(),
                new ScriptedQualifier(), processes, new ScriptedHostObservation());
            ReconcileAnswer lost = recovery.ReconcileExecution(Request(binding), CancellationToken.None);
            Assert.NotEqual(ReconcileStatus.Settled, lost.Status);
            RecordingClosure authored = Assert.Single(offers.Created[0].Closures);
            Assert.Equal(0, offers.Created[0].Closes);

            //◆ A closure under a FOREIGN key, even carrying that same instant, discharges nothing.
            read.ScriptCommandRows(CommandRows(
                CommandRow(1, Accepted("admission-1", 1, CommandStage.Completed, CommandIntent.EnterText,
                    Session("session-1", 1), ObjectiveResultKind.Failed)),
                LifecycleRow(2, "cause-1", null, Latched("term-1", "cause-1")),
                ClosureRow(3, "closure-of-another-writer", authored.Observed)), RecordReadStatus.End);
            recovery.ReconcileExecution(Request(binding), CancellationToken.None);
            Assert.Equal(0, offers.Created[0].Closes);
            Assert.Single(recovery.ReadRetainedBindings());

            //◆ The record's own row, under this writer's own key and carrying that exact observation: the
            //◆  remembered one is discharged and this course's boundary is no longer vetoed by it.
            read.ScriptCommandRows(CommandRows(
                CommandRow(1, Accepted("admission-1", 1, CommandStage.Completed, CommandIntent.EnterText,
                    Session("session-1", 1), ObjectiveResultKind.Failed)),
                LifecycleRow(2, "cause-1", null, Latched("term-1", "cause-1")),
                ClosureRow(3, "recovered-recording-closed-exec-01", authored.Observed)), RecordReadStatus.End);
            ReconcileAnswer discharged = recovery.ReconcileExecution(Request(binding), CancellationToken.None);
            Assert.Equal(ReconcileStatus.Pending, discharged.Status);
            Assert.Contains(ReconcilePending.JobsPending, discharged.Pending);
            Assert.Equal(1, offers.Created[0].Closes);
            Assert.Empty(recovery.ReadRetainedBindings());
            //◆ And no second closure was authored over the one the record already holds.
            Assert.Single(offers.Created[0].Closures);
        }

        //◆ An attempt whose own native tail is still pending keeps its key and its scratch: a later pass hands
        //◆  the encoder the SAME attempt and the SAME scratch, so it resumes that one attempt instead of
        //◆  starting a second, and nothing of that job is appended for the deferral.
        //◆ The two passes are two tenures of one entry: the first gives its record course back at its own
        //◆  boundary and the second opens a fresh one, and the attempt travels with the entry. That is what
        //◆  makes giving the slot up at a boundary safe at all.
        [Fact]
        public void ReconcileExecution_ReusesItsOwnAttemptAndScratch_WhileThatAttemptMayStillBeActing()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var video = new ScriptedVideo();
            var files = new ScriptedWorkFiles();
            video.ScriptEncode(ScriptedVideo.Deferred(VideoPendingReason.NativeTail));
            Settling(read);
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, Union(),
                new ScriptedOutcomePolicy(), Assessed(), video, files);
            ExecutionBinding binding = Binding("exec-01", "activation-01");
            ReconcileAnswer first = recovery.ReconcileExecution(Request(binding), CancellationToken.None);
            ReconcileAnswer again = recovery.ReconcileExecution(Request(binding), CancellationToken.None);
            Assert.Equal(2, video.Encodes.Count);
            Assert.Equal(video.Encodes[0].AttemptId, video.Encodes[1].AttemptId);
            Assert.Equal(video.Encodes[0].ScratchLocator, video.Encodes[1].ScratchLocator);
            //◆ The key and the scratch crossed this course's own tenure boundary on the entry that holds
            //◆  them: the scratch was named ONCE and the second tenure was handed back that exact attempt,
            //◆  rather than deriving a second one, so one native session stands while it may still be acting.
            Assert.Single(files.Scratches);
            Assert.Equal(1, offers.Created[0].Closes);
            Assert.Equal(2, offers.Created.Count);
            Assert.Equal(1, offers.Created[1].Opens);
            //◆ A deferral appends nothing OF THAT JOB, however often it repeats, and names the actual
            //◆  reason. The ending pair is all either tenure wrote, and the second course was asked for it
            //◆  again because this home's record read is a static script that refolds nothing.
            Assert.Equal(new[] { "recording-closed:recovered-recording-closed-exec-01",
                "handoff:recovered-handoff-exec-01" }, offers.Created[0].Appends);
            Assert.Equal(new[] { "recording-closed:recovered-recording-closed-exec-01",
                "handoff:recovered-handoff-exec-01" }, offers.Created[1].Appends);
            Assert.Empty(offers.Created[0].Progress);
            Assert.Empty(offers.Created[1].Progress);
            Assert.Contains("native tail", first.Reason);
            Assert.Contains("native tail", again.Reason);
        }

        //◆ One attempt of this execution whose own session ENDED with nothing of it retained frees this course's
        //◆  one attempt slot, so the next job of the SAME execution is encoded and published on that very pass
        //◆  instead of waiting for a slot that is never given back. Nothing terminal is recorded for the ended
        //◆  attempt's job: it has no completion, no artifact and no absence, and stays Pending.
        //◆ A later pass asks that job again under the SAME attempt key and the SAME scratch locator, because
        //◆  both are pure derivations of this binding, this job and this worker process rather than values the
        //◆  released slot was holding. Dropping the slot is a reservation given back, never an observation lost.
        //◇ The retention control is ReusesItsOwnAttemptAndScratch_WhileThatAttemptMayStillBeActing above: it
        //◇ answers NativeTail on the same arrangement and the sibling job is never asked at all, so this pair
        //◇ discriminates the one released reason from every reason that keeps the slot.
        //◇ This home's record read is a static script, so the sibling's own accepted completion is not folded
        //◇ back on the later pass and it is asked again there. That convergence is the real record's claim, in
        //◇ Assertion.Box___RecordedWorkRecovery; nothing here states it.
        [Fact]
        public void ReconcileExecution_AdmitsTheSiblingJobInTheSamePass_WhenTheFirstAttemptsSessionEndedWithNothingRetained()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var video = new ScriptedVideo();
            var files = new ScriptedWorkFiles();
            var union = new ScriptedWindowUnion();
            union.ScriptJobs(Jobs("job-1", "job-2"));
            //◆ The shape the real producer answers only where it ended its own native session, established its
            //◆  scratch absence, handed its exclusion hold back and freed its own slot: Pending, no verified
            //◆  output, no irrecoverable cause, and an established removal of that attempt's own scratch.
            video.ScriptEncodeFor("job-1", new VideoProcessingAnswer(VideoProcessingStatus.Pending, null,
                VideoPendingReason.AttemptEnded, null, CleanupOutcome.Removed));
            video.ScriptEncode(ScriptedVideo.Verified("C:\\data\\exec-01\\.video-scratch\\job-2-a.mp4",
                new ContentBinding(2048, "sha-256-of-the-sibling-output")));
            Settling(read);
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, union,
                new ScriptedOutcomePolicy(), Assessed(), video, files);
            ExecutionBinding binding = Binding("exec-01", "activation-01");
            ReconcileAnswer owed = recovery.ReconcileExecution(Request(binding), CancellationToken.None);

            //◆ Both jobs of this ONE execution reached the media surface on that one pass, in their own order.
            Assert.True(video.Encodes.Count == 2, "the sibling job of this same execution was not asked on the"
                + " pass that ended the first attempt: " + video.Encodes.Count + " encode(s), the pass answered "
                + owed.Status + " with \"" + owed.Reason + "\"");
            Assert.Equal("job-1", video.Encodes[0].Job.JobId);
            Assert.Equal("job-2", video.Encodes[1].Job.JobId);
            //◆ Exactly the sibling's two facts were appended, artifact before completion, and NOTHING of the
            //◆  ended attempt's own job: no completion, no artifact and no absence name it anywhere.
            Assert.Equal(new[] { "artifact:videos/job-2-" + video.Encodes[1].AttemptId + ".mp4",
                "progress:job-2/Completed" }, offers.Created[0].Appends);
            JobProgress completed = Assert.Single(offers.Created[0].Progress);
            Assert.Equal("job-2", completed.JobId);
            Assert.Equal(JobStanding.Completed, completed.Standing);
            //◆ The job whose attempt ended is still Pending: this pass proposed no standing for it at all.
            Assert.Equal(ReconcileStatus.Pending, owed.Status);
            Assert.True(owed.NativeCustodyOwed);

            //◆ The later pass asks that same job again under the same rederived key and locator.
            recovery.ReconcileExecution(Request(binding), CancellationToken.None);
            Assert.Equal("job-1", video.Encodes[2].Job.JobId);
            Assert.Equal(video.Encodes[0].AttemptId, video.Encodes[2].AttemptId);
            Assert.Equal(video.Encodes[0].ScratchLocator, video.Encodes[2].ScratchLocator);
        }

        //◆ An attempt whose own session ended but whose scratch removal was NOT confirmed still holds this
        //◆  course's one attempt slot: a file may still stand under that attempt's own locator, so the next job
        //◆  of this SAME execution is not started beside it on this pass and nothing is appended for either.
        //◇ R6 as a witnessed limit rather than a promise in prose: this is the shape the real producer answers
        //◇ where Disposed downgrades an unconfirmed removal of that attempt's own scratch to Unknown, and it is
        //◇ the one reachable same-execution sibling stall.
        //◇ The released reason is the Fact above, on this same arrangement with only this one answer changed,
        //◇ so the pair discriminates the single reason that gives the slot back from the ones that keep it.
        [Fact]
        public void ReconcileExecution_KeepsTheAttemptSlotAndTheSiblingWaits_WhenItsScratchRemovalIsUnconfirmed()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var video = new ScriptedVideo();
            var files = new ScriptedWorkFiles();
            var union = new ScriptedWindowUnion();
            union.ScriptJobs(Jobs("job-1", "job-2"));
            //◆ The shape the real producer answers where it ended its own native session but could not establish
            //◆  that its scratch is gone: Pending, no verified output, no irrecoverable cause, and an UNCONFIRMED
            //◆  removal, which is exactly why its reason is Unknown here instead of the ended one.
            video.ScriptEncodeFor("job-1", new VideoProcessingAnswer(VideoProcessingStatus.Pending, null,
                VideoPendingReason.Unknown, null, CleanupOutcome.RemovalUnconfirmed));
            video.ScriptEncode(ScriptedVideo.Verified("C:\\data\\exec-01\\.video-scratch\\job-2-a.mp4",
                new ContentBinding(2048, "sha-256-of-the-sibling-output")));
            Settling(read);
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, union,
                new ScriptedOutcomePolicy(), Assessed(), video, files);
            ExecutionBinding binding = Binding("exec-01", "activation-01");
            ReconcileAnswer kept = recovery.ReconcileExecution(Request(binding), CancellationToken.None);

            //◆ Only the job whose attempt holds the slot reached the media surface. Its sibling, scripted to
            //◆  encode and publish successfully, was never asked at all on this pass.
            Assert.True(video.Encodes.Count == 1, "the unconfirmed scratch removal did not keep this course's"
                + " attempt slot: " + video.Encodes.Count + " encode(s), the pass answered " + kept.Status
                + " with \"" + kept.Reason + "\"");
            Assert.Equal("job-1", video.Encodes[0].Job.JobId);
            //◆ Nothing was appended for either job: no completion, no artifact and no absence.
            Assert.Empty(offers.Created[0].Appends);
            Assert.Empty(offers.Created[0].Progress);
            Assert.Empty(offers.Created[0].Artifacts);
        }

        //◆ Without this worker's own established process identity no attempt is named or started: no identity is
        //◆  guessed, matched by name, or inherited from the dead owner whose job this record holds.
        [Fact]
        public void ReconcileExecution_StartsNoAttempt_WithoutThisWorkersOwnProcessIdentity()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var video = new ScriptedVideo();
            var files = new ScriptedWorkFiles();
            var processes = new ScriptedProcessRead();
            processes.ScriptNoSelf();
            Settling(read);
            ReconcileAnswer owed = Recovery(offers, new RecoveryCustody(), read, Union(),
                    new ScriptedOutcomePolicy(), Assessed(), video, files, new ScriptedQualifier(), processes,
                    new ScriptedHostObservation())
                .ReconcileExecution(Request(Binding("exec-01", "activation-01")), CancellationToken.None);
            Assert.Empty(video.Encodes);
            Assert.Empty(files.Scratches);
            Assert.Empty(offers.Created[0].Appends);
            Assert.Contains("process identity is not established", owed.Reason);
        }

        //◆ A Verified answer whose own candidate does not bind the exact length and digest this job's accepted
        //◆  standing names is a CHANGED output: no artifact, no completion, no reclamation, and the accepted
        //◆  artifact is never rebound to those bytes.
        [Fact]
        public void ReconcileExecution_RecordsNoCompletion_WhenThePublishedBytesNoLongerMatchTheAcceptedBinding()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var video = new ScriptedVideo();
            var files = new ScriptedWorkFiles();
            //◆ The producer's real shape, but of different bytes than the accepted standing names.
            video.ScriptAnswer(ScriptedVideo.Verified("C:\\data\\exec-01\\videos\\job-1-attempt-1.mp4",
                new ContentBinding(999, "sha-256-of-some-other-bytes")));
            Settling(read, ProgressRow(4, "job-1", "attempt-1", JobStanding.Processing));
            ReconcileAnswer owed = Recovery(offers, new RecoveryCustody(), read, Union(),
                    new ScriptedOutcomePolicy(), Assessed(), video, files)
                .ReconcileExecution(Request(Binding("exec-01", "activation-01")), CancellationToken.None);
            Assert.Single(video.Verifications);
            //◆ Nothing at all is appended: no completion, and no finalization or publication either, because
            //◆  this job's own materialization has not reached a terminal fact and sealing the prefix over it
            //◆  would make that completion unwritable for ever.
            Assert.Empty(offers.Created[0].Appends);
            Assert.Empty(offers.Created[0].Progress);
            Assert.Empty(files.Removed);
            Assert.Contains("do not match the length and digest", owed.Reason);
        }

        //◆ A retained still candidate is actually qualified: through the passed qualifier, at the rooted
        //◆  candidate the file surface names, against the bounds this execution's own policy froze, and bound
        //◆  to the frame's own producer binding.
        [Fact]
        public void ReconcileExecution_QualifiesARetainedStillAtItsOwnNamedCandidate()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var files = new ScriptedWorkFiles();
            var qualifier = new ScriptedQualifier();
            qualifier.ScriptResult(ScriptedQualifier.Qualified());
            Settling(read, StillRow(5, "still-1", "frame-b"));
            Reached(Recovery(offers, new RecoveryCustody(), read, Union(), new ScriptedOutcomePolicy(),
                Assessed(), new ScriptedVideo(), files, qualifier, new ScriptedProcessRead(),
                new ScriptedHostObservation()), Request(Binding("exec-01", "activation-01")));
            QualificationRequest asked = Assert.Single(qualifier.Asked);
            Assert.Equal("C:\\data\\exec-01\\frames/frame-b.jpg", asked.Locator);
            //◆ The frozen bounds and the frame's own producer binding, neither invented here.
            Assert.Equal(1048576L, asked.Bounds.MaxBytes);
            Assert.Equal(320, asked.Bounds.MaxWidth);
            Assert.Equal("sha-256-of-frame-b", asked.Binding.Sha256);
            Assert.Equal(new[] { "frame-b" }, files.Candidates);
            //◆ A still belongs to no video job, and its source digest binds that exact frame.
            QualifiedArtifact still = Assert.Single(offers.Created[0].Artifacts);
            Assert.Null(still.JobId);
            Assert.Equal(RepresentationRules.JpegV1RuleId, still.QualificationRule);
            //◆ The source digest is the framed, domain-separated digest of that exact input, recomputed here
            //◆  through the shared primitive rather than read back from the production derivation, so this
            //◆  states the framing independently instead of agreeing with whatever it produced.
            Assert.Equal(ValueDigest.Of(ImmutableArray.Create(new[]
                { "mega-media-source-inputs-v1", "frame-b", "sha-256-of-frame-b" })), still.SourceDigest);
            Assert.NotEqual("frame-b|sha-256-of-frame-b", still.SourceDigest);
        }

        //◆ A still the qualifier refuses is a typed gap naming that refusal, never a qualified row and never a
        //◆  healthy default. A candidate that merely changed while it was read is retryable and records nothing.
        [Fact]
        public void ReconcileExecution_RecordsATypedGap_ForAStillItsQualifierRefuses()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var qualifier = new ScriptedQualifier();
            qualifier.ScriptResult(ScriptedQualifier.Refused(QualificationRefusal.Truncated));
            Settling(read, StillRow(5, "still-1", "frame-b"));
            Reached(Recovery(offers, new RecoveryCustody(), read, Union(), new ScriptedOutcomePolicy(),
                Assessed(), new ScriptedVideo(), new ScriptedWorkFiles(), qualifier, new ScriptedProcessRead(),
                new ScriptedHostObservation()), Request(Binding("exec-01", "activation-01")));
            Assert.Empty(offers.Created[0].Artifacts);
            GapFact gap = Assert.Single(offers.Created[0].Gaps);
            Assert.Equal("recovered-still-still-1", gap.Identity);
            Assert.Equal(GapKind.Truncated, gap.Kind);
            Assert.Contains("truncated", gap.Reason);

            //◆ Changed is a writer holding the candidate: retryable, and never a defect of these bytes, so
            //◆  NOTHING is recorded against it — no gap and no artifact — and the candidate stays owned for a
            //◆  later pass on a fresh cut.
            //◇ The claim is what the record holds, not which owed arm reaches the answer's reason: several arms
            //◇ can be owed in one pass and only the first names it, which is no product guarantee.
            var retryable = new RecordCourseOffers();
            var changedRead = new ScriptedRecordRead();
            var changedQualifier = new ScriptedQualifier();
            Settling(changedRead, StillRow(5, "still-1", "frame-b"));
            Reached(Recovery(retryable, new RecoveryCustody(), changedRead, Union(),
                new ScriptedOutcomePolicy(), Assessed(), new ScriptedVideo(), new ScriptedWorkFiles(),
                changedQualifier, new ScriptedProcessRead(), new ScriptedHostObservation()),
                Request(Binding("exec-01", "activation-01")));
            //◆ The qualifier WAS asked, so this is a refusal to record rather than a candidate never offered.
            Assert.Single(changedQualifier.Asked);
            Assert.Empty(retryable.Created[0].Gaps);
            Assert.Empty(retryable.Created[0].Artifacts);
        }

        //◆ The real session-diagnostics rows this prefix holds reach the assessor: one coverage per diagnostics
        //◆  identity, each from that identity's own LATEST row, and never an unestablished set while real rows
        //◆  exist. Observer totals are cumulative, so a later row states them and they are never added.
        [Fact]
        public void ReconcileExecution_FoldsEachDiagnosticsIdentityFromItsOwnLatestRow()
        {
            var read = new ScriptedRecordRead();
            var completeness = new ScriptedCompleteness();
            completeness.ScriptAssessment(ScriptedCompleteness.Established(EvidenceCompleteness.Complete));
            Settling(read, DiagnosticsRow(5, "session-diag-1", 3), DiagnosticsRow(6, "session-diag-2", 1),
                DiagnosticsRow(7, "session-diag-1", 9));
            Reached(Recovery(new RecordCourseOffers(), new RecoveryCustody(), read, Union(),
                new ScriptedOutcomePolicy(), completeness, new ScriptedVideo(), new ScriptedWorkFiles()),
                Request(Binding("exec-01", "activation-01")));
            CompletenessFacts asked = Assert.Single(completeness.Asked);
            //◆ Two identities, not three rows, and the repeated identity carries its own later count.
            Assert.Equal(2, asked.UnassignedDiagnostics.Length);
            Assert.Equal(9L, asked.UnassignedDiagnostics[0].RecordedDiagnostics.Value);
            Assert.Equal(1L, asked.UnassignedDiagnostics[1].RecordedDiagnostics.Value);
            Assert.Equal(DiagnosticsCollection.Observed, asked.UnassignedDiagnostics[0].Collection);
        }

        //◆ A fact THIS worker authors is stamped from one reading of the host clock, in this worker's own
        //◆  configured domain. With no reading established the stamp stays absent rather than a manufactured
        //◆  zero, and the pass still records what it actually knows.
        [Fact]
        public void ReconcileExecution_StampsItsOwnNewFactsFromOneHostClockReading()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var video = new ScriptedVideo();
            var host = new ScriptedHostObservation();
            video.ScriptAnswer(ScriptedVideo.Verified("C:\\data\\exec-01\\videos\\job-1-attempt-1.mp4",
                PublishedBytes()));
            Settling(read, ProgressRow(4, "job-1", "attempt-1", JobStanding.Processing));
            Reached(Recovery(offers, new RecoveryCustody(), read, Union(), new ScriptedOutcomePolicy(),
                Assessed(), video, new ScriptedWorkFiles(), new ScriptedQualifier(), new ScriptedProcessRead(),
                host), Request(Binding("exec-01", "activation-01")));
            JobProgress completed = Assert.Single(offers.Created[0].Progress);
            Assert.Equal("mega-clock-recovery-test", completed.Observed.ClockDomain);
            Assert.Equal(7000000L, completed.Observed.ReceiptTick);
            //◆ One reading for the whole pass, not one per appended fact.
            Assert.Equal(1, host.Reads);

            var absent = new RecordCourseOffers();
            var absentRead = new ScriptedRecordRead();
            var silent = new ScriptedHostObservation();
            var absentVideo = new ScriptedVideo();
            absentVideo.ScriptAnswer(ScriptedVideo.Verified("C:\\data\\exec-01\\videos\\job-1-attempt-1.mp4",
                PublishedBytes()));
            silent.ScriptNoReading();
            Settling(absentRead, ProgressRow(4, "job-1", "attempt-1", JobStanding.Processing));
            Reached(Recovery(absent, new RecoveryCustody(), absentRead, Union(), new ScriptedOutcomePolicy(),
                Assessed(), absentVideo, new ScriptedWorkFiles(), new ScriptedQualifier(),
                new ScriptedProcessRead(), silent), Request(Binding("exec-01", "activation-01")));
            JobProgress unstamped = Assert.Single(absent.Created[0].Progress);
            Assert.Null(unstamped.Observed);
            Assert.Equal(JobStanding.Completed, unstamped.Standing);
        }

        //◆ An accepted completion is a prior pass's observation. Where THIS pass observes that the output that
        //◆  completion names no longer binds its own bytes, that completion authorizes no deletion: the raw
        //◆  inputs it would have stood in for are the only remaining copy and they are retained.
        //◆ The standing here is Completed and the frames are genuinely eligible, so an empty removal set can
        //◆  only be the mismatch — the non-terminal arrangement could never have reclaimed anything anyway.
        [Fact]
        public void ReconcileExecution_ReclaimsNoRawInput_WhenThisPassDisprovesAnAlreadyCompletedOutput()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var video = new ScriptedVideo();
            var files = new ScriptedWorkFiles();
            video.ScriptAnswer(ScriptedVideo.Verified("C:\\data\\exec-01\\videos\\job-1-attempt-1.mp4",
                new ContentBinding(999, "sha-256-of-some-other-bytes")));
            Settling(read, ProgressRow(4, "job-1", "attempt-1", JobStanding.Completed));
            ReconcileAnswer owed = Recovery(offers, new RecoveryCustody(), read, Union(),
                    new ScriptedOutcomePolicy(), Assessed(), video, files)
                .ReconcileExecution(Request(Binding("exec-01", "activation-01")), CancellationToken.None);
            //◆ The output was actively confirmed before anything was deleted, and that confirmation failed.
            Assert.Single(video.Verifications);
            Assert.Empty(files.Removed);
            Assert.DoesNotContain("absence:frame-a", offers.Created[0].Appends);
            Assert.DoesNotContain("absence:frame-b", offers.Created[0].Appends);
            //◆ The arm stays named in the answer, whatever else this pass went on to settle.
            Assert.Contains("do not match the length and digest", owed.Reason);
        }

        //◆ The control that makes the case above discriminate: the SAME Completed standing and the SAME eligible
        //◆  frames, with an output this pass confirms, do reclaim. So the guard withdraws authority only on
        //◆  disproof, and an absent or merely busy encoder leaves that accepted completion's authority intact.
        [Fact]
        public void ReconcileExecution_ReclaimsTheRawInput_WhenThisPassConfirmsThatCompletedOutput()
        {
            var confirmed = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var video = new ScriptedVideo();
            var files = new ScriptedWorkFiles();
            video.ScriptAnswer(ScriptedVideo.Verified("C:\\data\\exec-01\\videos\\job-1-attempt-1.mp4",
                PublishedBytes()));
            Settling(read, ProgressRow(4, "job-1", "attempt-1", JobStanding.Completed));
            Reached(Recovery(confirmed, new RecoveryCustody(), read, Union(), new ScriptedOutcomePolicy(),
                Assessed(), video, files), Request(Binding("exec-01", "activation-01")));
            Assert.Single(video.Verifications);
            Assert.Equal(new[] { "frame-a", "frame-b" }, files.Removed);
            Assert.Equal(new[] { "absence:frame-a", "absence:frame-b" }, confirmed.Created[0].Appends);

            //◆ And an encoder that establishes nothing changes nothing: the accepted completion still stands.
            var unknown = new RecordCourseOffers();
            var unknownRead = new ScriptedRecordRead();
            var unknownFiles = new ScriptedWorkFiles();
            Settling(unknownRead, ProgressRow(4, "job-1", "attempt-1", JobStanding.Completed));
            Reached(Recovery(unknown, new RecoveryCustody(), unknownRead, Union(), new ScriptedOutcomePolicy(),
                Assessed(), new ScriptedVideo(), unknownFiles), Request(Binding("exec-01", "activation-01")));
            Assert.Equal(new[] { "frame-a", "frame-b" }, unknownFiles.Removed);
        }

        [Fact]
        public void ReconcileExecution_KeepsCompletedInputsAndLeavesFinalizationOwedWhenJobSetIsUnknown()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var video = new ScriptedVideo();
            var files = new ScriptedWorkFiles();
            video.ScriptAnswer(ScriptedVideo.Verified("C:\\data\\exec-01\\videos\\job-1-attempt-1.mp4",
                PublishedBytes()));
            Settling(read, ProgressRow(4, "job-1", "attempt-1", JobStanding.Completed));
            var union = new ScriptedWindowUnion();
            union.ScriptJobs(default(ImmutableArray<VideoJob>));
            var answer = Recovery(offers, new RecoveryCustody(), read, union,
                new ScriptedOutcomePolicy(), Assessed(), video, files)
                .ReconcileExecution(Request(Binding("exec-01", "activation-01")), CancellationToken.None);
            Assert.Equal(ReconcileStatus.Pending, answer.Status);
            Assert.Empty(files.Removed);
            Assert.Empty(offers.Created[0].Appends);
        }

        [Fact]
        public void Retire_SweepsNothingWithoutItsPrerequisites_ThenTheExactPromisedMembership()
        {
            var owedOffers = new RecordCourseOffers();
            var owedRead = new ScriptedRecordRead();
            var owedCleanup = new ScriptedFrameCleanup();
            var owedEncoder = new ScriptedVideoRetirement();
            owedEncoder.ScriptStatus(VideoRetirementStatus.Owed);
            Settling(owedRead, ProgressRow(4, "job-1", "attempt-1", JobStanding.Completed),
                StillRow(5, "still-1", "frame-b"));
            IRecovery owedRecovery = Recovery(owedOffers, new RecoveryCustody(), owedRead, Union(), Assessed(),
                new ScriptedWorkFiles(), owedCleanup, owedEncoder, new ScriptedQualificationRetirement());
            Reached(owedRecovery, Request(Binding("exec-01", "activation-01")));
            Assert.Equal(ReconcileStatus.Pending,
                owedRecovery.Retire(Healthy(), CancellationToken.None).Status);
            //◆ Doubt deletes nothing: the pool was not even asked.
            Assert.Empty(owedCleanup.Swept);
            Assert.Single(owedRecovery.ReadRetainedBindings());
            Assert.Equal(0, owedOffers.Created[0].Closes);
            owedEncoder.ScriptStatus(VideoRetirementStatus.Retired);
            Assert.Equal(ReconcileStatus.Settled, owedRecovery.Retire(Healthy(), CancellationToken.None).Status);
            Assert.Equal(new[] { "frame-a", "frame-b" }, Assert.Single(owedCleanup.Swept));
            Assert.Empty(owedRecovery.ReadRetainedBindings());

            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var cleanup = new ScriptedFrameCleanup();
            //◆ This execution's own job reached a terminal observation, so no media attempt of it may still be
            //◆  acting and nothing of its own blocks the sweep. An arrangement whose encode merely deferred
            //◆  keeps its attempt slot, and retirement then correctly sweeps nothing at all.
            Settling(read, ProgressRow(4, "job-1", "attempt-1", JobStanding.Completed),
                StillRow(5, "still-1", "frame-b"));
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, Union(), Assessed(),
                new ScriptedWorkFiles(), cleanup, new ScriptedVideoRetirement(),
                new ScriptedQualificationRetirement());
            Reached(recovery, Request(Binding("exec-01", "activation-01")));
            Assert.Equal(ReconcileStatus.Settled, recovery.Retire(Healthy(), CancellationToken.None).Status);
            //◆ Exactly one sweep, naming every promised frame once: the window's two and the still's, deduped.
            Assert.Equal(new[] { "frame-a", "frame-b" }, Assert.Single(cleanup.Swept));
            //◆ The retirement walk is its own, additional to the pass's one fold, and its cursor was released.
            Assert.Equal(2, read.Opened.Count);
            Assert.Equal(1, read.Opened[1].Closes);
            Assert.Empty(recovery.ReadRetainedBindings());
        }

        [Fact]
        public void Retire_RetriesTheSameEvidencePrefixAfterAnOwedCursorClose()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var cleanup = new ScriptedFrameCleanup();
            ExecutionBinding binding = Binding("exec-01", "activation-01");
            Settling(read, ProgressRow(4, "job-1", "attempt-1", JobStanding.Completed),
                StillRow(5, "still-1", "frame-b"));
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, Union(), Assessed(),
                new ScriptedWorkFiles(), cleanup, new ScriptedVideoRetirement(),
                new ScriptedQualificationRetirement());
            Reached(recovery, Request(binding));

            read.ScriptClose(ScriptedEvidenceCursor.Unreturned(RecordFault.Busy));
            Assert.Equal(ReconcileStatus.Pending, recovery.Retire(Healthy(), CancellationToken.None).Status);
            Assert.Empty(cleanup.Swept);
            Assert.Equal(0, offers.Created[0].Closes);
            RecordPrefix original = read.LastEvidencePrefix;
            Assert.NotNull(original);
            int sourceReads = read.SourceReads;

            var later = new RecordPrefix(binding, RecordStream.Evidence, original.SourceId,
                original.End + 64, original.LastSequence + 1, "later-chain");
            read.ScriptSources(new SourceRead(RecordReadStatus.Read, RecordFault.None,
                ScriptedCourse.PrefixFor(binding, RecordStream.Commands), later, null, null));
            read.Opened[1].NextClose = ScriptedEvidenceCursor.Retired();
            read.ScriptClose(ScriptedEvidenceCursor.Retired());

            Assert.Equal(ReconcileStatus.Settled, recovery.Retire(Healthy(), CancellationToken.None).Status);
            Assert.Equal(sourceReads, read.SourceReads);
            Assert.Same(original, read.LastEvidencePrefix);
            Assert.Equal(3, read.Opened.Count);
            Assert.Equal(new[] { "frame-a", "frame-b" }, Assert.Single(cleanup.Swept));
        }

        [Fact]
        public void Retire_WithholdsSweepWhenTheBoundPrefixChanges()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var cleanup = new ScriptedFrameCleanup();
            Settling(read, ProgressRow(4, "job-1", "attempt-1", JobStanding.Completed),
                StillRow(5, "still-1", "frame-b"));
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, Union(), Assessed(),
                new ScriptedWorkFiles(), cleanup, new ScriptedVideoRetirement(),
                new ScriptedQualificationRetirement());
            Reached(recovery, Request(Binding("exec-01", "activation-01")));

            read.ScriptOpen(RecordReadStatus.Unavailable, true);
            read.EvidenceBindFault = RecordFault.Busy;
            Assert.Equal(ReconcileStatus.Pending, recovery.Retire(Healthy(), CancellationToken.None).Status);
            Assert.Empty(cleanup.Swept);
            int discoveryReads = read.SourceReads;

            read.ScriptOpen(RecordReadStatus.Changed, true);
            read.EvidenceBindClose = ScriptedEvidenceCursor.Unreturned(RecordFault.IoFailure);
            offers.Created[0].ScriptClose(ScriptedCourse.StillHeld(RecordFault.Busy));
            Assert.True(recovery.Retire(Healthy(), CancellationToken.None).NativeCustodyOwed);
            Assert.Single(recovery.ReadRetainedBindings());

            read.ScriptOpen(RecordReadStatus.Read, false);
            read.EvidenceBindClose = ScriptedEvidenceCursor.Retired();
            offers.Created[0].ScriptClose(ScriptedCourse.BothClosed());
            ReconcileAnswer residue = recovery.Retire(Healthy(), CancellationToken.None);
            Assert.Equal(ReconcileStatus.Unavailable, residue.Status);
            Assert.False(residue.NativeCustodyOwed);
            Assert.Equal(new[] { ReconcilePending.CleanupOwed }, residue.Pending);
            Assert.Empty(recovery.ReadRetainedBindings());
            Assert.Empty(cleanup.Swept);
            Assert.Equal(discoveryReads, read.SourceReads);
            Assert.Single(read.Opened);
        }

        [Fact]
        public void Retire_ClosesTheCourseAndWithholdsSweepWhenEvidenceDiscoveryFails()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var cleanup = new ScriptedFrameCleanup();
            Settling(read, ProgressRow(4, "job-1", "attempt-1", JobStanding.Completed));
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, Union(), Assessed(),
                new ScriptedWorkFiles(), cleanup, new ScriptedVideoRetirement(),
                new ScriptedQualificationRetirement());
            Reached(recovery, Request(Binding("exec-01", "activation-01")));

            read.ScriptSources(new SourceRead(RecordReadStatus.Unavailable, RecordFault.IoFailure,
                null, null, null, null));
            ReconcileAnswer result = recovery.Retire(Healthy(), CancellationToken.None);
            Assert.Equal(ReconcileStatus.Unavailable, result.Status);
            Assert.False(result.NativeCustodyOwed);
            Assert.Equal(new[] { ReconcilePending.CleanupOwed }, result.Pending);
            Assert.Equal(1, Assert.Single(offers.Created).Closes);
            Assert.Empty(recovery.ReadRetainedBindings());
            Assert.Empty(cleanup.Swept);
        }

        //◆ Retain precedes Open, so a never-opened course — one whose Open was refused, or answered nothing at
        //◆  all — is a real retained native course that nothing but this retirement will ever end. It is
        //◆  CLOSED here and its custody cleared, exactly as an opened course's is.
        //◆ Nothing of it is read and no frame of it is swept: with no accepted open this process established
        //◆  no activation, so neither the frozen frame bound nor the port's own subject exists and no promised
        //◆  membership can be built.
        //◆ And NO cleanup debt is reported for it. Having established no activation, this process also
        //◆  acquired no promised membership and did no media work on that execution, so it holds no residue of
        //◆  it to disclose. A refused Open is the routine answer while another writer is still live, and that
        //◆  writer owns its own frames; a later pass of whoever does open the course sweeps them.
        //◇ Why neither of the other two answers is available: closed admission means no later pass can accept
        //◇ this course's open, so an owed Pending would never end — and this worker's own exit reads an
        //◇ Unavailable + CleanupOwed retirement as a retirement FAILURE, so a fabricated residue is not a
        //◇ harmless over-disclosure.
        //◆ A genuine withhold is unaffected, and is proved where it is real: an unsafe source read or a changed
        //◆  bound prefix, both AFTER an accepted open, still withhold and disclose CleanupOwed.
        //◆ One such course never stops another's: the execution whose open WAS accepted sweeps exactly its own
        //◆  promised membership in the same pass and closes too.
        [Fact]
        public void Retire_ClosesTheNeverOpenedCourse_WithNoSweepAndNoCleanupDebt()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var cleanup = new ScriptedFrameCleanup();
            Settling(read, ProgressRow(4, "job-1", "attempt-1", JobStanding.Completed),
                StillRow(5, "still-1", "frame-b"));
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, Union(), Assessed(),
                new ScriptedWorkFiles(), cleanup, new ScriptedVideoRetirement(),
                new ScriptedQualificationRetirement());

            //◆ The course's own refusal to open, reported as itself over the course it already retained.
            offers.ScriptOpen(ScriptedCourse.Unopened(RecordOpenStatus.Busy, RecordFault.Busy));
            ReconcileAnswer refused = recovery.ReconcileExecution(Request(Binding("exec-01", "activation-01")),
                CancellationToken.None);
            Assert.Equal(ReconcileStatus.Busy, refused.Status);
            Assert.True(refused.NativeCustodyOwed);
            //◆ A course that answered its open with nothing at all: no standing is accepted from a null reply
            //◆  either, and that course is retained on the same terms.
            offers.ScriptOpen(null);
            ReconcileAnswer unanswered = recovery.ReconcileExecution(Request(Binding("exec-02", "activation-01")),
                CancellationToken.None);
            Assert.Equal(ReconcileStatus.Unavailable, unanswered.Status);
            Assert.True(unanswered.NativeCustodyOwed);
            //◆ And one healthy course of this same worker, whose open was accepted and whose job is terminal.
            offers.ScriptOpen(ScriptedCourse.Opened());
            Reached(recovery, Request(Binding("exec-03", "activation-01")));
            Assert.Equal(new[] { "exec-01", "exec-02", "exec-03" },
                Executions(recovery.ReadRetainedBindings()));

            ReconcileAnswer retired = recovery.Retire(Healthy(), CancellationToken.None);
            //◆ Every course closed exactly once, so no record stream is left open by a never-opened course.
            Assert.Equal(3, offers.Created.Count);
            Assert.Equal(1, offers.Created[0].Closes);
            Assert.Equal(1, offers.Created[1].Closes);
            Assert.Equal(1, offers.Created[2].Closes);
            Assert.Empty(recovery.ReadRetainedBindings());
            //◆ Exactly one sweep, the opened execution's own promised membership; neither never-opened course's
            //◆  frames were touched.
            Assert.Equal(new[] { "frame-a", "frame-b" }, Assert.Single(cleanup.Swept));
            //◆ Two evidence cursors only: the opened execution's own pass fold and its retirement walk. A
            //◆  never-opened course reads nothing, so no membership of it is ever part-built.
            Assert.Equal(2, read.Opened.Count);
            //◆ This retirement really ended, with no debt invented from executions it never opened: no record
            //◆  course remains, so there is nothing owed and nothing to disclose.
            Assert.Equal(ReconcileStatus.Settled, retired.Status);
            Assert.False(retired.NativeCustodyOwed);
            Assert.Empty(retired.Pending);
        }

        //◆ An accepted activation may freeze NO capture terms: the live owner persists
        //◆  FrozenPolicyResolution(Unavailable, null, null, None) when its own policy resolution threw, which
        //◆  is a supported state that deliberately does not block activation, and that null Terms round-trips
        //◆  through the record, so a later writer replays exactly it.
        //◆ This course IS opened and its Commands exclusion IS this process's, so retirement is the one owner
        //◆  that must end it. It does: the course is closed and its custody cleared, and the independent
        //◆  healthy execution still sweeps exactly its own promised membership in the same pass.
        //◆ Nothing of this execution is swept. The frozen bound is what sizes this owner's own promised
        //◆  membership, so without it no membership is built, and an EMPTY membership must never be handed to
        //◆  the port: the port refuses only an unestablished set and would treat an empty one as naming
        //◆  nothing, deleting every frame file it found.
        //◇ The answer must not be Pending: the accepted activation is immutable and a later pass replays the
        //◇ same row, so an owed retirement would never end and ProcessExit's retirement loop would never
        //◇ return — the same worker hang this family already removed for a never-opened course.
        //◇ Unresolved: whether such an execution can be proven to hold no frames at all, which would settle
        //◇ with nothing claimed instead. The two closing assertions below are the conservative choice taken
        //◇ until that is resolved -- disclose the cleanup debt -- and are what a resolution would flip.
        [Fact]
        public void Retire_EndsTheCourseWhoseActivationFrozeNoCaptureTerms_WithoutSweepingOnUnknownMembership()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var cleanup = new ScriptedFrameCleanup();
            Settling(read, ProgressRow(4, "job-1", "attempt-1", JobStanding.Completed),
                StillRow(5, "still-1", "frame-b"));
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, Union(), Assessed(),
                new ScriptedWorkFiles(), cleanup, new ScriptedVideoRetirement(),
                new ScriptedQualificationRetirement());

            //◆ One execution whose accepted activation froze no capture terms, and one independent healthy
            //◆  execution of the same worker, whose own job is terminal.
            offers.ScriptUnresolvedPolicy(true);
            Reached(recovery, Request(Binding("exec-01", "activation-01")));
            offers.ScriptUnresolvedPolicy(false);
            Reached(recovery, Request(Binding("exec-02", "activation-01")));
            Assert.Equal(new[] { "exec-01", "exec-02" }, Executions(recovery.ReadRetainedBindings()));
            //◆ Both courses really opened, so this is the accepted-open family: the term-less execution is
            //◆  distinguished from a never-opened course, whose own case is separate.
            Assert.Equal(2, offers.Created.Count);
            Assert.Equal(1, offers.Created[0].Opens);
            Assert.Equal(1, offers.Created[1].Opens);

            ReconcileAnswer retired = recovery.Retire(Healthy(), CancellationToken.None);
            //◆ Both courses closed exactly once, so neither record stream is left open by a course whose
            //◆  activation froze no terms.
            Assert.Equal(1, offers.Created[0].Closes);
            Assert.Equal(1, offers.Created[1].Closes);
            Assert.Empty(recovery.ReadRetainedBindings());
            //◆ Exactly one sweep, the healthy execution's own promised membership. The term-less execution was
            //◆  never swept, on an empty membership or any other.
            Assert.Equal(new[] { "frame-a", "frame-b" }, Assert.Single(cleanup.Swept));
            //◇ The conservative choice named above: disclosed rather than settled clean.
            Assert.Equal(ReconcileStatus.Unavailable, retired.Status);
            Assert.Equal(new[] { ReconcilePending.CleanupOwed }, retired.Pending);
        }

        [Fact]
        public void Retire_WithNoRetainedCourseDoesNotInventCleanupResidueAfterMediaFailure()
        {
            var cleanup = new ScriptedFrameCleanup();
            var encoder = new ScriptedVideoRetirement();
            encoder.ScriptStatus(VideoRetirementStatus.Failed);
            IRecovery recovery = Recovery(new RecordCourseOffers(), new RecoveryCustody(),
                new ScriptedRecordRead(), Union(), Assessed(), new ScriptedWorkFiles(),
                cleanup, encoder, new ScriptedQualificationRetirement());

            ReconcileAnswer result = recovery.Retire(Healthy(), CancellationToken.None);
            Assert.Equal(ReconcileStatus.Settled, result.Status);
            Assert.False(result.NativeCustodyOwed);
            Assert.Empty(recovery.ReadRetainedBindings());
            Assert.Empty(cleanup.Swept);
        }

        //◆ An artifact whose acknowledgement was lost is submitted again on a later pass with its OWN payload,
        //◆  not a newer one. The host clock genuinely advances between the passes, so the artifact and the
        //◆  completion carrying a second instant would be the same identity with a different payload — which
        //◆  the record refuses for ever — and this case fails if that happens.
        [Fact]
        public void ReconcileExecution_ResubmitsTheSameAuthoredFacts_WhenAnAcknowledgementWasLost()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var video = new ScriptedVideo();
            var host = new ScriptedHostObservation();
            host.ScriptAdvancing();
            video.ScriptEncode(ScriptedVideo.Verified("C:\\data\\exec-01\\.video-scratch\\job-1-a.mp4",
                new ContentBinding(2048, "sha-256-of-the-encoded-output")));
            //◆ The first artifact append is never acknowledged; the next one is accepted.
            offers.ScriptArtifactAnswers(ScriptedCourse.Unacknowledged(), ScriptedCourse.Accepted());
            Settling(read);
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, Union(),
                new ScriptedOutcomePolicy(), Assessed(), video, new ScriptedWorkFiles(), new ScriptedQualifier(),
                new ScriptedProcessRead(), host);
            ExecutionBinding binding = Binding("exec-01", "activation-01");
            //◆ So the first pass records the artifact and nothing further.
            Reached(recovery, Request(binding));
            Assert.Single(offers.Created[0].Artifacts);
            Assert.Empty(offers.Created[0].Progress);

            //◆ The retry submits the SAME artifact — same identity and same observation — and then its
            //◆ completion, whose observation is that same authored one.
            Reached(recovery, Request(binding));
            Assert.Equal(2, offers.Created[0].Artifacts.Count);
            Assert.Equal(offers.Created[0].Artifacts[0].ArtifactId, offers.Created[0].Artifacts[1].ArtifactId);
            Assert.Same(offers.Created[0].Artifacts[0].Observed, offers.Created[0].Artifacts[1].Observed);
            JobProgress completion = Assert.Single(offers.Created[0].Progress);
            Assert.Equal(JobStanding.Completed, completion.Standing);
            Assert.Same(offers.Created[0].Artifacts[0].Observed, completion.Observed);
            //◆ The clock really did move between the two passes, so the sameness above is the mechanism's.
            Assert.Equal(2, host.Reads);
            //◆ The retry asks for the SAME attempt, which that owner resumes rather than starting again: its
            //◆  slot answers the identical attempt with the native session it retained, so a repeated request
            //◆  is that one attempt's own continuation. No SECOND attempt identity and no second scratch is
            //◆  ever formed, which is what a second native course would require.
            Assert.Equal(2, video.Encodes.Count);
            Assert.Equal(video.Encodes[0].AttemptId, video.Encodes[1].AttemptId);
            Assert.Equal(video.Encodes[0].ScratchLocator, video.Encodes[1].ScratchLocator);
            Assert.Equal(video.Encodes[0].Job.JobId, video.Encodes[1].Job.JobId);
        }

        //◆ An artifact accepted while its own completion is refused leaves exactly one canonical pair to
        //◆ finish. The retry makes healthy progress: the same artifact again, and the same completion it
        //◆ already authored, so one job ends with one artifact identity and one terminal observation.
        [Fact]
        public void ReconcileExecution_FinishesTheSameCanonicalPair_WhenOnlyTheCompletionWasRefused()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var video = new ScriptedVideo();
            var host = new ScriptedHostObservation();
            host.ScriptAdvancing();
            video.ScriptEncode(ScriptedVideo.Verified("C:\\data\\exec-01\\.video-scratch\\job-1-a.mp4",
                new ContentBinding(2048, "sha-256-of-the-encoded-output")));
            //◆ The artifact is accepted; this job's own completion is refused once and then accepted.
            offers.ScriptProgressAnswers(ScriptedCourse.Rejected(), ScriptedCourse.Accepted());
            Settling(read);
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, Union(),
                new ScriptedOutcomePolicy(), Assessed(), video, new ScriptedWorkFiles(), new ScriptedQualifier(),
                new ScriptedProcessRead(), host);
            ExecutionBinding binding = Binding("exec-01", "activation-01");
            ReconcileAnswer refused = recovery.ReconcileExecution(Request(binding), CancellationToken.None);
            //◆ The record's own refusal is this operation's answer, not a settled or pending success.
            Assert.Equal(ReconcileStatus.Refused, refused.Status);
            Assert.Single(offers.Created[0].Artifacts);
            Assert.Single(offers.Created[0].Progress);

            Reached(recovery, Request(binding));
            //◆ One canonical artifact identity and one canonical completion, each submitted twice unchanged.
            Assert.Equal(2, offers.Created[0].Artifacts.Count);
            Assert.Equal(offers.Created[0].Artifacts[0].ArtifactId, offers.Created[0].Artifacts[1].ArtifactId);
            Assert.Same(offers.Created[0].Artifacts[0].Observed, offers.Created[0].Artifacts[1].Observed);
            Assert.Equal(2, offers.Created[0].Progress.Count);
            Assert.Same(offers.Created[0].Progress[0].Observed, offers.Created[0].Progress[1].Observed);
            Assert.Equal(offers.Created[0].Progress[0].AttemptId, offers.Created[0].Progress[1].AttemptId);
            //◆ No second attempt key and no second scratch: the retry resumes the one attempt that owner's slot
            //◆  still holds, so the same attempt finished its own work on its own retained inputs.
            Assert.Equal(2, video.Encodes.Count);
            Assert.Equal(video.Encodes[0].AttemptId, video.Encodes[1].AttemptId);
            Assert.Equal(video.Encodes[0].ScratchLocator, video.Encodes[1].ScratchLocator);
        }

        [Fact]
        public void ReconcileExecution_AdvancesTheNextJob_WhenTheHeldCompletionIsReadBack()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var video = new ScriptedVideo();
            var host = new ScriptedHostObservation();
            host.ScriptAdvancing();
            video.ScriptEncode(ScriptedVideo.Verified(@"C:\data\exec-01\.video-scratch\job-1-a.mp4",
                new ContentBinding(2048, "sha-256-of-the-encoded-output")));
            offers.ScriptProgressAnswers(new FactWriteAnswer(FactWriteStatus.Uncertain, RecordFault.IoFailure, null),
                new FactWriteAnswer(FactWriteStatus.Existing, RecordFault.None, null));
            VideoJob next = Job("job-2", "window-a");
            Settling(read, JobRow(4, next));
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, Union(),
                new ScriptedOutcomePolicy(), Assessed(), video, new ScriptedWorkFiles(), new ScriptedQualifier(),
                new ScriptedProcessRead(), host);
            ReconcileRequest request = Request(Binding("exec-01", "activation-01"));

            recovery.ReconcileExecution(request, CancellationToken.None);
            var course = Assert.Single(offers.Created);
            QualifiedArtifact artifact = Assert.Single(course.Artifacts);
            JobProgress completed = Assert.Single(course.Progress);
            Assert.Equal(JobStanding.Completed, completed.Standing);
            Assert.Single(video.Encodes);

            var artifactRow = new RecordedEvidence(5, EvidenceFactKind.QualifiedArtifact, null, null, null,
                null, null, null, null, artifact, null);
            var completionRow = new RecordedEvidence(6, EvidenceFactKind.JobProgress, null, null, null,
                null, null, null, completed, null, null);
            Settling(read, JobRow(4, next), artifactRow, completionRow);
            recovery.ReconcileExecution(request, CancellationToken.None);

            Assert.Same(course, Assert.Single(offers.Created));
            Assert.Equal(2, video.Encodes.Count);
            Assert.Equal("job-2", video.Encodes[1].Job.JobId);
        }

        [Fact]
        public void ReconcileExecution_RetriesTheIrrecoverableVerdictWithoutEncodingAgain()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var video = new ScriptedVideo();
            var host = new ScriptedHostObservation();
            host.ScriptAdvancing();
            video.ScriptEncode(new VideoProcessingAnswer(VideoProcessingStatus.Irrecoverable, null, VideoPendingReason.None,
                "original encoder verdict", CleanupOutcome.RemovalUnconfirmed));
            offers.ScriptProgressAnswers(new FactWriteAnswer(FactWriteStatus.Uncertain, RecordFault.IoFailure, null),
                ScriptedCourse.Accepted());
            Settling(read);
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, Union(),
                new ScriptedOutcomePolicy(), Assessed(), video, new ScriptedWorkFiles(), new ScriptedQualifier(),
                new ScriptedProcessRead(), host);
            ReconcileRequest request = Request(Binding("exec-01", "activation-01"));

            recovery.ReconcileExecution(request, CancellationToken.None);
            var course = Assert.Single(offers.Created);
            JobProgress original = Assert.Single(course.Progress);
            Assert.Equal(JobStanding.Irrecoverable, original.Standing);
            Assert.Equal("original encoder verdict; scratch removal unconfirmed", original.Reason);

            recovery.ReconcileExecution(request, CancellationToken.None);

            Assert.Single(video.Encodes);
            Assert.Equal(2, course.Progress.Count);
            Assert.Same(original, course.Progress[1]);
        }

        //◆ A later writer whose tenure is positively exclusive records ONE genuinely new observation that the
        //◆ live ownership has ended, carrying the terminal the shared policy elected FROM THE ORIGINAL CAUSE.
        //◆ The original row is never rewritten, so its own producer's payload and time stand untouched and the
        //◆ terminal's basis still names it. Nothing here claims a process died.
        [Fact]
        public void ReconcileExecution_AppendsItsOwnOwnershipEndObservation_WithoutRewritingTheOriginalCause()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var outcomes = new ScriptedOutcomePolicy();
            var host = new ScriptedHostObservation();
            var proposal = new TerminalProposal(TerminalOutcome.Failed, 1L, null,
                new TerminalBasis(BasisKind.Lifecycle, "cause-1"));
            outcomes.ScriptDecision(new ExecutionDecision(ContinuationKind.Stop, null, proposal));
            Unlatched(read, LifecycleRow(2, "cause-1", Reference("admission-1", 1), null));
            Reached(Recovery(offers, new RecoveryCustody(), read, Union(), outcomes, Assessed(),
                new ScriptedVideo(), new ScriptedWorkFiles(), new ScriptedQualifier(),
                new ScriptedProcessRead(), host), Request(Binding("exec-01", "activation-01")));
            //◆ The election was made from the ORIGINAL recorded cause, never from a fact recovery authored:
            //◆  the policy maps an ownership end to Failed or Interrupted, so feeding it back would turn a
            //◆  healthy end into an interruption.
            LifecycleFact asked = Assert.Single(outcomes.PendingCauses);
            Assert.Equal("cause-1", asked.Identity);
            Assert.Equal(LifecycleFactKind.Deadline, asked.Kind);
            //◆ Exactly one ENDING append, and it is a NEW observation rather than the original row again. The
            //◆  pass's own operational identity row is appended beside it and is never this claim's subject.
            LifecycleFact appended = Only(offers.Created[0], LifecycleFactKind.LiveOwnershipEnded);
            Assert.NotEqual("cause-1", appended.Identity);
            Assert.Contains("cause-1", appended.Identity);
            Assert.Equal(LifecycleFactKind.LiveOwnershipEnded, appended.Kind);
            //◆ No process death, exit or native effect is inferred from holding the writer exclusion.
            Assert.Equal(BoundaryKind.None, appended.Boundary);
            Assert.Equal(BoundaryObservationKind.None, appended.Observation);
            Assert.Equal(ObservedEffect.None, appended.Effect);
            Assert.Null(appended.Participant);
            Assert.Equal(OwnClosureScope.None, appended.ClosureScope);
            //◆ Its command is the original cause's own known command, and its observation is THIS worker's own
            //◆  reading in its own clock domain — not the original's time and not a fabricated instant.
            Assert.Equal("admission-1", appended.Command.AdmissionId);
            Assert.Equal("mega-clock-recovery-test", appended.Observed.ClockDomain);
            //◆ The terminal is the policy's own, and its basis still names the ORIGINAL cause. Exactly one
            //◆  terminal was proposed at all, so no operational row carried one.
            Assert.Same(proposal, Assert.Single(Proposals(offers.Created[0])));
            Assert.Equal("cause-1", proposal.Basis.FactId);
        }

        //◆ A context-only event the shared authority elects no terminal for appends NOTHING: a row latching no
        //◆ terminal would be re-elected and re-stamped under its own identity by every later pass and conflict
        //◆ for ever. And an earlier such event must not hide a later eligible cause — eligibility is that one
        //◆ authority's answer, asked of each recorded cause in its own order.
        [Fact]
        public void ReconcileExecution_AppendsNothingWithoutAnElectedTerminal_AndIsNotMaskedByAnEarlierContext()
        {
            var quiet = new RecordCourseOffers();
            var quietRead = new ScriptedRecordRead();
            var quietOutcomes = new ScriptedOutcomePolicy();
            quietOutcomes.ScriptDecision(new ExecutionDecision(ContinuationKind.Continue, null, null));
            Unlatched(quietRead, LifecycleRow(2, "context-1", null, null));
            Reached(Recovery(quiet, new RecoveryCustody(), quietRead, Union(), quietOutcomes, Assessed(),
                new ScriptedVideo(), new ScriptedWorkFiles()), Request(Binding("exec-01", "activation-01")));
            Assert.Single(quietOutcomes.PendingCauses);
            //◆ No ENDING row and no terminal at all. The operational identity row beside them latches nothing,
            //◆  so it cannot stand in for an election this authority declined to make.
            Assert.Empty(Ended(quiet.Created[0]));
            Assert.Empty(Proposals(quiet.Created[0]));

            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var outcomes = new ScriptedOutcomePolicy();
            var proposal = new TerminalProposal(TerminalOutcome.Failed, 1L, null,
                new TerminalBasis(BasisKind.Lifecycle, "cause-2"));
            outcomes.ScriptDecisions(new ExecutionDecision(ContinuationKind.Continue, null, null),
                new ExecutionDecision(ContinuationKind.Stop, null, proposal));
            Unlatched(read, LifecycleRow(2, "context-1", null, null), LifecycleRow(3, "cause-2", null, null));
            Reached(Recovery(offers, new RecoveryCustody(), read, Union(), outcomes, Assessed(),
                new ScriptedVideo(), new ScriptedWorkFiles()), Request(Binding("exec-01", "activation-01")));
            //◆ Both recorded causes were offered to the one authority, in their own appended order.
            Assert.Equal(2, outcomes.PendingCauses.Count);
            Assert.Equal("context-1", outcomes.PendingCauses[0].Identity);
            Assert.Equal("cause-2", outcomes.PendingCauses[1].Identity);
            //◆ The later eligible cause is the one elected from, and the one the new ending names.
            LifecycleFact appended = Only(offers.Created[0], LifecycleFactKind.LiveOwnershipEnded);
            Assert.Contains("cause-2", appended.Identity);
            Assert.DoesNotContain("context-1", appended.Identity);
            Assert.Same(proposal, Assert.Single(Proposals(offers.Created[0])));
        }

        //◆ An execution whose own producer recorded NO cause at all can never reach a boundary to finalize on,
        //◆ and no later pass of any worker elects one: the missing input is a producer's fact. So the obligation
        //◆ is answered as exactly the arm it is, typed unavailable rather than runnable, and nothing is forged.
        //◇ The control is the SAME finished prefix carrying its producer's own latched terminal, which settles,
        //◇ so this answer discriminates on the absent cause instead of refusing every execution it reaches.
        [Fact]
        public void ReconcileExecution_AnswersOwedFinalizationAsUnadvanceable_WhenNoCauseOfItsOwnWasRecorded()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var files = new ScriptedWorkFiles();
            Finished(read);
            //◆ Its materialization is finished and its completeness established, so the ONLY thing missing is
            //◆  the cause its stopped producer never recorded: one admitted command and no lifecycle row.
            read.ScriptCommandRows(CommandRows(
                CommandRow(1, Accepted("admission-1", 1, CommandStage.Completed, CommandIntent.EnterText,
                    Session("session-1", 1), ObjectiveResultKind.Failed))), RecordReadStatus.End);
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, Union(),
                new ScriptedOutcomePolicy(), Assessed(), new ScriptedVideo(), files);
            ExecutionBinding binding = Binding("exec-01", "activation-01");
            ReconcileAnswer blocked = recovery.ReconcileExecution(Request(binding), CancellationToken.None);
            //◆ The owed obligation itself is unchanged and named exactly; only its runnability is stated.
            Assert.Equal(ReconcileStatus.Unavailable, blocked.Status);
            Assert.Equal(new[] { ReconcilePending.FinalizationOwed, ReconcilePending.NativeCustodyOwed },
                blocked.Pending);
            Assert.True(blocked.NativeCustodyOwed);
            //◆ Nothing was invented to make it finishable: no elected terminal, no ownership end, no closure,
            //◆  no finalization and no publication of either scope.
            Assert.Empty(Proposals(offers.Created[0]));
            Assert.Empty(Ended(offers.Created[0]));
            Assert.Empty(offers.Created[0].Appends);
            Assert.Empty(offers.Created[0].Publications);
            Assert.Empty(files.Published);
            //◆ And it is no exit from custody: the course this pass took stays retained until an actual
            //◆  observed Close, which is the only thing that clears it.
            Assert.Equal(new[] { "exec-01" }, Executions(recovery.ReadRetainedBindings()));
            Assert.Equal(ReconcileStatus.Settled, recovery.Retire(Healthy(), CancellationToken.None).Status);
            Assert.Equal(1, offers.Created[0].Closes);
            Assert.Empty(recovery.ReadRetainedBindings());

            var settling = new RecordCourseOffers();
            var settlingRead = new ScriptedRecordRead();
            Finished(settlingRead);
            Assert.Equal(ReconcileStatus.Settled, Recovery(settling, new RecoveryCustody(), settlingRead,
                    Union(), new ScriptedOutcomePolicy(), Assessed(), new ScriptedVideo(),
                    new ScriptedWorkFiles())
                .ReconcileExecution(Request(Binding("exec-01", "activation-01")),
                    CancellationToken.None).Status);
            Assert.Contains("finalized:recovered-finalized-exec-01", settling.Created[0].Appends);
        }

        //◆ The known host of this execution is actually OBSERVED, and what is recorded is a participant's own
        //◆  standing: its exact pid and birth, the reading's own finding time, and no occurrence at all for a
        //◆  nonpresence. Nothing about a boundary loss is claimed, so this row is not the shape the one shared
        //◆  classification reads as an original source loss and would expect failure footage for.
        [Fact]
        public void ReconcileExecution_RecordsItsKnownHostsStanding_AsObservedParticipantEvidenceNotALoss()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var host = new ScriptedHostObservation();
            offers.ScriptActivationHost(new ParticipantIdentity(777, HostBirth, "runtime-host"));
            host.ScriptStanding(777, HostBirth, ProcessState.NotPresent, null, Finding(9100000L));
            Settling(read);
            Reached(Recovery(offers, new RecoveryCustody(), read, Union(), new ScriptedOutcomePolicy(),
                Assessed(), new ScriptedVideo(), new ScriptedWorkFiles(), new ScriptedQualifier(),
                new ScriptedProcessRead(), host), Request(Binding("exec-01", "activation-01")));
            //◆ ONE bounded reading, naming exactly the one PRIOR identity this prefix made known: this worker's
            //◆  own running process is never a subject of a prior-loss observation.
            ObserveProcessesRequest asked = Assert.Single(host.Observed);
            ProcessRef subject = Assert.Single(asked.Processes);
            Assert.Equal(777, subject.Pid);
            Assert.Equal(HostBirth, subject.StartTime);
            LifecycleFact appended = Assert.Single(
                Observations(offers.Created[0], BoundaryObservationKind.ProcessNotPresent));
            //◆ A participant fact, NOT a boundary observation: the two mirrored classifiers qualify an original
            //◆  loss only from BoundaryObservation, so a Participant row cannot be read as one.
            Assert.Equal(LifecycleFactKind.Participant, appended.Kind);
            Assert.Equal(BoundaryKind.RuntimeHost, appended.Boundary);
            //◆ NotPresent maps only to ProcessNotPresent: never Exited, StopObserved or Disconnected.
            Assert.Equal(BoundaryObservationKind.ProcessNotPresent, appended.Observation);
            //◆ The actual identity observed, carried faithfully, in the shared role text of its boundary.
            Assert.Equal(777, appended.Participant.Pid);
            Assert.Equal(HostBirth, appended.Participant.StartTime);
            Assert.Equal("runtime-host", appended.Participant.Role);
            Assert.Equal("runtime-host", appended.ParticipantId);
            //◆ The FINDING is the reading's own, in the host reader's own domain rather than this worker's, and
            //◆  a nonpresence carries NO occurrence: nothing is reinterpreted as the moment it ended.
            Assert.Equal("mega-clock-host-reader", appended.Observed.ClockDomain);
            Assert.Equal(9100000L, appended.Observed.ReceiptTick);
            Assert.Null(appended.Source);
            //◆ It attributes nothing and elects nothing: no command, no effect, no closure, and no terminal
            //◆  proposal travelled with it.
            Assert.Null(appended.Command);
            Assert.Equal(ObservedEffect.None, appended.Effect);
            Assert.Equal(OwnClosureScope.None, appended.ClosureScope);
            Assert.Null(appended.Session);
            Assert.Empty(Proposals(offers.Created[0]));
            //◆ Its identity is this execution's own and holds no clock part, so any later process rebuilds it.
            Assert.Contains("exec-01", appended.Identity);
            Assert.DoesNotContain("9100000", appended.Identity);
        }

        //◆ A PREVIOUS worker's own identity row — the exact shape this component itself writes — is a subject,
        //◆  so a later worker observes that identity once and keeps its established exit occurrence.
        //◆ What is never a subject again is the ANSWER: an identity whose exit or absence row already stands is
        //◆  not re-observed or re-stamped, while an identity row still without one is observed exactly once,
        //◆  however many workers have come and gone. So observations cannot amplify and a retry cannot conflict.
        [Fact]
        public void ReconcileExecution_ObservesAPreviousWorkersIdentityOnce_AndNeverObservesItsOwnObservation()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var host = new ScriptedHostObservation();
            //◆ The previous, now dead worker: a different process from the one running this recovery.
            var dead = new ParticipantIdentity(5150, WorkerBirth, "shared-video-worker");
            host.ScriptStanding(5150, WorkerBirth, ProcessState.Exited, Occurred(9200000L), Finding(9200000L));
            SettlingWith(read, IdentityRow(3, "worker-identity-1", dead));
            Reached(Recovery(offers, new RecoveryCustody(), read, Union(), new ScriptedOutcomePolicy(),
                Assessed(), new ScriptedVideo(), new ScriptedWorkFiles(), new ScriptedQualifier(),
                new ScriptedProcessRead(), host), Request(Binding("exec-01", "activation-01")));
            //◆ Exactly the dead worker was asked about: this running worker is excluded from a prior-loss
            //◆  observation even though its own identity row is the same shape.
            ProcessRef subject = Assert.Single(Assert.Single(host.Observed).Processes);
            Assert.Equal(5150, subject.Pid);
            Assert.DoesNotContain(FirstWorkerPid, AskedPids(host));
            LifecycleFact appended = Assert.Single(
                Observations(offers.Created[0], BoundaryObservationKind.ProcessExitObserved));
            Assert.Equal(LifecycleFactKind.Participant, appended.Kind);
            Assert.Equal(BoundaryKind.SharedVideoWorker, appended.Boundary);
            //◆ The dead worker's exact identity, never this recovery process's own and never a guess from it.
            Assert.Equal(5150, appended.Participant.Pid);
            Assert.Equal(WorkerBirth, appended.Participant.StartTime);
            Assert.Equal("shared-video-worker", appended.Participant.Role);
            //◆ An established exit keeps the occurrence the reader actually established, preserved exactly:
            //◆  its Observed UTC interval, its interval shape and its own resolution.
            Assert.Equal(Disposition.Observed, appended.Source.UtcDisposition);
            Assert.Equal(ExitUtc, appended.Source.UtcBefore);
            Assert.Equal(ExitUtc + ExitResolution, appended.Source.UtcAfter);
            Assert.Equal(TimeShape.Interval, appended.Source.Shape);
            Assert.Equal(ExitResolution, appended.Source.Precision);
            //◆ And NO raw source tick is invented for it: the reader derives none from UTC, so none appears
            //◆  here either, while the finding keeps its own separate receipt in its own domain.
            Assert.False(appended.Source.SourceKnown);
            Assert.Equal(0L, appended.Source.SourceTick);
            Assert.Equal(9200000L, appended.Observed.ReceiptTick);
            Assert.Equal(appended.Observed.ClockDomain, appended.Source.ClockDomain);
            //◆ This pass's own identity row stands beside it, for the worker actually running.
            LifecycleFact mine = Assert.Single(
                Observations(offers.Created[0], BoundaryObservationKind.ProcessIdentityObserved));
            Assert.Equal(FirstWorkerPid, mine.Participant.Pid);
            Assert.Equal(FirstWorkerBirth, mine.Participant.StartTime);

            //◆ A genuinely FRESH worker (6200) over the same prefix, holding the dead worker's identity row,
            //◆  its accepted exit row and the earlier worker's own identity row, with a clock that moves so
            //◆  any re-authoring would be visible as a new instant.
            //◆ 4242 is now a previous worker too, and its identity row carries no accepted observation, so it
            //◆  IS a valid prior subject. It is scripted Alive: a still-running predecessor is not a death.
            var second = new RecordCourseOffers();
            var again = new ScriptedRecordRead();
            var laterHost = new ScriptedHostObservation();
            var fresh = new ScriptedProcessRead();
            fresh.ScriptSelf(6200, FreshBirth);
            laterHost.ScriptAdvancing();
            laterHost.ScriptStanding(5150, WorkerBirth, ProcessState.Exited, Occurred(9900000L),
                Finding(9900000L));
            laterHost.ScriptStanding(mine.Participant.Pid, mine.Participant.StartTime, ProcessState.Alive,
                null, Finding(9900000L));
            SettlingWith(again, IdentityRow(3, "worker-identity-1", dead), LifecycleRow(4, appended),
                LifecycleRow(5, mine));
            Reached(Recovery(second, new RecoveryCustody(), again, Union(), new ScriptedOutcomePolicy(),
                Assessed(), new ScriptedVideo(), new ScriptedWorkFiles(), new ScriptedQualifier(), fresh,
                laterHost), Request(Binding("exec-01", "activation-01")));
            //◆ ONE reading, asking about EXACTLY the one identity whose observation does not yet stand: the
            //◆  earlier worker, by its exact pid and birth.
            ProcessRef reasked = Assert.Single(Assert.Single(laterHost.Observed).Processes);
            Assert.Equal(FirstWorkerPid, reasked.Pid);
            Assert.Equal(FirstWorkerBirth, reasked.StartTime);
            //◆ The dead worker is NOT asked about again: its accepted exit row is the answer, so neither that
            //◆  row nor any identity it names is ever a second subject.
            Assert.DoesNotContain(5150, AskedPids(laterHost));
            //◆ And no exit is fabricated for the Alive predecessor, so the accepted 5150 row stays the only
            //◆  exit this execution holds, with its own first occurrence and finding untouched.
            Assert.Empty(Deaths(second.Created[0]));
            Assert.Equal(ExitUtc, appended.Source.UtcBefore);
            Assert.Equal(9200000L, appended.Observed.ReceiptTick);
            //◆ The one new row is this fresh worker's own identity, under its own exact pid and birth.
            LifecycleFact theirs = Assert.Single(second.Created[0].RecoveredLifecycles);
            Assert.Equal(BoundaryObservationKind.ProcessIdentityObserved, theirs.Observation);
            Assert.Equal(6200, theirs.Participant.Pid);
            Assert.Equal(FreshBirth, theirs.Participant.StartTime);
            Assert.NotEqual(mine.Identity, theirs.Identity);

            //◆ An exit whose occurrence the reader could NOT establish is still recorded as an exit, but with
            //◆  no occurrence at all: an Unavailable source is never promoted into an instant.
            var unestablished = new RecordCourseOffers();
            var unestablishedRead = new ScriptedRecordRead();
            var unestablishedHost = new ScriptedHostObservation();
            unestablishedHost.ScriptStanding(5150, WorkerBirth, ProcessState.Exited, NoOccurrence(9200000L),
                Finding(9200000L));
            SettlingWith(unestablishedRead, IdentityRow(3, "worker-identity-1", dead));
            Reached(Recovery(unestablished, new RecoveryCustody(), unestablishedRead, Union(),
                new ScriptedOutcomePolicy(), Assessed(), new ScriptedVideo(), new ScriptedWorkFiles(),
                new ScriptedQualifier(), new ScriptedProcessRead(), unestablishedHost),
                Request(Binding("exec-01", "activation-01")));
            LifecycleFact unknownExit = Assert.Single(
                Observations(unestablished.Created[0], BoundaryObservationKind.ProcessExitObserved));
            Assert.Null(unknownExit.Source);
            Assert.Equal(9200000L, unknownExit.Observed.ReceiptTick);
        }

        //◆ Alive, Unknown and a row naming another identity than the one asked about are never a death: no
        //◆  exit and no absence is recorded from any of them, and the healthy work of the pass still runs, so
        //◆  unestablished metadata can never hold up a job or a finalization.
        [Fact]
        public void ReconcileExecution_RecordsNoDeath_ForAliveUnknownOrAMisnamedStanding_AndStillDoesItsWork()
        {
            var alive = new RecordCourseOffers();
            var aliveRead = new ScriptedRecordRead();
            var aliveHost = new ScriptedHostObservation();
            var video = new ScriptedVideo();
            alive.ScriptActivationHost(new ParticipantIdentity(777, HostBirth, "runtime-host"));
            aliveHost.ScriptStanding(777, HostBirth, ProcessState.Alive, null, Finding(9100000L));
            Settling(aliveRead);
            ReconcileAnswer living = Recovery(alive, new RecoveryCustody(), aliveRead, Union(),
                    new ScriptedOutcomePolicy(), Assessed(), video, new ScriptedWorkFiles(),
                    new ScriptedQualifier(), new ScriptedProcessRead(), aliveHost)
                .ReconcileExecution(Request(Binding("exec-01", "activation-01")), CancellationToken.None);
            Assert.Empty(Deaths(alive.Created[0]));
            Assert.Contains("Alive", living.Reason);
            //◆ The media arm was still reached and reported its own standing: an Alive host is not a blocker.
            Assert.Single(video.Encodes);

            //◆ No scripted standing at all: the reader answers Unknown, and Unknown stays Unknown.
            var unknown = new RecordCourseOffers();
            var unknownRead = new ScriptedRecordRead();
            unknown.ScriptActivationHost(new ParticipantIdentity(777, HostBirth, "runtime-host"));
            Settling(unknownRead);
            ReconcileAnswer unreadable = Observing(unknown, unknownRead, new ScriptedHostObservation());
            Assert.Empty(Deaths(unknown.Created[0]));
            Assert.Contains("Unknown", unreadable.Reason);

            //◆ A standing for the same pid at ANOTHER birth is a different process, so it is not this
            //◆  subject's standing and nothing is recorded from it.
            var misnamed = new RecordCourseOffers();
            var misnamedRead = new ScriptedRecordRead();
            var misnamedHost = new ScriptedHostObservation();
            misnamed.ScriptActivationHost(new ParticipantIdentity(777, HostBirth, "runtime-host"));
            misnamedHost.ScriptMisnamedStanding(777, WorkerBirth, ProcessState.NotPresent);
            Settling(misnamedRead);
            ReconcileAnswer wrong = Observing(misnamed, misnamedRead, misnamedHost);
            Assert.Empty(Deaths(misnamed.Created[0]));
            Assert.Contains("another process identity", wrong.Reason);

            //◆ A HEALTHY execution whose participant could not be read still settles: it is reconciled,
            //◆  finalized and published, its notes are visible, and they add no owed obligation. Unestablished
            //◆  metadata is disclosed, never a wedge that holds a finished execution open.
            var settling = new RecordCourseOffers();
            var settlingRead = new ScriptedRecordRead();
            var settlingHost = new ScriptedHostObservation();
            settling.ScriptActivationHost(new ParticipantIdentity(777, HostBirth, "runtime-host"));
            settlingHost.ScriptStanding(777, HostBirth, ProcessState.Alive, null, Finding(9100000L));
            Finished(settlingRead);
            ReconcileAnswer settled = Recovery(settling, new RecoveryCustody(), settlingRead, Union(),
                    new ScriptedOutcomePolicy(), Assessed(), new ScriptedVideo(), new ScriptedWorkFiles(),
                    new ScriptedQualifier(), new ScriptedProcessRead(), settlingHost)
                .ReconcileExecution(Request(Binding("exec-01", "activation-01")), CancellationToken.None);
            Assert.Equal(ReconcileStatus.Settled, settled.Status);
            //◆ No owed obligation of any kind was added by the note.
            Assert.Empty(settled.Pending);
            Assert.DoesNotContain("still owed", settled.Reason);
            //◆ And the note is actually carried rather than silently dropped on the published path.
            Assert.Contains("participant notes: ", settled.Reason);
            Assert.Contains("Alive", settled.Reason);
            Assert.Contains("reconciled, finalized and published", settled.Reason);
            Assert.Empty(Deaths(settling.Created[0]));
        }

        //◆ A FINALIZED record is immutable: it is not even observed for, and the gap is left as it is, with the
        //◆  existing settlement unchanged and no owed arm it does not owe. A recording that is merely CLOSED
        //◆  still takes this evidence, because the record's own fourth exception admits an inert participant
        //◆  observation between its closure and its finalization. A reading that answers an ended cut is
        //◆  reported as itself and appends no observation.
        [Fact]
        public void ReconcileExecution_RecordsParticipantEvidenceAfterClosure_ButNeverIntoAFinalizedRecord()
        {
            var sealedOffers = new RecordCourseOffers();
            var sealedRead = new ScriptedRecordRead();
            var sealedHost = new ScriptedHostObservation();
            sealedOffers.ScriptActivationHost(new ParticipantIdentity(777, HostBirth, "runtime-host"));
            sealedHost.ScriptStanding(777, HostBirth, ProcessState.NotPresent, null, Finding(9100000L));
            Settled(sealedRead);
            ReconcileAnswer settled = Recovery(sealedOffers, new RecoveryCustody(), sealedRead, Union(),
                    new ScriptedOutcomePolicy(), Assessed(), new ScriptedVideo(), new ScriptedWorkFiles(),
                    new ScriptedQualifier(), new ScriptedProcessRead(), sealedHost)
                .ReconcileExecution(Request(Binding("exec-01", "activation-01")), CancellationToken.None);
            Assert.Empty(sealedHost.Observed);
            Assert.Empty(sealedOffers.Created[0].RecoveredLifecycles);
            //◆ The existing settlement is unchanged, and its own answer still claims nothing owed.
            Assert.Equal(ReconcileStatus.Settled, settled.Status);
            Assert.DoesNotContain("still owed", settled.Reason);

            //◆ A recording already closed by its own producer, which is what the live owner leaves behind
            //◆  before it kicks an owed-work worker. This is the normal post-release world, and the owner's
            //◆  own law admits the inert observation there, so both the identity and the finding are recorded.
            var closedOffers = new RecordCourseOffers();
            var closedRead = new ScriptedRecordRead();
            var closedHost = new ScriptedHostObservation();
            closedOffers.ScriptActivationHost(new ParticipantIdentity(777, HostBirth, "runtime-host"));
            closedHost.ScriptStanding(777, HostBirth, ProcessState.NotPresent, null, Finding(9100000L));
            SettlingWith(closedRead, ClosureRow(3, "recording-closed-1"));
            ReconcileAnswer closed = Observing(closedOffers, closedRead, closedHost);
            Assert.Single(closedHost.Observed);
            Assert.Single(Observations(closedOffers.Created[0], BoundaryObservationKind.ProcessIdentityObserved));
            Assert.Single(Observations(closedOffers.Created[0], BoundaryObservationKind.ProcessNotPresent));
            Assert.DoesNotContain("already finalized", closed.Reason);

            //◆ An ended reading is reported as itself and appends no observation. The identity row authored
            //◆  before it stands, because the cut had not ended when it was submitted.
            var expiredOffers = new RecordCourseOffers();
            var expiredRead = new ScriptedRecordRead();
            var expiredHost = new ScriptedHostObservation();
            expiredOffers.ScriptActivationHost(new ParticipantIdentity(777, HostBirth, "runtime-host"));
            expiredHost.ScriptReading(ReadingStatus.Expired);
            Settling(expiredRead);
            ReconcileAnswer expired = Observing(expiredOffers, expiredRead, expiredHost);
            Assert.Equal(ReconcileStatus.Expired, expired.Status);
            Assert.Empty(Deaths(expiredOffers.Created[0]));
        }

        //◆ This worker's own identity is recorded BEFORE anything native starts, once per execution whatever
        //◆  the job count, and an already accepted row is reused rather than restamped.
        [Fact]
        public void ReconcileExecution_RecordsItsOwnProducerIdentityBeforeNativeMedia_OnceForTheWholeExecution()
        {
            //◆ A refused identity append stops the pass BEFORE the media surface or any scratch is reached,
            //◆  which is what orders the identity ahead of the native work.
            var blocked = new RecordCourseOffers();
            var blockedRead = new ScriptedRecordRead();
            var blockedVideo = new ScriptedVideo();
            var blockedFiles = new ScriptedWorkFiles();
            blocked.ScriptWrite(new FactWriteAnswer(FactWriteStatus.Refused, RecordFault.Closed, null));
            Settling(blockedRead);
            Recovery(blocked, new RecoveryCustody(), blockedRead, Union(), new ScriptedOutcomePolicy(),
                    Assessed(), blockedVideo, blockedFiles, new ScriptedQualifier(), new ScriptedProcessRead(),
                    new ScriptedHostObservation())
                .ReconcileExecution(Request(Binding("exec-01", "activation-01")), CancellationToken.None);
            Assert.Empty(blockedVideo.Encodes);
            Assert.Empty(blockedFiles.Scratches);

            //◆ TWO jobs and a clock that genuinely moves: still ONE identity row, because its key is this
            //◆  worker's own pid and birth and carries no job, attempt or instant.
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var host = new ScriptedHostObservation();
            var union = new ScriptedWindowUnion();
            host.ScriptAdvancing();
            union.ScriptJobs(ImmutableArray.Create(new[] { Job("job-1", "window-a"), Job("job-2", "window-a") }));
            Settling(read, JobRow(4, Job("job-2", "window-a")));
            Reached(Recovery(offers, new RecoveryCustody(), read, union, new ScriptedOutcomePolicy(), Assessed(),
                new ScriptedVideo(), new ScriptedWorkFiles(), new ScriptedQualifier(), new ScriptedProcessRead(),
                host), Request(Binding("exec-01", "activation-01")));
            LifecycleFact mine = Assert.Single(
                Observations(offers.Created[0], BoundaryObservationKind.ProcessIdentityObserved));
            Assert.Equal(LifecycleFactKind.Participant, mine.Kind);
            Assert.Equal(BoundaryKind.SharedVideoWorker, mine.Boundary);
            Assert.Equal(4242, mine.Participant.Pid);
            Assert.Equal("shared-video-worker", mine.Participant.Role);
            //◆ No occurrence, no command and no terminal: an identity is not an ending.
            Assert.Null(mine.Source);
            Assert.Null(mine.Command);
            Assert.Empty(Proposals(offers.Created[0]));
            Assert.Empty(Ended(offers.Created[0]));

            //◆ The SAME worker over a prefix that already holds that row authors nothing again, so its first
            //◆  payload and time stand and no second instant can conflict with them.
            var again = new RecordCourseOffers();
            var heldRead = new ScriptedRecordRead();
            var laterHost = new ScriptedHostObservation();
            laterHost.ScriptAdvancing();
            SettlingWith(heldRead, LifecycleRow(3, mine));
            Reached(Recovery(again, new RecoveryCustody(), heldRead, Union(), new ScriptedOutcomePolicy(),
                Assessed(), new ScriptedVideo(), new ScriptedWorkFiles(), new ScriptedQualifier(),
                new ScriptedProcessRead(), laterHost), Request(Binding("exec-01", "activation-01")));
            Assert.Empty(again.Created[0].RecoveredLifecycles);
        }

        [Fact]
        public void ReconcileExecution_LeavesCaptureOpen_WithoutAnExactHostLoss()
        {
            foreach (ProcessState state in new[] { ProcessState.Alive, ProcessState.Unknown, ProcessState.NotPresent })
            {
                var offers = new RecordCourseOffers();
                var read = new ScriptedRecordRead();
                var host = new ScriptedHostObservation();
                offers.ScriptActivationHost(new ParticipantIdentity(777, HostBirth, "runtime-host"));
                read.ScriptRows(Rows(WindowRow(1, "window-a")), RecordReadStatus.End);
                if (state == ProcessState.Alive)
                    host.ScriptStanding(777, HostBirth, state, null, Finding(9100000L));
                if (state == ProcessState.NotPresent)
                    host.ScriptMisnamedStanding(777, WorkerBirth, state);

                //◆ The substitute throws on any unexpected closure call.
                Observing(offers, read, host);

                ProcessRef observedHost = Assert.Single(Assert.Single(host.Observed).Processes);
                Assert.Equal(777, observedHost.Pid);
                Assert.Equal(HostBirth, observedHost.StartTime);
                Assert.Empty(Deaths(Assert.Single(offers.Created)));
                Assert.Empty(offers.Created[0].DefinedJobs);
            }
        }

        //◆ The whole settling arrangement with one scripted host reader, for the participant cases.
        private static ReconcileAnswer Observing(RecordCourseOffers offers, ScriptedRecordRead read,
            ScriptedHostObservation host)
        {
            return Recovery(offers, new RecoveryCustody(), read, Union(), new ScriptedOutcomePolicy(), Assessed(),
                    new ScriptedVideo(), new ScriptedWorkFiles(), new ScriptedQualifier(),
                    new ScriptedProcessRead(), host)
                .ReconcileExecution(Request(Binding("exec-01", "activation-01")), CancellationToken.None);
        }

        //◆ The settling arrangement with its own Commands prefix stated row by row, so a case adds the
        //◆  participant or closure rows its claim is about without restating the evidence side.
        private static void SettlingWith(ScriptedRecordRead read, params RecordedCommand[] extra)
        {
            Settling(read);
            var rows = new RecordedCommand[2 + extra.Length];
            rows[0] = CommandRow(1, Accepted("admission-1", 1, CommandStage.Completed, CommandIntent.EnterText,
                Session("session-1", 1), ObjectiveResultKind.Failed));
            rows[1] = LifecycleRow(2, "cause-1", null, Latched("term-1", "cause-1"));
            for (int i = 0; i < extra.Length; i++) rows[2 + i] = extra[i];
            read.ScriptCommandRows(ImmutableArray.Create(rows), RecordReadStatus.End);
        }

        //◆ One worker's own recorded identity row, the exact inert shape this component itself writes, so a
        //◆  case states the world a PREVIOUS worker actually leaves behind rather than an invented one.
        private static RecordedCommand IdentityRow(long sequence, string identity,
            ParticipantIdentity participant)
        {
            var fact = new LifecycleFact(identity, LifecycleFactKind.Participant,
                BoundaryKind.SharedVideoWorker, BoundaryObservationKind.ProcessIdentityObserved,
                ObservedEffect.None, TerminalDeliveryStanding.None, participant.Role, participant, null,
                Finding(8000000L), null, null, OwnClosureScope.None, null, null, 1L);
            return new RecordedCommand(sequence, CommandFactKind.Lifecycle, null, null, fact, null, null, null,
                null, null, null);
        }

        //◆ One Commands row carrying an actual authored fact verbatim, so a convergence case folds back exactly
        //◆  the bytes the subject itself produced rather than a restatement of them.
        private static RecordedCommand LifecycleRow(long sequence, LifecycleFact fact)
        {
            return new RecordedCommand(sequence, CommandFactKind.Lifecycle, null, null, fact, null, null, null,
                null, null, null);
        }

        //◆ One reading in the HOST reader's own clock domain, deliberately not this worker's, so a case can
        //◆  tell the reading's own finding from a stamp of this pass.
        private static ObservationTime Finding(long receiptTick)
        {
            return new ObservationTime("mega-clock-host-reader", false, 0, receiptTick, Disposition.Observed,
                new DateTimeOffset(2026, 11, 1, 13, 0, 0, TimeSpan.Zero),
                new DateTimeOffset(2026, 11, 1, 13, 0, 0, TimeSpan.Zero), TimeShape.Point, TimeSpan.FromTicks(1));
        }

        //◆ The exact shape the real host reader emits for an ESTABLISHED exit (ClockCoordinates.Exit): no
        //◆  source tick at all, because none is ever derived from UTC, an Observed UTC interval
        //◆  [exit, exit + resolution], and the finding's own receipt tick in the finding's own domain.
        //◇ A fixture declaring sourceKnown true would assert a value no reader can produce, which is what let
        //◇ an unreachable condition look proved.
        private static ObservationTime Occurred(long receiptTick)
        {
            return new ObservationTime("mega-clock-host-reader", false, 0, receiptTick, Disposition.Observed,
                ExitUtc, ExitUtc + ExitResolution, TimeShape.Interval, ExitResolution);
        }

        //◆ ClockCoordinates.Unestablished: the reader found no occurrence, so UTC is Unavailable and the
        //◆  source coordinates are empty. It must still drop rather than become an exit instant.
        private static ObservationTime NoOccurrence(long receiptTick)
        {
            return new ObservationTime("mega-clock-host-reader", false, 0, receiptTick, Disposition.Unavailable,
                default(DateTimeOffset), default(DateTimeOffset), TimeShape.Point, ExitResolution);
        }

        private static readonly DateTimeOffset HostBirth =
            new DateTimeOffset(2026, 11, 1, 11, 30, 0, TimeSpan.Zero);

        private static readonly DateTimeOffset WorkerBirth =
            new DateTimeOffset(2026, 11, 1, 11, 45, 0, TimeSpan.Zero);

        private static readonly DateTimeOffset FreshBirth =
            new DateTimeOffset(2026, 11, 1, 12, 15, 0, TimeSpan.Zero);

        //◆ The identity the process reader observes as Self unless a case scripts another one, which is what
        //◆  makes the FIRST pass's own worker a previous worker to every later one.
        private const int FirstWorkerPid = 4242;

        private static readonly DateTimeOffset FirstWorkerBirth =
            new DateTimeOffset(2026, 11, 1, 12, 0, 0, TimeSpan.Zero);

        //◆ The exit instant the operating system recorded, and the resolution it recorded it at, which is what
        //◆  makes the preserved occurrence an interval rather than a point.
        private static readonly DateTimeOffset ExitUtc =
            new DateTimeOffset(2026, 11, 1, 12, 59, 0, TimeSpan.Zero);

        private static readonly TimeSpan ExitResolution = TimeSpan.FromMilliseconds(1);

        //◆ The one recovered lifecycle row of that kind, so a claim about an ending is never satisfied by an
        //◆  operational identity row appended beside it.
        private static LifecycleFact Only(ScriptedCourse course, LifecycleFactKind kind)
        {
            LifecycleFact found = null;
            for (int i = 0; i < course.RecoveredLifecycles.Count; i++)
            {
                LifecycleFact fact = course.RecoveredLifecycles[i];
                if (fact == null || fact.Kind != kind) continue;
                Assert.Null(found);
                found = fact;
            }
            Assert.NotNull(found);
            return found;
        }

        //◆ The recovered live-ownership-end rows of this course, so "no ending was appended" is a claim about
        //◆  endings rather than about every row the pass wrote.
        private static List<LifecycleFact> Ended(ScriptedCourse course)
        {
            var found = new List<LifecycleFact>();
            for (int i = 0; i < course.RecoveredLifecycles.Count; i++)
            {
                LifecycleFact fact = course.RecoveredLifecycles[i];
                if (fact != null && fact.Kind == LifecycleFactKind.LiveOwnershipEnded) found.Add(fact);
            }
            return found;
        }

        //◆ Every exact pid this reader was asked about, across every reading, so "that identity was not
        //◆  re-observed" is a claim about the actual requests rather than only about what was appended.
        private static List<int> AskedPids(ScriptedHostObservation host)
        {
            var asked = new List<int>();
            for (int i = 0; i < host.Observed.Count; i++)
                for (int p = 0; p < host.Observed[i].Processes.Length; p++)
                    asked.Add(host.Observed[i].Processes[p].Pid);
            return asked;
        }

        //◆ Every recovered row that states a process ended or was absent, so "nothing was read as a death" is
        //◆  one claim over both findings rather than two half-claims.
        private static List<LifecycleFact> Deaths(ScriptedCourse course)
        {
            var found = Observations(course, BoundaryObservationKind.ProcessExitObserved);
            found.AddRange(Observations(course, BoundaryObservationKind.ProcessNotPresent));
            return found;
        }

        //◆ The recovered participant rows of that exact observation, in order.
        private static List<LifecycleFact> Observations(ScriptedCourse course, BoundaryObservationKind kind)
        {
            var found = new List<LifecycleFact>();
            for (int i = 0; i < course.RecoveredLifecycles.Count; i++)
            {
                LifecycleFact fact = course.RecoveredLifecycles[i];
                if (fact != null && fact.Kind == LifecycleFactKind.Participant && fact.Observation == kind)
                    found.Add(fact);
            }
            return found;
        }

        //◆ The terminal proposals this course actually carried, without the null an inert row travels with.
        private static List<TerminalProposal> Proposals(ScriptedCourse course)
        {
            var found = new List<TerminalProposal>();
            for (int i = 0; i < course.RecoveredTerminals.Count; i++)
                if (course.RecoveredTerminals[i] != null) found.Add(course.RecoveredTerminals[i]);
            return found;
        }

        private static string[] WindowIds(ImmutableArray<WindowFact> windows)
        {
            var ids = new string[windows.Length];
            for (int i = 0; i < windows.Length; i++) ids[i] = windows[i].WindowId;
            return ids;
        }

        //◆ Reaches the subject and discards its answer, for a case whose claim is the custody or the appends
        //◆  the call left behind rather than the standing it reported.
        private static void Reached(IRecovery recovery, ReconcileRequest request)
        {
            recovery.ReconcileExecution(request, CancellationToken.None);
        }

        //◆ The default arrangement opens a course whose answer carries no evidence prefix, so a case about
        //◆  course custody alone reaches the owed remaining-recovery branch without any read.
        private static IRecovery Recovery(RecordCourseOffers offers, RecoveryCustody custody)
        {
            return Recovery(offers, custody, new ScriptedRecordRead(), new ScriptedWindowUnion());
        }

        private static IRecovery Recovery(RecordCourseOffers offers, RecoveryCustody custody,
            ScriptedRecordRead read, ScriptedWindowUnion union)
        {
            return Recovery(offers, custody, read, union, new ScriptedOutcomePolicy());
        }

        //◆ The outcome policy is a required collaborator, so every case supplies one. A case whose claim is the
        //◆  fold's own selection passes its own, reads what it was asked, and asserts nothing about the decision.
        //◆ Every required collaborator is its own real substitute at its own honest absence, never a
        //◆  construction null: no self process identity and no clock reading, exactly as Worker/Stamp already
        //◆  answer when nothing is established, and a frame cleanup that is asked for no sweep because a
        //◆  prefix with no Evidence of its own owes none. The publication destination stays the one capability
        //◆  this recovery was genuinely not given.
        private static IRecovery Recovery(RecordCourseOffers offers, RecoveryCustody custody,
            ScriptedRecordRead read, ScriptedWindowUnion union, ScriptedOutcomePolicy outcomes)
        {
            Wired(offers, read);
            var processRead = new ScriptedProcessRead();
            processRead.ScriptNoSelf();
            var observation = new ScriptedHostObservation();
            observation.ScriptNoReading();
            return new ExecutionRecovery(Root, offers, read, outcomes, union, new ScriptedFrameCleanup(),
                new ScriptedVideo(),
                new ScriptedVideoRetirement(), new ScriptedQualifier(), new ScriptedQualificationRetirement(),
                new ScriptedCompleteness(), processRead, observation, new ScriptedWorkFiles(), custody, null,
                TimeProvider.System);
        }

        //◆ The whole settling arrangement: the assessor, the media surface and the file surface an owner would
        //◆  supply, so a case can state what this recovery finalizes and publishes rather than which arm it
        //◆  could not reach.
        private static IRecovery Recovery(RecordCourseOffers offers, RecoveryCustody custody,
            ScriptedRecordRead read, ScriptedWindowUnion union, ScriptedOutcomePolicy outcomes,
            ScriptedCompleteness completeness, ScriptedVideo video, ScriptedWorkFiles files)
        {
            return Recovery(offers, custody, read, union, outcomes, completeness, video, files,
                new ScriptedQualifier(), new ScriptedProcessRead(), new ScriptedHostObservation());
        }

        //◆ The whole media spine's own arrangement: the qualifier a still candidate is passed to, this worker's
        //◆  own process identity, and the host clock a new worker observation is stamped from.
        private static IRecovery Recovery(RecordCourseOffers offers, RecoveryCustody custody,
            ScriptedRecordRead read, ScriptedWindowUnion union, ScriptedOutcomePolicy outcomes,
            ScriptedCompleteness completeness, ScriptedVideo video, ScriptedWorkFiles files,
            ScriptedQualifier qualifier, ScriptedProcessRead processes, ScriptedHostObservation host)
        {
            Wired(offers, read);
            return new ExecutionRecovery(Root, offers, read, outcomes, union, new ScriptedFrameCleanup(), video,
                new ScriptedVideoRetirement(), qualifier, new ScriptedQualificationRetirement(), completeness,
                processes, host, files, custody, Destination, TimeProvider.System);
        }

        //◆ The retirement arrangement: the frame cleanup retirement reaches, and both dependent owners' own
        //◆  global retirements, so a case can state what a missing prerequisite does and what a healthy one
        //◆  actually sweeps.
        private static IRecovery Recovery(RecordCourseOffers offers, RecoveryCustody custody,
            ScriptedRecordRead read, ScriptedWindowUnion union, ScriptedCompleteness completeness,
            ScriptedWorkFiles files, ScriptedFrameCleanup cleanup, ScriptedVideoRetirement encoder,
            ScriptedQualificationRetirement qualifier)
        {
            Wired(offers, read);
            return new ExecutionRecovery(Root, offers, read, new ScriptedOutcomePolicy(), union, cleanup,
                new ScriptedVideo(), encoder, new ScriptedQualifier(), qualifier, completeness,
                new ScriptedProcessRead(), new ScriptedHostObservation(), files, custody, Destination,
                TimeProvider.System);
        }

        //◆ ONE world stated to both halves of every arrangement: the write half is told the terminal this
        //◆  execution's own scripted prefix already latched, because the real record judges a finalization
        //◆  against its ACCEPTED terminal — a fact it keeps independently of anything that pass supplies.
        //◇ Nothing is invented here. The value is the read half's own scripted row, so a case that latches no
        //◇ terminal declares none and its finalization is refused for the prerequisite it genuinely lacks.
        private static void Wired(RecordCourseOffers offers, ScriptedRecordRead read)
        {
            TerminalSnapshot latched = read.LatchedTerminal;
            if (latched != null) offers.ScriptAcceptedTerminal(latched.Basis);
        }

        //◆ The scopes of the publication facts a course was asked to record, in their own order.
        private static PublicationScope[] Scoped(IList<PublicationFact> publications)
        {
            var scopes = new PublicationScope[publications.Count];
            for (int at = 0; at < publications.Count; at++) scopes[at] = publications[at].Scope;
            return scopes;
        }

        private const string Destination = "C:\\published";

        private static RecordedEvidence WindowRow(long sequence, string windowId)
        {
            var window = new WindowFact(windowId, null, TriggerClass.ContinuedFailure, null,
                "profile-digest", null, null, false, null, ImmutableArray<FrameReference>.Empty,
                ImmutableArray<MissingExtent>.Empty);
            return new RecordedEvidence(sequence, EvidenceFactKind.Window, null, window, null, null, null, null,
                null, null, null);
        }

        //◆ One accepted window with its own promised frames, which is what makes a reclamation decidable: an
        //◆  input frame is only ever named by the window the completed job was built from.
        private static RecordedEvidence WindowRow(long sequence, string windowId, params string[] frameIds)
        {
            var frames = new FrameReference[frameIds.Length];
            for (int i = 0; i < frameIds.Length; i++) frames[i] = Frame(frameIds[i]);
            var window = new WindowFact(windowId, null, TriggerClass.ContinuedFailure, null, "profile-digest",
                null, null, false, null, ImmutableArray.Create(frames),
                ImmutableArray<MissingExtent>.Empty);
            return new RecordedEvidence(sequence, EvidenceFactKind.Window, null, window, null, null, null, null,
                null, null, null);
        }

        private static RecordedEvidence CaptureClosedRow(long sequence, ImmutableArray<string> windowIds)
        {
            var closed = new CaptureClosure("capture-01", 1, null, CaptureClosureReason.Ended, windowIds,
                ImmutableArray<string>.Empty, ImmutableArray<string>.Empty);
            return new RecordedEvidence(sequence, EvidenceFactKind.CaptureClosed, closed, null, null, null, null,
                null, null, null, null);
        }

        private static RecordedEvidence GapRow(long sequence, GapFact gap)
        {
            return new RecordedEvidence(sequence, EvidenceFactKind.Gap, null, null, null, null, gap, null,
                null, null, null);
        }

        //◆ One real gap row of its own named shape, independent of any encoder selection: no field this case
        //◆  does not name is read by the claim under test.
        private static GapFact Gap(string identity, EvidenceSourceKind? origin, GapKind kind, MissingExtent extent)
        {
            return new GapFact(identity, "degradation-text", origin, kind, "reason-text", null, null, extent,
                null, null);
        }

        //◆ One established point-in-time loss, From and To the SAME single observed instant in the given
        //◆  domain, matching a real producer's own point shape rather than an invented or unestablished one.
        private static MissingExtent Extent(string clockDomain, long receiptTick, string reason)
        {
            DateTimeOffset utc = new DateTimeOffset(2026, 11, 1, 13, 0, 0, TimeSpan.Zero).AddTicks(receiptTick);
            var point = new ObservationTime(clockDomain, true, receiptTick, receiptTick, Disposition.Observed,
                utc, utc, TimeShape.Point, TimeSpan.FromTicks(1));
            return new MissingExtent(point, point, reason);
        }

        private static RecordedEvidence JobRow(long sequence, string jobId)
        {
            return JobRow(sequence, Job(jobId));
        }

        private static RecordedEvidence JobRow(long sequence, VideoJob job)
        {
            return new RecordedEvidence(sequence, EvidenceFactKind.Job, null, null, null, null, null, job,
                null, null, null);
        }

        private static VideoJob Job(string jobId)
        {
            return new VideoJob(jobId, "profile-digest", "clock-domain-1", 10, 20, ImmutableArray<string>.Empty);
        }

        //◆ One job that actually names its own windows, which is what the reclamation and media arms read to
        //◆  find the frames and windows that job was built from.
        private static VideoJob Job(string jobId, params string[] windowIds)
        {
            return new VideoJob(jobId, "profile-digest", "clock-domain-1", 10, 20,
                ImmutableArray.Create(windowIds));
        }

        private static ImmutableArray<RecordedEvidence> Rows(params RecordedEvidence[] rows)
        {
            return ImmutableArray.Create(rows);
        }

        private static ImmutableArray<RecordedCommand> CommandRows(params RecordedCommand[] rows)
        {
            return ImmutableArray.Create(rows);
        }

        //◆ The arrangement of an execution whose own prefixes are ready to settle: one accepted window with two
        //◆  promised frames, the capture closure that names it, the job already standing durably for it, and a
        //◆  latched terminal in Commands so there is a real boundary to finalize on.
        //◆ Nothing here is appended by the pass, so a case states what the settling arms do rather than what
        //◆  the fold still has to rebuild.
        private static void Settling(ScriptedRecordRead read, params RecordedEvidence[] extra)
        {
            var rows = new RecordedEvidence[3 + extra.Length];
            rows[0] = WindowRow(1, "window-a", "frame-a", "frame-b");
            rows[1] = CaptureClosedRow(2, ImmutableArray.Create(new[] { "window-a" }));
            rows[2] = JobRow(3, Job("job-1", "window-a"));
            for (int i = 0; i < extra.Length; i++) rows[3 + i] = extra[i];
            read.ScriptRows(ImmutableArray.Create(rows), RecordReadStatus.End);
            read.ScriptCommandRows(CommandRows(
                CommandRow(1, Accepted("admission-1", 1, CommandStage.Completed, CommandIntent.EnterText,
                    Session("session-1", 1), ObjectiveResultKind.Failed)),
                LifecycleRow(2, "cause-1", null, Latched("term-1", "cause-1"))), RecordReadStatus.End);
        }

        //◆ The arrangement of an execution whose accepted materialization is actually FINISHED: its one job
        //◆  reached a terminal completion and both of its promised frames are already recorded absent, so
        //◆  nothing is left to encode, qualify or reclaim and its prefix may legitimately be sealed.
        //◇ A finalization case needs this rather than Settling: sealing a prefix over a job with no terminal
        //◇ observation would make that job's own completion unwritable for ever.
        private static void Finished(ScriptedRecordRead read)
        {
            read.ScriptRows(ImmutableArray.Create(new[]
            {
                WindowRow(1, "window-a", "frame-a", "frame-b"),
                CaptureClosedRow(2, ImmutableArray.Create(new[] { "window-a" })),
                JobRow(3, Job("job-1", "window-a")),
                ProgressRow(4, "job-1", "attempt-1", JobStanding.Completed),
                AbsenceRow(5, "frame-a", "job-1"),
                AbsenceRow(6, "frame-b", "job-1")
            }), RecordReadStatus.End);
            read.ScriptCommandRows(CommandRows(
                CommandRow(1, Accepted("admission-1", 1, CommandStage.Completed, CommandIntent.EnterText,
                    Session("session-1", 1), ObjectiveResultKind.Failed)),
                LifecycleRow(2, "cause-1", null, Latched("term-1", "cause-1"))), RecordReadStatus.End);
        }

        //◆ The same arrangement after a pass whose appends were all accepted and only whose answer was lost:
        //◆  the record already holds this execution's finalization and both of its publications.
        private static void Settled(ScriptedRecordRead read)
        {
            Finished(read);
            read.ScriptFinalized(new FinalizedFact("recovered-finalized-exec-01",
                new TerminalBasis(BasisKind.Lifecycle, "cause-1"), null, EvidenceCompleteness.Complete,
                ObservedEffect.Unknown, null));
            read.ScriptCommandRows(CommandRows(
                CommandRow(1, Accepted("admission-1", 1, CommandStage.Completed, CommandIntent.EnterText,
                    Session("session-1", 1), ObjectiveResultKind.Failed)),
                LifecycleRow(2, "cause-1", null, Latched("term-1", "cause-1")),
                FinalizedRow(3, "recovered-finalized-exec-01"),
                PublicationRow(4, PublicationScope.Local, PublicationStanding.Verified),
                PublicationRow(5, PublicationScope.Configured, PublicationStanding.Verified)),
                RecordReadStatus.End);
        }

        //◆ The arrangement of an execution whose original producer recorded its own cause and NO terminal, so
        //◆  a later writer's own tenure is what elects one. The causes are given in their appended order.
        private static void Unlatched(ScriptedRecordRead read, params RecordedCommand[] causes)
        {
            Settling(read);
            var rows = new RecordedCommand[1 + causes.Length];
            rows[0] = CommandRow(1, Accepted("admission-1", 1, CommandStage.Completed, CommandIntent.EnterText,
                Session("session-1", 1), ObjectiveResultKind.Failed));
            for (int i = 0; i < causes.Length; i++) rows[1 + i] = causes[i];
            read.ScriptCommandRows(ImmutableArray.Create(rows), RecordReadStatus.End);
        }

        private static ScriptedWindowUnion Union()
        {
            var union = new ScriptedWindowUnion();
            union.ScriptJobs(ImmutableArray.Create(new[] { Job("job-1", "window-a") }));
            return union;
        }

        private static ScriptedCompleteness Assessed()
        {
            var completeness = new ScriptedCompleteness();
            completeness.ScriptAssessment(ScriptedCompleteness.Established(EvidenceCompleteness.Complete));
            return completeness;
        }

        //◆ The exact binding this execution's accepted output standing names, which a resume must verify against
        //◆  rather than assume.
        private static ContentBinding PublishedBytes()
        {
            return new ContentBinding(1024, "sha-256-of-the-published-output");
        }

        private static RecordedEvidence ProgressRow(long sequence, string jobId, string attemptId,
            JobStanding standing)
        {
            var output = new QualifiedArtifact("artifact-1", jobId, null, "Mp4", VideoRules.Mp4V1RuleId,
                "video/" + jobId + ".mp4", PublishedBytes(), null,
                null);
            var progress = new JobProgress(jobId, attemptId, standing, null, null, "its own original reason",
                output, null);
            return new RecordedEvidence(sequence, EvidenceFactKind.JobProgress, null, null, null, null, null, null,
                progress, null, null);
        }

        //◆ One session-diagnostics row of this execution's own Evidence prefix, carrying that observer's own
        //◆  cumulative totals and the diagnostics it held at that reading.
        private static RecordedEvidence DiagnosticsRow(long sequence, string identity, int diagnostics)
        {
            var held = new ResultDiagnostic[diagnostics];
            for (int i = 0; i < diagnostics; i++) held[i] = null;
            var seen = new UnassignedDiagnostics(identity, Session("session-1", 1),
                ImmutableArray.Create(held), DiagnosticsCollection.Observed, diagnostics, 0, 0, true, 1, null);
            return new RecordedEvidence(sequence, EvidenceFactKind.SessionDiagnostics, null, null, null, null,
                null, null, null, null, null, seen);
        }

        //◆ One observed input absence this execution's prefix already records, so a frame it names is no longer
        //◆  eligible for reclamation and a finished execution has nothing left to reclaim.
        private static RecordedEvidence AbsenceRow(long sequence, string frameId, string jobId)
        {
            var absence = new InputAbsence(frameId, "frames/" + frameId + ".jpg", jobId, Disposition.Absent,
                "removed after its own accepted completion", null);
            return new RecordedEvidence(sequence, EvidenceFactKind.InputAbsence, null, null, null, null, null,
                null, null, null, absence);
        }

        //◆ One qualified artifact row of this execution's own Evidence prefix, under its own admitted rule and
        //◆  naming its own recorded relative path: the exact payload a publication must carry beside the pair.
        private static RecordedEvidence ArtifactRow(long sequence, string artifactId, string jobId,
            string representation, string ruleId, string relativePath)
        {
            var artifact = new QualifiedArtifact(artifactId, jobId, null, representation, ruleId, relativePath,
                PublishedBytes(), "source-digest", null);
            return new RecordedEvidence(sequence, EvidenceFactKind.QualifiedArtifact, null, null, null, null, null,
                null, null, artifact, null);
        }

        //◆ One recorded handoff of this execution's own Commands prefix, as its own LIVE owner left it: a row
        //◆  under that writer's own digest identity, naming this execution's terminal and its own host, with
        //◆  the foreground cleanup and terminal delivery only that writer could observe.
        private static RecordedCommand HandoffRow(long sequence, string identity)
        {
            var handoff = new HandoffFact(identity, new TerminalBasis(BasisKind.Lifecycle, "cause-1"),
                ObservedEffect.Observed, TerminalDeliveryStanding.Delivered, null, null, RecordFault.Missing,
                new ParticipantIdentity(4242, new DateTimeOffset(2026, 11, 1, 12, 0, 0, TimeSpan.Zero),
                    "runtime-host"),
                null);
            return new RecordedCommand(sequence, CommandFactKind.Handoff, null, null, null, null, null, handoff,
                null, null, null);
        }

        //◆ The same recorded closure carrying an exact observation, for a case about which remembered instant a
        //◆  later fold actually proves.
        private static RecordedCommand ClosureRow(long sequence, string identity, ObservationTime observed)
        {
            var closure = new RecordingClosure(identity, new TerminalBasis(BasisKind.Lifecycle, "cause-1"),
                observed);
            return new RecordedCommand(sequence, CommandFactKind.RecordingClosed, null, null, null, null, closure,
                null, null, null, null);
        }

        //◆ One recorded recording closure of this execution's own Commands prefix, as its own producer or an
        //◆  earlier recovery tenure left it.
        private static RecordedCommand ClosureRow(long sequence, string identity)
        {
            var closure = new RecordingClosure(identity, new TerminalBasis(BasisKind.Lifecycle, "cause-1"), null);
            return new RecordedCommand(sequence, CommandFactKind.RecordingClosed, null, null, null, null, closure,
                null, null, null, null);
        }

        //◆ The ONE coherent prior world a lost configured-rename reply actually leaves behind, stated across
        //◆  both halves: this recording is already CLOSED, its finalization is already accepted and bound to
        //◆  this exact evidence extent, and its LOCAL publication is already verified. Only the configured
        //◆  standing is still owed, so a pass over this world closes and finalizes nothing again.
        //◇ The finalized row carries the evidence prefix the namespace read must agree with. That is a
        //◇ projection of a row this arrangement is given, not a second record: nothing here keys, digests or
        //◇ rebuilds anything.
        private static void Staged(ScriptedRecordRead read)
        {
            ExecutionBinding binding = Binding("exec-01", "activation-01");
            read.ScriptFinalized(new FinalizedFact("recovered-finalized-exec-01",
                new TerminalBasis(BasisKind.Lifecycle, "cause-1"),
                ScriptedCourse.PrefixFor(binding, RecordStream.Evidence), EvidenceCompleteness.Degraded,
                ObservedEffect.Unknown, null));
            read.ScriptCommandRows(CommandRows(
                CommandRow(1, Accepted("admission-1", 1, CommandStage.Completed, CommandIntent.EnterText,
                    Session("session-1", 1), ObjectiveResultKind.Failed)),
                LifecycleRow(2, "cause-1", null, Latched("term-1", "cause-1")),
                ClosureRow(3, "recovered-recording-closed-exec-01"),
                FinalizedRow(4, "recovered-finalized-exec-01"),
                PublicationRow(5, PublicationScope.Local, PublicationStanding.Verified)),
                RecordReadStatus.End);
        }

        //◆ A finished execution whose accepted Evidence prefix also NAMES two retained qualified payloads: one
        //◆  video of its own job and one still. Both must reach the stage before any namespace is sealed.
        private static void Staging(ScriptedRecordRead read)
        {
            read.ScriptRows(ImmutableArray.Create(new[]
            {
                WindowRow(1, "window-a", "frame-a", "frame-b"),
                CaptureClosedRow(2, ImmutableArray.Create(new[] { "window-a" })),
                JobRow(3, Job("job-1", "window-a")),
                ProgressRow(4, "job-1", "attempt-1", JobStanding.Completed),
                ArtifactRow(5, "artifact-1", "job-1", "Mp4", VideoRules.Mp4V1RuleId,
                    "videos/job-1.mp4"),
                //◇ A still's own payload carries no job, which is why this one's JobId is none. No StillFact is
                //◇ scripted here: this arrangement is about copying payloads the prefix names, and an
                //◇ unqualified still would instead hold finalization open in its own cases.
                ArtifactRow(6, "artifact-2", null, "Jpeg", RepresentationRules.JpegV1RuleId,
                    "stills/still-1.jpg"),
                AbsenceRow(7, "frame-a", "job-1"),
                AbsenceRow(8, "frame-b", "job-1")
            }), RecordReadStatus.End);
            read.ScriptCommandRows(CommandRows(
                CommandRow(1, Accepted("admission-1", 1, CommandStage.Completed, CommandIntent.EnterText,
                    Session("session-1", 1), ObjectiveResultKind.Failed)),
                LifecycleRow(2, "cause-1", null, Latched("term-1", "cause-1"))), RecordReadStatus.End);
        }

        private static RecordedEvidence StillRow(long sequence, string stillId, string frameId)
        {
            var still = new StillFact(stillId, null, null, Frame(frameId));
            return new RecordedEvidence(sequence, EvidenceFactKind.Still, null, null, still, null, null, null,
                null, null, null);
        }

        private static RecordedCommand FinalizedRow(long sequence, string identity)
        {
            var finalized = new FinalizedFact(identity, new TerminalBasis(BasisKind.Lifecycle, "cause-1"), null,
                EvidenceCompleteness.Complete, ObservedEffect.Unknown, null);
            return new RecordedCommand(sequence, CommandFactKind.Finalized, null, null, null, null, null, null,
                finalized, null, null);
        }

        private static RecordedCommand PublicationRow(long sequence, PublicationScope scope,
            PublicationStanding standing)
        {
            var publication = new PublicationFact("recovered-published-exec-01", null, null, scope, Destination,
                standing, "its own recorded standing", null);
            return new RecordedCommand(sequence, CommandFactKind.Publication, null, null, null, null, null, null,
                null, publication, null);
        }

        private static FrameReference Frame(string frameId)
        {
            return new FrameReference(frameId, "frames/" + frameId + ".jpg",
                new ContentBinding(64, "sha-256-of-" + frameId), null, null, null, FrameRepresentation.Held,
                1);
        }

        private static string[] WindowCoverageIds(ImmutableArray<WindowCoverage> windows)
        {
            var ids = new string[windows.Length];
            for (int i = 0; i < windows.Length; i++) ids[i] = windows[i].WindowId;
            return ids;
        }

        private static string[] JobIds(ImmutableArray<VideoJob> jobs)
        {
            var ids = new string[jobs.Length];
            for (int i = 0; i < jobs.Length; i++) ids[i] = jobs[i].JobId;
            return ids;
        }

        //◆ One accepted command row of this execution's own commands prefix, declared as the kind its stage
        //◆  actually reached, so a revision of one command is read back as that same command's later state.
        private static RecordedCommand CommandRow(long sequence, CommandFact fact)
        {
            CommandFactKind kind = fact.Stage == CommandStage.Uncertain ? CommandFactKind.Uncertainty
                : fact.Result != null ? CommandFactKind.Result : CommandFactKind.Admission;
            return new RecordedCommand(sequence, kind, null, fact, null, null, null, null, null, null, null);
        }

        //◆ One recorded lifecycle row, naming a command or naming none, with the terminal latched on it where
        //◆  this execution already reached one.
        private static RecordedCommand LifecycleRow(long sequence, string identity, CommandReference named,
            TerminalSnapshot terminal)
        {
            var fact = new LifecycleFact(identity, LifecycleFactKind.Deadline, BoundaryKind.None,
                BoundaryObservationKind.None, ObservedEffect.None, TerminalDeliveryStanding.None, null, null,
                named, null, null, null, OwnClosureScope.None, null, null, 1L);
            return new RecordedCommand(sequence, CommandFactKind.Lifecycle, null, null, fact, terminal, null, null,
                null, null, null);
        }

        //◆ One accepted terminal of this execution, elected FROM the cause it names. A real terminal's basis
        //◆  names that lifecycle fact's own identity — the shared policy derives it as
        //◆  `TerminalBasis(Lifecycle, fact.Identity)` — so a terminal is never its own basis. Scripting the
        //◆  terminal's identity there would state a world no producer can record.
        private static TerminalSnapshot Latched(string identity, string cause)
        {
            return new TerminalSnapshot(identity, TerminalOutcome.Failed, 1L, 1L, null,
                new TerminalBasis(BasisKind.Lifecycle, cause));
        }

        //◆ One accepted command state of this execution, carrying its own reference, intent, session and result.
        //◇ Observation times are left unestablished: these cases claim which command the fold selects, which the
        //◇ record decides by reference, intent, session and result alone, never by a timestamp.
        private static CommandFact Accepted(string admissionId, long sequence, CommandStage stage,
            CommandIntent intent, ObservedSession session, ObjectiveResultKind? result)
        {
            CommandObservations observations = Observations(session);
            return new CommandFact(
                new CommandAdmission(Reference(admissionId, sequence), Meaning(intent),
                    EffectiveClassification.Blocking, null, 1),
                stage, null,
                result.HasValue ? new ObjectiveResult(result.Value, observations) : null,
                UncertaintyKind.None, observations, ContinuationKind.Continue, 0, 1);
        }

        //◆ One command this execution's prefix admitted and never observed again: no result and no
        //◆  observations, and the admission's own recorded start, which is what an unobserved command's
        //◆  coverage must NOT be timed from.
        private static CommandFact AdmittedOnly(string admissionId, long sequence, ObservationTime started)
        {
            return new CommandFact(
                new CommandAdmission(Reference(admissionId, sequence), Meaning(CommandIntent.EnterText),
                    EffectiveClassification.Blocking, started, 1),
                CommandStage.Admitted, null, null, UncertaintyKind.None, null, ContinuationKind.Continue, 0, 1);
        }

        private static CommandReference Reference(string admissionId, long sequence)
        {
            return new CommandReference("exec-01", admissionId, sequence);
        }

        private static ObservedSession Session(string sessionId, int occurrence)
        {
            return new ObservedSession(sessionId, occurrence);
        }

        private static ProtectedCommandMeaning Meaning(CommandIntent intent)
        {
            return new ProtectedCommandMeaning("authored-1", 14, intent, "authored line", "target", "group-A",
                "session-1", "input-digest-9", WaitIntent.NotAWait, "LoginPage", ImmutableArray<string>.Empty,
                null, TimeSpan.FromSeconds(30), "authored", null);
        }

        private static CommandObservations Observations(ObservedSession session)
        {
            return new CommandObservations(null, ImmutableArray<CommandDetail>.Empty,
                ImmutableArray<ResultDiagnostic>.Empty, DiagnosticsCollection.NotApplicable,
                ImmutableArray<ResultPoll>.Empty, session, null, false, false, null, null);
        }

        private static ImmutableArray<VideoJob> Jobs(params string[] jobIds)
        {
            var jobs = new VideoJob[jobIds.Length];
            for (int i = 0; i < jobIds.Length; i++) jobs[i] = Job(jobIds[i]);
            return ImmutableArray.Create(jobs);
        }

        private static readonly StorageRoot Root = new StorageRoot("C:\\owned-recovery-root");

        private static ExecutionBinding Binding(string executionId, string activationId)
        {
            return new ExecutionBinding(Root, executionId, activationId);
        }

        private static ReconcileRequest Request(ExecutionBinding binding)
        {
            return new ReconcileRequest(binding, Healthy());
        }

        private static string[] Executions(ImmutableArray<ExecutionBinding> bindings)
        {
            var executions = new string[bindings.Length];
            for (int i = 0; i < bindings.Length; i++) executions[i] = bindings[i].ExecutionId;
            return executions;
        }

        private static MonotonicCut Healthy()
        {
            return new MonotonicCut(TimeProvider.System.GetTimestamp(), TimeSpan.FromSeconds(30));
        }

        //◆ A zero bound is lapsed at once for any elapsed reading, so the cut has ended before the call.
        private static readonly MonotonicCut Lapsed = new MonotonicCut(0, TimeSpan.Zero);
    }
}
