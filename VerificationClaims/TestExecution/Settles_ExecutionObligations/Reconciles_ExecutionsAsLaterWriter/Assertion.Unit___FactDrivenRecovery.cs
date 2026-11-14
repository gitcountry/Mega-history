//◆ Scope: Exercises recovery decisions, course custody, handoff and job progress with scripted collaborators.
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
    //◆ Scope:
    //◆   Covers:     Exercise real recovery orchestration and course custody over scripted Record, process, media,
    //◆               assessment and file answers.
    //◆   Excludes:   Native exclusion, release, process observation, encoding, publication or file effects.
    public sealed class FactDrivenRecoveryTest
    {
        //◆ Scope:
        //◆   Covers:     Supply an accepted closure whose jobs were not yet appended. The scripted union receives
        //◆               precisely its two windows, and Recovery submits the returned JobIds.
        //◆   Excludes:   Actual pure job derivation or a real crash.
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
            Assert.Equal(1, union.Merges);
            Assert.Equal(new[] { "window-a", "window-b" }, WindowIds(union.Merged));
            Assert.Equal(new[] { "job-1" }, offers.Created[0].DefinedJobs);
        }

        //◆ Scope:        Preserve the accepted irrecoverable attempt without new encode, verification or pending
        //◆               record.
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
            Assert.Empty(video.Verifications);
            Assert.Empty(video.Encodes);
            Assert.DoesNotContain("progress:job-1/Pending", offers.Created[0].Appends);
            Assert.Empty(offers.Created[0].Progress);
        }

        //◆ BoundInference:
        //◆   From:       Scripted resource uncertainty or established irrecoverable failure.
        //◆   Warrants:   Scarcity appends no standing. Established failure is submitted for that exact job with its own
        //◆               cause.
        [Fact]
        public void ReconcileExecution_SeparatesNativeScarcityFromDefiniteCorruption()
        {
            var scarce = new RecordCourseOffers();
            var scarceRead = new ScriptedRecordRead();
            var busy = new ScriptedVideo();
            Settling(scarceRead, ProgressRow(4, "job-1", "attempt-1", JobStanding.Processing));
            IRecovery scarcity = Recovery(scarce, new RecoveryCustody(), scarceRead, Union(),
                new ScriptedOutcomePolicy(), Assessed(), busy, new ScriptedWorkFiles());
            Reached(scarcity, Request(Binding("exec-01", "activation-01")));
            Reached(scarcity, Request(Binding("exec-01", "activation-01")));
            Assert.Equal(2, busy.Verifications.Count);
            Assert.Empty(scarce.Created[0].Progress);
            Assert.Empty(scarce.Created[1].Progress);

            var corrupt = new RecordCourseOffers();
            var corruptRead = new ScriptedRecordRead();
            var definite = new ScriptedVideo();
            definite.ScriptAnswer(ScriptedVideo.Irrecoverable("the published output's own bytes are invalid"));
            Settling(corruptRead, ProgressRow(4, "job-1", "attempt-1", JobStanding.Processing));
            IRecovery corruption = Recovery(corrupt, new RecoveryCustody(), corruptRead, Union(),
                new ScriptedOutcomePolicy(), Assessed(), definite, new ScriptedWorkFiles());
            Reached(corruption, Request(Binding("exec-01", "activation-01")));
            Assert.Empty(corrupt.Created[0].Progress);
            Reached(corruption, Request(Binding("exec-01", "activation-01")));
            JobProgress written = Assert.Single(corrupt.Created[1].Progress);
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
            //◆ Scope:
            //◆   Covers:     Check one discovery of the execution's own prefix pair, one selected forward walk of each
            //◆               stream, and observed cursor closes before recovered writes.
            //◆   Excludes:   Actual multi-page Record paging.
            Assert.Equal(1, read.SourceReads - read.NamespaceReads);
            Assert.Equal(1, read.NamespaceReads);
            Assert.Equal(1, read.Opened.Count);
            Assert.Equal(1, read.OpenedCommands.Count);
            Assert.Equal(1, read.Opened[0].Closes);
            Assert.Equal(1, read.OpenedCommands[0].Closes);
        }

        //◆ Scope:        Check convergence on the accepted finalization and publication facts without replacing them or
        //◆               repeating work.
        [Fact]
        public void ReconcileExecution_RetriesExactAcceptedFactsAcrossLostReplies()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            Settled(read);
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, Union(),
                new ScriptedOutcomePolicy(), Assessed(), new ScriptedVideo(), new ScriptedWorkFiles());
            ReconcileAnswer again = recovery.ReconcileExecution(
                Request(Binding("exec-01", "activation-01")), CancellationToken.None);
            Assert.Equal(ReconcileStatus.Settled, again.Status);
            //◆ Invariant:    Pinning the whole sequence keeps this case's own guarantee that nothing of the
            //◆               exact retry was appended a second time.
            Assert.Equal(Ending(), offers.Created[0].Appends);
            Assert.Empty(offers.Created[0].Finalized);
            Assert.Empty(offers.Created[0].Publications);
            Assert.Empty(offers.Created[0].DefinedJobs);
        }

        //◆ Scope:
        //◆   Covers:     A later pass over a finalized, published record whose visible Evidence prefix is exactly
        //◆               the extent its Finalized fact sealed. It authors only its handoff, answers Settled and gives
        //◆               its course back with one close, opening no Evidence cursor and asking no completeness
        //◆               assessment.
        //◆   Excludes:   A finalized record that still owes publication, which folds Evidence to stage its payloads.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Count Evidence cursor opens and assessor requests, not only the answer.
        //◇   Because:    Deciding settlement only after the Evidence fold gives the same answer while paying both.
        [Fact]
        public void ReconcileExecution_OpensNoEvidenceCursorAndAsksNoAssessment_WhenAlreadyPublished()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            ScriptedCompleteness completeness = Assessed();
            var video = new ScriptedVideo();
            var files = new ScriptedWorkFiles();
            offers.ScriptActivationHost(new ParticipantIdentity(777, HostBirth, "runtime-host"));
            Published(read, 6);
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, Union(),
                new ScriptedOutcomePolicy(), completeness, video, files);
            ReconcileAnswer again = recovery.ReconcileExecution(
                Request(Binding("exec-01", "activation-01")), CancellationToken.None);
            Assert.True(again.Status == ReconcileStatus.Settled, again.Status + ": " + again.Reason);
            Assert.False(again.NativeCustodyOwed);
            Assert.Empty(read.Opened);
            Assert.Empty(completeness.Asked);
            Assert.Equal(1, read.SourceReads);
            Assert.Single(read.OpenedCommands);
            Assert.Equal(Handed(), offers.Created[0].Appends);
            Assert.Equal(1, offers.Created[0].Closes);
            Assert.Empty(files.Staged);
            Assert.Empty(files.Verified);
            Assert.Empty(files.Published);
            Assert.Empty(video.Encodes);
            Assert.Empty(video.Verifications);
        }

        //◆ Scope:
        //◆   Covers:     The same published record after its origin Evidence was cut back at a valid row boundary
        //◆               before CaptureClosed, beside a durable exact host loss. Its visible prefix differs from the
        //◆               sealed extent, so the pass folds what it sees and answers as the unchanged route does: it
        //◆               asks the missing capture closure once and reports the finalized Record's refusal.
        //◆   Excludes:   Naming the truncation, which the source read does not compare against the sealed extent.
        [Fact]
        public void ReconcileExecution_FoldsVisibleEvidence_WhenItDiffersFromTheSealedExtent()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            ScriptedCompleteness completeness = Assessed();
            offers.ScriptActivationHost(new ParticipantIdentity(777, HostBirth, "runtime-host"));
            //◆ Invariant:    A finalized Record refuses every new Evidence row as Closed.
            offers.ScriptCaptureClosureAnswer(new FactWriteAnswer(FactWriteStatus.Refused, RecordFault.Closed,
                null));
            Published(read, 1);
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, Union(),
                new ScriptedOutcomePolicy(), completeness, new ScriptedVideo(), new ScriptedWorkFiles());
            ReconcileAnswer again = recovery.ReconcileExecution(
                Request(Binding("exec-01", "activation-01")), CancellationToken.None);
            Assert.True(again.Status == ReconcileStatus.Refused, again.Status + ": " + again.Reason);
            Assert.False(again.NativeCustodyOwed);
            Assert.Contains("did not accept the recovered capture closure", again.Reason);
            Assert.Single(read.Opened);
            Assert.Empty(completeness.Asked);
            Assert.Equal(Handed("capture-closed:capture-closed-exec-01"), offers.Created[0].Appends);
        }

        //◆ Scope:
        //◆   Covers:     The same published record after its origin Evidence file was removed. Nothing is visible
        //◆               beside a sealed extent, so the pass takes the ordinary route and, as the unchanged route
        //◆               does, assesses what it can read and answers Settled on its Verified configured publication.
        //◆   Excludes:   Reverifying the configured namespace, which that Verified publication already answers.
        [Fact]
        public void ReconcileExecution_TakesTheOrdinaryRoute_WhenSealedEvidenceIsNoLongerVisible()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            ScriptedCompleteness completeness = Assessed();
            var files = new ScriptedWorkFiles();
            offers.ScriptActivationHost(new ParticipantIdentity(777, HostBirth, "runtime-host"));
            Published(read, 0);
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, Union(),
                new ScriptedOutcomePolicy(), completeness, new ScriptedVideo(), files);
            ReconcileAnswer again = recovery.ReconcileExecution(
                Request(Binding("exec-01", "activation-01")), CancellationToken.None);
            Assert.True(again.Status == ReconcileStatus.Settled, again.Status + ": " + again.Reason);
            Assert.False(again.NativeCustodyOwed);
            Assert.Contains("reconciled, finalized and published", again.Reason);
            Assert.Empty(read.Opened);
            Assert.Single(completeness.Asked);
            Assert.Equal(0, read.NamespaceReads);
            Assert.Empty(files.Staged);
            Assert.Equal(Handed(), offers.Created[0].Appends);
        }

        //◆ Scope:
        //◆   Covers:     A published record whose origin never held Evidence, after an exact host loss. Its
        //◆               finalization sealed that lawful absence as Degraded with capture closure unknown. Both
        //◆               extents are absent and so equal, and the pass settles with no Evidence cursor, no
        //◆               assessment and no recovered capture closure, whose unscripted call would fail the case.
        //◆   Excludes:   A sealed non-null extent without capture closure beside an exact host loss. Only a direct
        //◆               IRecordWork caller that skips Recovery's gates authors it, a Record API witness.
        [Fact]
        public void ReconcileExecution_SettlesWithoutAssessment_WhenAbsentEvidenceWasSealedIncomplete()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            ScriptedCompleteness completeness = Assessed();
            var files = new ScriptedWorkFiles();
            offers.ScriptActivationHost(new ParticipantIdentity(777, HostBirth, "runtime-host"));
            Published(read, 0, false);
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, Union(),
                new ScriptedOutcomePolicy(), completeness, new ScriptedVideo(), files);
            ReconcileAnswer again = recovery.ReconcileExecution(
                Request(Binding("exec-01", "activation-01")), CancellationToken.None);
            Assert.True(again.Status == ReconcileStatus.Settled, again.Status + ": " + again.Reason);
            Assert.False(again.NativeCustodyOwed);
            Assert.Contains("reconciled, finalized and published", again.Reason);
            Assert.Empty(read.Opened);
            Assert.Empty(completeness.Asked);
            Assert.Equal(0, read.NamespaceReads);
            Assert.Empty(files.Staged);
            Assert.Equal(Handed(), offers.Created[0].Appends);
        }

        //◆ Scope:
        //◆   Covers:     A pass concludes a published record and gives its course back. A later pass whose
        //◆               discovered host is the released one answers Settled from that fact, making, opening and
        //◆               reading nothing. Retirement then reopens the course as the Recovery writer and sweeps
        //◆               exactly the promised frames.
        //◆   Excludes:   Real frame files. The cleanup port records the promised set it is given.
        [Fact]
        public void ReconcileExecution_AnswersAConcludedExecutionFromItsRelease_UntilRetireSweepsItsPromisedFrames()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var cleanup = new ScriptedFrameCleanup();
            IRecovery recovery = Concluding(offers, new RecoveryCustody(), read, cleanup, TimeProvider.System);
            ExecutionBinding binding = Binding("exec-01", "activation-01");
            ReconcileAnswer concluded = recovery.ReconcileExecution(Request(binding, ReleasedHost),
                CancellationToken.None);
            Assert.True(concluded.Status == ReconcileStatus.Settled, concluded.Status + ": " + concluded.Reason);
            Assert.False(concluded.NativeCustodyOwed);
            Assert.Equal(1, Assert.Single(offers.Created).Closes);
            Assert.Empty(recovery.ReadRetainedBindings());
            int sourceReads = read.SourceReads;
            ReconcileAnswer released = recovery.ReconcileExecution(Request(binding, ReleasedHost),
                CancellationToken.None);
            Assert.True(released.Status == ReconcileStatus.Settled, released.Status + ": " + released.Reason);
            Assert.False(released.NativeCustodyOwed);
            Assert.Single(offers.Created);
            Assert.Equal(1, offers.Created[0].Opens);
            Assert.Equal(sourceReads, read.SourceReads);
            Assert.Single(read.OpenedCommands);
            Assert.Empty(cleanup.Swept);

            ReconcileAnswer retired = recovery.Retire(Healthy(), CancellationToken.None);
            Assert.True(retired.Status == ReconcileStatus.Settled, retired.Status + ": " + retired.Reason);
            Assert.Equal(2, offers.Created.Count);
            Assert.Equal(RecordOpenPurpose.Recovery, offers.Created[1].OpenedPurpose);
            Assert.Equal(1, offers.Created[1].Closes);
            Assert.Equal(new[] { "frame-a", "frame-b" }, Assert.Single(cleanup.Swept));
            Assert.Empty(recovery.ReadRetainedBindings());
        }

        //◆ Scope:        A later request that names no discovered host is not answered from the release. It reopens
        //◆               the course and concludes again with exactly one more close, and the release stands.
        [Fact]
        public void ReconcileExecution_ReopensAReleasedExecution_WhenTheRequestNamesNoDiscoveredHost()
        {
            var offers = new RecordCourseOffers();
            var custody = new RecoveryCustody();
            IRecovery recovery = Concluding(offers, custody, new ScriptedRecordRead(), new ScriptedFrameCleanup(),
                TimeProvider.System);
            ExecutionBinding binding = Binding("exec-01", "activation-01");
            Reached(recovery, Request(binding, ReleasedHost));
            ReconcileAnswer again = recovery.ReconcileExecution(Request(binding), CancellationToken.None);
            Assert.True(again.Status == ReconcileStatus.Settled, again.Status + ": " + again.Reason);
            Assert.False(again.NativeCustodyOwed);
            Assert.Equal(2, offers.Created.Count);
            Assert.Equal(1, offers.Created[1].Opens);
            Assert.Equal(1, offers.Created[1].Closes);
            Assert.True(custody.TryReadReleased(binding, out ParticipantIdentity host, out _));
            Assert.Same(ReleasedHost, host);
        }

        //◆ Scope:
        //◆   Covers:     A later request under another discovered host is a later execution under the same label.
        //◆               Its open under that host drops the release, and retirement sweeps only the course the later
        //◆               pass holds, once.
        //◆   Excludes:   That later execution's own completion; its source read is held Unavailable and its close
        //◆               unobserved, so its course stays retained.
        [Fact]
        public void ReconcileExecution_DropsTheRelease_WhenALaterActivationHostOpensTheSameLabel()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var custody = new RecoveryCustody();
            var cleanup = new ScriptedFrameCleanup();
            IRecovery recovery = Concluding(offers, custody, read, cleanup, TimeProvider.System);
            ExecutionBinding binding = Binding("exec-01", "activation-01");
            Reached(recovery, Request(binding, ReleasedHost));
            offers.ScriptActivationHost(LaterHost);
            offers.ScriptClose(ScriptedCourse.StillHeld(RecordFault.Busy));
            read.ScriptSources(new SourceRead(RecordReadStatus.Unavailable, RecordFault.IoFailure, null, null, null,
                null));
            ReconcileAnswer later = recovery.ReconcileExecution(Request(binding, LaterHost), CancellationToken.None);
            Assert.True(later.NativeCustodyOwed, later.Status + ": " + later.Reason);
            Assert.Equal(2, offers.Created.Count);
            Assert.Equal(1, offers.Created[1].Opens);
            Assert.Equal(1, offers.Created[1].Closes);
            Assert.Single(recovery.ReadRetainedBindings());
            Assert.False(custody.TryReadReleased(binding, out ParticipantIdentity left, out _));
            Assert.Null(left);

            Published(read, 6);
            offers.Created[1].ScriptClose(ScriptedCourse.BothClosed());
            ReconcileAnswer retired = recovery.Retire(Healthy(), CancellationToken.None);
            Assert.True(retired.Status == ReconcileStatus.Settled, retired.Status + ": " + retired.Reason);
            Assert.Equal(2, offers.Created.Count);
            Assert.Equal(2, offers.Created[1].Closes);
            Assert.Equal(new[] { "frame-a", "frame-b" }, Assert.Single(cleanup.Swept));
        }

        //◆ Scope:
        //◆   Covers:     A concluding pass whose close is not observed keeps its course, owing that close. The next
        //◆               pass observes the close and leaves the release, which then answers, and retirement sweeps
        //◆               it.
        //◆   Excludes:   A real stream left writable. The close answers are scripted.
        [Fact]
        public void ReconcileExecution_LeavesTheReleaseOnceAnUnobservedConcludingCloseIsObserved()
        {
            var offers = new RecordCourseOffers();
            var cleanup = new ScriptedFrameCleanup();
            offers.ScriptClose(ScriptedCourse.StillHeld(RecordFault.Busy));
            IRecovery recovery = Concluding(offers, new RecoveryCustody(), new ScriptedRecordRead(), cleanup,
                TimeProvider.System);
            ExecutionBinding binding = Binding("exec-01", "activation-01");
            ReconcileAnswer unobserved = recovery.ReconcileExecution(Request(binding, ReleasedHost),
                CancellationToken.None);
            Assert.True(unobserved.Status == ReconcileStatus.Settled, unobserved.Status + ": " + unobserved.Reason);
            Assert.True(unobserved.NativeCustodyOwed);
            Assert.Single(recovery.ReadRetainedBindings());

            offers.Created[0].ScriptClose(ScriptedCourse.BothClosed());
            offers.ScriptClose(ScriptedCourse.BothClosed());
            ReconcileAnswer observed = recovery.ReconcileExecution(Request(binding, ReleasedHost),
                CancellationToken.None);
            Assert.False(observed.NativeCustodyOwed, observed.Status + ": " + observed.Reason);
            Assert.Equal(2, offers.Created[0].Closes);
            Assert.Empty(recovery.ReadRetainedBindings());

            ReconcileAnswer released = recovery.ReconcileExecution(Request(binding, ReleasedHost),
                CancellationToken.None);
            Assert.True(released.Status == ReconcileStatus.Settled, released.Status + ": " + released.Reason);
            Assert.Single(offers.Created);
            Assert.Equal(1, offers.Created[0].Opens);

            Assert.Equal(ReconcileStatus.Settled, recovery.Retire(Healthy(), CancellationToken.None).Status);
            Assert.Equal(new[] { "frame-a", "frame-b" }, Assert.Single(cleanup.Swept));
        }

        //◆ Scope:
        //◆   Covers:     A concluding pass whose course still holds a media attempt gives that course back: it asks
        //◆               one close and ends the attempt with that observed close.
        //◆   Excludes:   A real route to that state. A published record owes no job, so no pass of it holds an
        //◆               attempt; the attempt is placed in custody directly, and the case guards that gate alone.
        [Fact]
        public void ReconcileExecution_GivesAConcludedCourseBack_AndEndsTheMediaAttemptItsCustodyHeld()
        {
            var read = new ScriptedRecordRead();
            var custody = new RecoveryCustody();
            IRecovery recovery = Concluding(new RecordCourseOffers(), custody, read, new ScriptedFrameCleanup(),
                TimeProvider.System);
            ExecutionBinding binding = Binding("exec-01", "activation-01");
            var course = new ScriptedCourse(ScriptedCourse.Opened(), ScriptedCourse.BothClosed());
            course.ScriptActivationHost(ReleasedHost);
            course.ScriptAcceptedTerminal(read.LatchedTerminal.Basis);
            custody.Retain(binding, course, course, course);
            Assert.True(custody.TryHoldAttempt(binding, course, "job-1", "attempt-1", "scratch-1"));
            ReconcileAnswer held = recovery.ReconcileExecution(Request(binding, ReleasedHost), CancellationToken.None);
            Assert.True(held.Status == ReconcileStatus.Settled, held.Status + ": " + held.Reason);
            Assert.False(held.NativeCustodyOwed);
            Assert.Equal(1, course.Opens);
            Assert.Equal(1, course.Closes);
            Assert.Empty(recovery.ReadRetainedBindings());
            Assert.True(custody.TryReadReleased(binding, out _, out _));
        }

        //◆ Scope:
        //◆   Covers:     A pass that finalizes and publishes the record gives its course back. The next pass over
        //◆               the now published record concludes it and gives that course back too.
        //◆   Excludes:   The real rows between the two passes. The second read is rescripted to the published
        //◆               record the first pass leaves.
        [Fact]
        public void ReconcileExecution_GivesTheSealingPassCourseBack_AndConcludesOnTheNextPass()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            offers.ScriptActivationHost(ReleasedHost);
            Staging(read);
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, Union(),
                new ScriptedOutcomePolicy(), Assessed(), new ScriptedVideo(), new ScriptedWorkFiles());
            ExecutionBinding binding = Binding("exec-01", "activation-01");
            ReconcileAnswer sealedPass = recovery.ReconcileExecution(Request(binding, ReleasedHost),
                CancellationToken.None);
            Assert.True(sealedPass.Status == ReconcileStatus.Settled, sealedPass.Status + ": " + sealedPass.Reason);
            Assert.False(sealedPass.NativeCustodyOwed);
            Assert.Equal(1, offers.Created[0].Closes);

            Published(read, 6);
            ReconcileAnswer concluded = recovery.ReconcileExecution(Request(binding, ReleasedHost),
                CancellationToken.None);
            Assert.True(concluded.Status == ReconcileStatus.Settled, concluded.Status + ": " + concluded.Reason);
            Assert.False(concluded.NativeCustodyOwed);
            Assert.Equal(2, offers.Created.Count);
            Assert.Equal(1, offers.Created[1].Closes);
        }

        //◆ Scope:
        //◆   Covers:     A released course whose retirement reopen first answers Busy stays owed with no handle
        //◆               held: Pending with CleanupOwed alone. A later retirement call reopens it, sweeps once and
        //◆               closes the reopened writer.
        //◆   Excludes:   Real elapsed time. An advanceable clock ends the cuts.
        [Fact]
        public void Retire_TriesABusyReleasedCourseAgain_AndSweepsItOnceWhenItOpens()
        {
            var clock = new AdvanceableRecoveryClock();
            var offers = new RecordCourseOffers();
            var cleanup = new ScriptedFrameCleanup();
            IRecovery recovery = Concluding(offers, new RecoveryCustody(), new ScriptedRecordRead(), cleanup, clock);
            Reached(recovery, new ReconcileRequest(Binding("exec-01", "activation-01"), ReleasedHost, Cut(clock)));
            offers.ScriptOpen(ScriptedCourse.Unopened(RecordOpenStatus.Busy, RecordFault.Busy));
            ReconcileAnswer owed = recovery.Retire(Cut(clock), CancellationToken.None);
            Assert.True(owed.Status == ReconcileStatus.Pending, owed.Status + ": " + owed.Reason);
            Assert.False(owed.NativeCustodyOwed);
            Assert.Equal(new[] { ReconcilePending.CleanupOwed }, owed.Pending);
            Assert.Empty(recovery.ReadRetainedBindings());
            Assert.Empty(cleanup.Swept);

            clock.Advance(TimeSpan.FromSeconds(5));
            offers.ScriptOpen(ScriptedCourse.Opened());
            ReconcileAnswer retired = recovery.Retire(Cut(clock), CancellationToken.None);
            Assert.True(retired.Status == ReconcileStatus.Settled, retired.Status + ": " + retired.Reason);
            Assert.Equal(3, offers.Created.Count);
            Assert.Equal(RecordOpenPurpose.Recovery, offers.Created[2].OpenedPurpose);
            Assert.Equal(1, offers.Created[2].Closes);
            Assert.Equal(new[] { "frame-a", "frame-b" }, Assert.Single(cleanup.Swept));
            Assert.Empty(recovery.ReadRetainedBindings());
        }

        //◆ Scope:
        //◆   Covers:     A released course whose reopen keeps answering Busy is tried again inside its first Busy
        //◆               call's cut and once more after that cut has ended, then withheld, although that last call
        //◆               falls inside the second Busy call's own cut: Unavailable with CleanupOwed, nothing swept, no
        //◆               handle held, and no later retirement call tries it again.
        //◆   Excludes:   Real elapsed time. An advanceable clock places the calls at 0, 6 and 11 seconds against
        //◆               10-second cuts.
        [Fact]
        public void Retire_WithholdsAReleasedCoursesSweep_WhenItStillAnswersBusyAfterItsFirstBusyCallsCut()
        {
            var clock = new AdvanceableRecoveryClock();
            var offers = new RecordCourseOffers();
            var cleanup = new ScriptedFrameCleanup();
            IRecovery recovery = Concluding(offers, new RecoveryCustody(), new ScriptedRecordRead(), cleanup, clock);
            Reached(recovery, new ReconcileRequest(Binding("exec-01", "activation-01"), ReleasedHost, Cut(clock)));
            offers.ScriptOpen(ScriptedCourse.Unopened(RecordOpenStatus.Busy, RecordFault.Busy));
            ReconcileAnswer owed = recovery.Retire(Cut(clock), CancellationToken.None);
            Assert.True(owed.Status == ReconcileStatus.Pending, owed.Status + ": " + owed.Reason);
            Assert.Equal(new[] { ReconcilePending.CleanupOwed }, owed.Pending);
            Assert.Equal(2, offers.Created.Count);

            clock.Advance(TimeSpan.FromSeconds(6));
            ReconcileAnswer inside = recovery.Retire(Cut(clock), CancellationToken.None);
            Assert.True(inside.Status == ReconcileStatus.Pending, inside.Status + ": " + inside.Reason);
            Assert.Equal(new[] { ReconcilePending.CleanupOwed }, inside.Pending);
            Assert.Equal(3, offers.Created.Count);

            clock.Advance(TimeSpan.FromSeconds(5));
            ReconcileAnswer withheld = recovery.Retire(Cut(clock), CancellationToken.None);
            Assert.True(withheld.Status == ReconcileStatus.Unavailable, withheld.Status + ": " + withheld.Reason);
            Assert.False(withheld.NativeCustodyOwed);
            Assert.Equal(new[] { ReconcilePending.CleanupOwed }, withheld.Pending);
            Assert.Equal(4, offers.Created.Count);
            Assert.Equal(1, offers.Created[3].Opens);

            ReconcileAnswer after = recovery.Retire(Cut(clock), CancellationToken.None);
            Assert.True(after.Status == ReconcileStatus.Unavailable, after.Status + ": " + after.Reason);
            Assert.Equal(4, offers.Created.Count);
            Assert.Empty(cleanup.Swept);
            Assert.Empty(recovery.ReadRetainedBindings());
        }

        //◆ Scope:
        //◆   Covers:     Two released courses and a retirement call whose cut ends while the first is reopened.
        //◆               That reopen answers Expired and the second is not reached; both stay owed with no handle
        //◆               held. The next call reopens both, sweeps both and withholds neither.
        //◆   Excludes:   Real elapsed time. The clock is advanced as the first reopen's course is made, so that open
        //◆               is scripted Expired, as the real open answers when its cut has ended before it acquires
        //◆               anything; later opens are scripted Opened. Both releases are placed in custody as a
        //◆               concluding close leaves them.
        [Fact]
        public void Retire_KeepsAnUnreachedReleasedCourseOwed_AndSweepsItOnTheNextCall()
        {
            var clock = new AdvanceableRecoveryClock();
            var offers = new RecordCourseOffers();
            var custody = new RecoveryCustody();
            var cleanup = new ScriptedFrameCleanup();
            IRecovery recovery = Concluding(offers, custody, new ScriptedRecordRead(), cleanup, clock);
            ReleasedUnder(custody, Binding("exec-01", "activation-01"));
            ReleasedUnder(custody, Binding("exec-02", "activation-01"));
            offers.ScriptOpen(ScriptedCourse.Unopened(RecordOpenStatus.Expired, RecordFault.None));
            offers.Constructing = () =>
            {
                offers.Constructing = null;
                clock.Advance(RetirementCut + TimeSpan.FromSeconds(1));
            };
            ReconcileAnswer first = recovery.Retire(Cut(clock), CancellationToken.None);
            Assert.True(first.Status == ReconcileStatus.Pending, first.Status + ": " + first.Reason);
            Assert.False(first.NativeCustodyOwed);
            Assert.Equal(new[] { ReconcilePending.CleanupOwed }, first.Pending);
            ScriptedCourse expired = Assert.Single(offers.Created);
            Assert.Equal("exec-01", expired.OpenedBinding.ExecutionId);
            Assert.Equal(1, expired.Closes);
            Assert.Empty(cleanup.Swept);

            offers.ScriptOpen(ScriptedCourse.Opened());
            ReconcileAnswer second = recovery.Retire(Cut(clock), CancellationToken.None);
            Assert.True(second.Status == ReconcileStatus.Settled, second.Status + ": " + second.Reason);
            Assert.Equal(3, offers.Created.Count);
            Assert.Equal("exec-01", offers.Created[1].OpenedBinding.ExecutionId);
            Assert.Equal("exec-02", offers.Created[2].OpenedBinding.ExecutionId);
            Assert.Equal(2, cleanup.Swept.Count);
            Assert.Empty(recovery.ReadRetainedBindings());
        }

        //◆ Scope:        A released course whose retirement reopen names another activation host is not the
        //◆               execution that was released: cleanup is withheld, nothing is swept and the reopened
        //◆               writer is closed.
        [Fact]
        public void Retire_WithholdsTheSweep_WhenTheReopenedCourseNamesAnotherActivationHost()
        {
            var offers = new RecordCourseOffers();
            var cleanup = new ScriptedFrameCleanup();
            IRecovery recovery = Concluding(offers, new RecoveryCustody(), new ScriptedRecordRead(), cleanup,
                TimeProvider.System);
            Reached(recovery, Request(Binding("exec-01", "activation-01"), ReleasedHost));
            offers.ScriptActivationHost(LaterHost);
            ReconcileAnswer withheld = recovery.Retire(Healthy(), CancellationToken.None);
            Assert.True(withheld.Status == ReconcileStatus.Unavailable, withheld.Status + ": " + withheld.Reason);
            Assert.False(withheld.NativeCustodyOwed);
            Assert.Equal(new[] { ReconcilePending.CleanupOwed }, withheld.Pending);
            Assert.Equal(1, offers.Created[1].Closes);
            Assert.Empty(cleanup.Swept);
            Assert.Empty(recovery.ReadRetainedBindings());
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Check the verified artifact request precedes completion, and withhold deletion until a later
        //◇               pass folds that accepted completion.
        //◇   Because:    A completion proposed on the current pass supplies no deletion authority. A refused deletion
        //◇               leaves eligible work owed.
        [Fact]
        public void ReconcileExecution_RecordsVerifiedArtifactBeforeObservedInputAbsence()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var video = new ScriptedVideo();
            var files = new ScriptedWorkFiles();
            video.ScriptAnswer(ScriptedVideo.Verified("C:\\data\\exec-01\\videos\\job-1-attempt-1.mp4",
                PublishedBytes()));
            Settling(read, ProgressRow(4, "job-1", "attempt-1", JobStanding.Processing));
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, Union(),
                new ScriptedOutcomePolicy(), Assessed(), video, files);
            ExecutionBinding binding = Binding("exec-01", "activation-01");
            Reached(recovery, Request(binding));
            Assert.Equal(Ending(), offers.Created[0].Appends);
            Reached(recovery, Request(binding));
            Assert.Equal(Ending("artifact:video/job-1.mp4", "progress:job-1/Completed"),
                offers.Created[1].Appends);
            Assert.Empty(files.Removed);

            var after = new RecordCourseOffers();
            var afterRead = new ScriptedRecordRead();
            var afterFiles = new ScriptedWorkFiles();
            var afterVideo = new ScriptedVideo();
            var afterQualifier = new ScriptedQualifier();
            afterVideo.ScriptAnswer(ScriptedVideo.Verified("C:\\data\\exec-01\\videos\\job-1-attempt-1.mp4",
                PublishedBytes()));
            afterQualifier.ScriptResult(ScriptedQualifier.Qualified());
            Settling(afterRead, ProgressRow(4, "job-1", "attempt-1", JobStanding.Completed),
                StillRow(5, "still-1", "frame-b"));
            IRecovery later = Recovery(after, new RecoveryCustody(), afterRead, Union(), new ScriptedOutcomePolicy(),
                Assessed(), afterVideo, afterFiles, afterQualifier, new ScriptedProcessRead(),
                new ScriptedHostObservation());
            //◆ Invariant:    The still's attempt takes the course's one slot first, so the completion's own
            //◆               verification is asked only once the still frees it, and no input is removed before
            //◆               that answer is read.
            for (int pass = 0; pass < 2; pass++) Reached(later, Request(binding));
            Assert.Empty(afterFiles.Removed);
            Assert.Single(afterVideo.Verifications);
            Reached(later, Request(binding));
            Assert.Equal(new[] { "frame-a" }, afterFiles.Removed);
            Assert.Single(afterVideo.Verifications);
            Assert.Equal(Ending("absence:frame-a"), after.Created[2].Appends);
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
            Assert.Empty(files.Removed);
            Reached(recovery, Request(Binding("exec-01", "activation-01")));

            Assert.Equal(new[] { "frame-a" }, files.Removed);
            Assert.Equal(2, offers.Created.Count);
            Assert.Equal(Ending("absence:frame-a"), offers.Created[1].Appends);
            Assert.Equal(ReconcileStatus.Settled, recovery.Retire(Healthy(), CancellationToken.None).Status);
        }


        //◆ Scope:
        //◆   Covers:     Check the exact frozen policy, folded rows and assessed completeness carried through the
        //◆               scripted assessor into closure and finalization, followed by the returned stable Commands and
        //◆               accepted Evidence pair.
        //◆   Excludes:   The real Review assessment and native file copying.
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
            CompletenessFacts asked = Assert.Single(completeness.Asked);
            Assert.Equal("policy-digest-01", asked.Policy.Digest);
            Assert.Equal(new[] { "window-a" }, WindowCoverageIds(asked.Windows));
            Assert.Equal(new[] { "job-1" }, JobIds(asked.Jobs));
            Assert.True(asked.CaptureClosed);
            Assert.Single(asked.Commands);
            FinalizedFact bound = Assert.Single(offers.Created[0].Finalized);
            Assert.Equal(EvidenceCompleteness.Degraded, bound.Completeness);
            Assert.Equal(RecordStream.Evidence, bound.Evidence.Stream);
            Assert.Equal(new[] { "recording-closed:recovered-recording-closed-exec-01",
                "handoff:recovered-handoff-exec-01",
                "finalized:recovered-finalized-exec-01",
                "publication:Local/Verified", "publication:Configured/Verified" }, offers.Created[0].Appends);
            Assert.Equal(new[] { Destination }, files.Published);
            Assert.Equal(new[] { "C:\\published\\.staging-exec-01" }, offers.Created[0].Stages);
        }

        //◆ BoundInference:
        //◆   From:       An admission-only command with no observed outcome.
        //◆   Warrants:   Recovery passes unestablished coverage as null. Its admission Start supplies no observation.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Keep the null coverage expectation aligned with ReviewRetrieval.CoverageOf.
        //◇   Because:    Both producers of this shared assessed value must agree for this exact input.
        [Fact]
        public void ReconcileExecution_StatesAnUnobservedCommandAsUnestablished_InTheCoverageItAssesses()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var completeness = new ScriptedCompleteness();
            ObservationTime started = Finding(5500000L);
            Finished(read);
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

        //◆ Scope:        Observe the accepted terminal basis on the recovered closure and the single worker observation
        //◆               shared with finalization.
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
            Assert.Equal(BasisKind.Lifecycle, closed.Terminal.Kind);
            Assert.Equal("cause-1", closed.Terminal.FactId);
            Assert.NotNull(closed.Observed);
            Assert.Same(closed.Observed, Assert.Single(offers.Created[0].Finalized).Observed);
        }

        //◆ BoundInference:
        //◆   From:       The same scripted prefix and course both establish an existing closure.
        //◆   Warrants:   Finalization can use that prerequisite without replacing the closure.
        [Fact]
        public void ReconcileExecution_AuthorsNoClosure_WhenItsRecordAlreadyHoldsOne()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            Finished(read);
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
            Assert.Single(offers.Created[0].Finalized);
            Assert.DoesNotContain("recording-closed:recovered-recording-closed-exec-01",
                offers.Created[0].Appends);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Move the clock between an unacknowledged closure append and its retry.
        //◇   Because:    Both submissions must carry the original identity, basis and observation, not a newly stamped
        //◇               fact.
        [Fact]
        public void ReconcileExecution_ResubmitsTheSameClosurePayload_WhenItsAcknowledgementWasLost()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var host = new ScriptedHostObservation();
            host.ScriptAdvancing();
            offers.ScriptClosureAnswers(ScriptedCourse.Unacknowledged(), ScriptedCourse.Accepted());
            Finished(read);
            var custody = new RecoveryCustody();
            IRecovery recovery = Recovery(offers, custody, read, Union(), new ScriptedOutcomePolicy(),
                Assessed(), new ScriptedVideo(), new ScriptedWorkFiles(), new ScriptedQualifier(),
                new ScriptedProcessRead(), host);
            ExecutionBinding binding = Binding("exec-01", "activation-01");
            Assert.NotEqual(ReconcileStatus.Settled,
                recovery.ReconcileExecution(Request(binding), CancellationToken.None).Status);
            Assert.Single(offers.Created[0].Closures);
            Assert.Empty(offers.Created[0].Finalized);

            Assert.Equal(ReconcileStatus.Settled,
                recovery.ReconcileExecution(Request(binding), CancellationToken.None).Status);
            Assert.Equal(2, offers.Created[0].Closures.Count);
            RecordingClosure first = offers.Created[0].Closures[0];
            RecordingClosure again = offers.Created[0].Closures[1];
            Assert.Equal(first.Identity, again.Identity);
            Assert.Equal(first.Terminal.FactId, again.Terminal.FactId);
            Assert.Same(first.Observed, again.Observed);
            Assert.Equal(2, host.Reads);
            Assert.Single(offers.Created[0].Finalized);
        }

        //◆ Scope:        Check staging asks for every qualified retained payload named by the accepted pair before the
        //◆               configured seal.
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
            Assert.Equal(new[] { "videos/job-1.mp4", "stills/still-1.jpg" }, files.Staged);
            Assert.Equal(new[] { "recording-closed:recovered-recording-closed-exec-01",
                "handoff:recovered-handoff-exec-01",
                "finalized:recovered-finalized-exec-01",
                "publication:Local/Verified", "publication:Configured/Verified" }, offers.Created[0].Appends);
            Assert.Equal(new[] { Destination }, files.Published);
        }

        //◆ BoundInference:
        //◆   From:       A scripted retained-payload copy cannot establish verification.
        //◆   Warrants:   Local publication remains Failed, no publication fact is requested, and the configured
        //◆               namespace remains unsealed.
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
                Assert.Equal(new[] { "videos/job-1.mp4", "stills/still-1.jpg" }, files.Staged);
                Assert.Equal(new[] { "recording-closed:recovered-recording-closed-exec-01",
                    "handoff:recovered-handoff-exec-01",
                    "finalized:recovered-finalized-exec-01" }, offers.Created[0].Appends);
                Assert.Empty(offers.Created[0].Publications);
                Assert.Empty(files.Published);
                Assert.Equal(new[] { "C:\\published\\.staging-exec-01" }, files.RemovedStages);
            }
        }

        //◆ Scope:
        //◆   Covers:     Recover from a scripted lost configured-rename reply by verifying the exact finalized pair and
        //◆               its payloads read-only. Only configured standing is newly recorded.
        //◆   Excludes:   Actual rename or file verification.
        [Fact]
        public void ReconcileExecution_ConvergesOnItsOwnConfiguredNamespace_WhenTheRenameReplyWasLost()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var files = new ScriptedWorkFiles();
            Staging(read);
            Staged(read);
            read.ScriptPublishedNamespace(read.PublishedPair(Binding("exec-01", "activation-01")));
            files.ScriptPublishedPayloads(Disposition.Observed);
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, Union(),
                new ScriptedOutcomePolicy(), Assessed(), new ScriptedVideo(), files);
            Assert.Equal(ReconcileStatus.Settled, recovery.ReconcileExecution(
                Request(Binding("exec-01", "activation-01")), CancellationToken.None).Status);
            Assert.Empty(files.Published);
            Assert.True(read.NamespaceReads > 0, "the namespace must be established by its own public read");
            Assert.Equal(new[] { "videos/job-1.mp4", "stills/still-1.jpg" }, files.Verified);
            Assert.Empty(files.Staged);
            Assert.Equal(Handed("publication:Configured/Verified"), offers.Created[0].Appends);
            Assert.Single(files.RemovedStages);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Return AlreadyPresent with a namespace that differs from this execution's finished work.
        //◇   Because:    Recovery must neither bless it nor repair it by copying, replacing or removing it.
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
                files.ScriptNamespace(OutputPublicationStanding.AlreadyPresent);
                IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, Union(),
                    new ScriptedOutcomePolicy(), Assessed(), new ScriptedVideo(), files);
                ReconcileAnswer answer = recovery.ReconcileExecution(
                    Request(Binding("exec-01", "activation-01")), CancellationToken.None);
                Assert.True(answer.Status == ReconcileStatus.Pending,
                    unusable + " answered " + answer.Status + ": " + answer.Reason);
                Assert.Empty(offers.Created[0].Publications);
                Assert.DoesNotContain("publication:Configured/Verified", offers.Created[0].Appends);
                Assert.Empty(files.Staged);
                Assert.Empty(files.RemovedStages);
            }
        }

        //◆ Scope:        Check the partial stage is released after a failed copy, and a later pass starts an empty
        //◆               stage without another encode.
        [Fact]
        public void ReconcileExecution_ReleasesItsOwnPartialStage_SoTheNextPassCanCopyAndSettle()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var files = new ScriptedWorkFiles();
            var video = new ScriptedVideo();
            Staging(read);
            files.ScriptStagedPayloads(OutputPublicationStanding.Published, OutputPublicationStanding.Refused);
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, Union(),
                new ScriptedOutcomePolicy(), Assessed(), video, files);
            ExecutionBinding binding = Binding("exec-01", "activation-01");
            ReconcileAnswer owed = recovery.ReconcileExecution(Request(binding), CancellationToken.None);
            Assert.Equal(ReconcileStatus.Pending, owed.Status);
            Assert.Single(files.RemovedStages);
            Assert.Contains("released", owed.Reason);
            Assert.Empty(files.Published);
            Assert.Empty(offers.Created[0].Publications);

            files.ScriptStagedPayloads(OutputPublicationStanding.Published);
            Assert.Equal(ReconcileStatus.Settled,
                recovery.ReconcileExecution(Request(binding), CancellationToken.None).Status);
            Assert.Empty(video.Encodes);
            Assert.Equal(new[] { Destination }, files.Published);
            Assert.Equal(new[] { PublicationScope.Local, PublicationScope.Configured },
                Scoped(offers.Created[1].Publications));
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Pair a durable local Verified fact with a missing transient stage and no configured namespace.
        //◇   Because:    Past local verification does not witness that the stage still exists. A bounded rebuild stages
        //◇               the exact retained payloads without another local fact or encode.
        [Fact]
        public void ReconcileExecution_RebuildsItsOwnStage_WhenAPastLocalFactOutlivedIt()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var files = new ScriptedWorkFiles();
            var video = new ScriptedVideo();
            Staging(read);
            Staged(read);
            files.ScriptNamespaces(OutputPublicationStanding.Refused, OutputPublicationStanding.Published);
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, Union(),
                new ScriptedOutcomePolicy(), Assessed(), video, files);
            Assert.Equal(ReconcileStatus.Settled, recovery.ReconcileExecution(
                Request(Binding("exec-01", "activation-01")), CancellationToken.None).Status);
            Assert.Equal(new[] { "videos/job-1.mp4", "stills/still-1.jpg" }, files.Staged);
            Assert.Empty(video.Encodes);
            Assert.Equal(2, files.Published.Count);
            Assert.Equal(Handed("publication:Configured/Verified"), offers.Created[0].Appends);
            //◆ Invariant:    The rebuild in this case is one bounded step; the origin prefix pair is folded once, not
            //◆               on every configured probe.
            Assert.True(read.NamespaceReads <= 3,
                "a rebuild must stay a small bounded cost, not an unbounded retry loop: "
                    + read.NamespaceReads + " namespace reads");
            Assert.Equal(1, read.SourceReads - read.NamespaceReads);
        }

        //◆ BoundInference:
        //◆   From:       The accepted retained payload membership is explicitly empty.
        //◆   Warrants:   Only the exact pair must stand. The case expects no staging or observation of payloads.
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
            Assert.Empty(files.Verified);
            Assert.Empty(files.Staged);
            Assert.Empty(files.Published);
            Assert.Equal(Handed("publication:Configured/Verified"), offers.Created[0].Appends);
        }

        [Fact]
        public void ReadRetainedBindings_ListsOnlyActualUnclosedNativeCourses()
        {
            var offers = new RecordCourseOffers();
            var custody = new RecoveryCustody();
            IRecovery recovery = Recovery(offers, custody);
            Assert.Empty(recovery.ReadRetainedBindings());
            offers.ScriptClose(ScriptedCourse.StillHeld(RecordFault.Busy));
            Reached(recovery, Request(Binding("exec-01", "activation-01")));
            Reached(recovery, Request(Binding("exec-02", "activation-01")));
            //◆ BoundInference:
            //◆   From:       An exact course retry.
            //◆   Warrants:   The one taken course is reused. Its custody clears only on confirmed close.
            Reached(recovery, Request(Binding("exec-01", "activation-01")));
            Assert.Equal(new[] { "exec-01", "exec-02" }, Executions(recovery.ReadRetainedBindings()));
            Assert.Equal(2, offers.Created.Count);
            foreach (ScriptedCourse course in offers.Created) course.ScriptClose(ScriptedCourse.BothClosed());
            Assert.Equal(ReconcileStatus.Settled, recovery.Retire(Healthy(), CancellationToken.None).Status);
            Assert.Empty(recovery.ReadRetainedBindings());
        }

        [Fact]
        public void Retire_DisclosesEveryUnclosedCourseWithoutClearingTimedOutNativeCustody()
        {
            var offers = new RecordCourseOffers();
            var custody = new RecoveryCustody();
            IRecovery recovery = Recovery(offers, custody);
            offers.ScriptClose(ScriptedCourse.StillHeld(RecordFault.Busy));
            Reached(recovery, Request(Binding("exec-01", "activation-01")));
            Reached(recovery, Request(Binding("exec-02", "activation-01")));
            ScriptedCourse held = offers.Created[0];
            ScriptedCourse healthy = offers.Created[1];
            healthy.ScriptClose(ScriptedCourse.BothClosed());
            ReconcileAnswer disclosed = recovery.Retire(Healthy(), CancellationToken.None);
            Assert.Equal(ReconcileStatus.Pending, disclosed.Status);
            Assert.True(disclosed.NativeCustodyOwed);
            Assert.Equal(new[] { ReconcilePending.NativeCustodyOwed }, disclosed.Pending);
            //◆ BoundInference:
            //◆   From:       An independent healthy close beside a held one.
            //◆   Warrants:   Only the held course stays in custody. A later exact both-closed observation clears it.
            Assert.Equal(2, healthy.Closes);
            Assert.Equal(new[] { "exec-01" }, Executions(recovery.ReadRetainedBindings()));
            Assert.Equal(ReconcileStatus.Pending, recovery.Retire(Lapsed, CancellationToken.None).Status);
            using (var withdrawn = new CancellationTokenSource())
            {
                withdrawn.Cancel();
                Assert.Equal(ReconcileStatus.Pending, recovery.Retire(Healthy(), withdrawn.Token).Status);
            }
            Assert.Equal(new[] { "exec-01" }, Executions(recovery.ReadRetainedBindings()));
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
            //◆ BoundInference:
            //◆   From:       Two courses, the first of them already closed.
            //◆   Warrants:   This pass reached its releasable branch and gave its own course back, and the
            //◆               media attempt it still holds crossed to a replacement constructed unopened.
            //◆               The course retirement must close is that replacement, not the one taken here.
            Assert.Equal(2, offers.Created.Count);
            Assert.Equal(1, offers.Created[0].Closes);
            ScriptedCourse course = offers.Created[1];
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

        //◆ Scope:
        //◆   Covers:     Drive a course with no accepted Evidence through a scripted unestablished completeness
        //◆               result. The pass gives that course back with one close, so Pending discloses no native
        //◆               custody and Retire closes nothing more.
        //◆   Excludes:   Actual completeness assessment or native handle close.
        [Fact]
        public void ReconcileExecution_TakesAndOpensItsCourse_ThenNamesTheArmItCannotReach()
        {
            var offers = new RecordCourseOffers();
            var custody = new RecoveryCustody();
            IRecovery recovery = Recovery(offers, custody);
            ExecutionBinding binding = Binding("exec-01", "activation-01");
            ReconcileAnswer owed = recovery.ReconcileExecution(Request(binding), CancellationToken.None);
            Assert.Equal(ReconcileStatus.Pending, owed.Status);
            Assert.False(owed.NativeCustodyOwed);
            Assert.DoesNotContain(ReconcilePending.NativeCustodyOwed, owed.Pending);
            Assert.Contains("evidence completeness is not established", owed.Reason);
            ScriptedCourse course = Assert.Single(offers.Created);
            Assert.Equal(1, course.Opens);
            Assert.Equal(RecordOpenPurpose.Recovery, course.OpenedPurpose);
            Assert.Same(binding, course.OpenedBinding);
            Assert.Equal(1, course.Closes);
            Assert.Empty(recovery.ReadRetainedBindings());
            Assert.Equal(ReconcileStatus.Settled, recovery.Retire(Healthy(), CancellationToken.None).Status);
            Assert.Equal(1, course.Closes);
        }

        [Fact]
        public void ReconcileExecution_ReportsTheCoursesOwnOpenStanding_AndGivesTheUnopenedCourseBack()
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
                Assert.False(answer.NativeCustodyOwed, "open " + refusals[i] + " claimed custody it gave back");
                Assert.Equal(1, Assert.Single(offers.Created).Closes);
                Assert.Empty(recovery.ReadRetainedBindings());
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
                recovery.ReconcileExecution(new ReconcileRequest(null, null, Healthy()), CancellationToken.None),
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
            Assert.Equal(ReconcileStatus.Expired, recovery.ReconcileExecution(
                new ReconcileRequest(Binding("exec-01", "activation-01"), null, Lapsed),
                CancellationToken.None).Status);
            using (var withdrawn = new CancellationTokenSource())
            {
                withdrawn.Cancel();
                Assert.Equal(ReconcileStatus.Cancelled, recovery.ReconcileExecution(
                    Request(Binding("exec-01", "activation-01")), withdrawn.Token).Status);
            }
            Assert.Empty(offers.Created);
            Assert.Empty(recovery.ReadRetainedBindings());
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Take an independent execution while another scripted Open stays entered.
        //◇   Because:    A worker-wide gate or replacement of the first course would block the independent result or
        //◇               lose its retained binding.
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
            Assert.False(inner.NativeCustodyOwed);
            Assert.Equal(1, Assert.Single(offers.Created).Opens);
            Assert.Empty(recovery.ReadRetainedBindings());
        }

        [Fact]
        public void ReconcileExecution_ReusesTheCanonicalCourse_AndRefusesAForeignActivationOfTheSameExecution()
        {
            var offers = new RecordCourseOffers();
            var custody = new RecoveryCustody();
            IRecovery recovery = Recovery(offers, custody);
            offers.ScriptOpen(ScriptedCourse.Unopened(RecordOpenStatus.Busy, RecordFault.Busy));
            offers.ScriptClose(ScriptedCourse.StillHeld(RecordFault.Busy));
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
            //◆ BoundInference:
            //◆   From:       A foreign activation requests an existing execution's course.
            //◆   Warrants:   Its newly constructed offer is neither retained nor opened.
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
            //◆ Scope:        Observe the exact closed window membership sent to the scripted union and the cursor close
            //◆               before append.
            Assert.Equal(1, union.Merges);
            Assert.Equal(new[] { "window-a", "window-b" }, WindowIds(union.Merged));
            Assert.Equal(new[] { "job-1", "job-2" }, course.DefinedJobs);
            ScriptedEvidenceCursor cursor = Assert.Single(read.Opened);
            Assert.Equal(1, cursor.Closes);
            Assert.Equal(1, course.Closes);
            Assert.Empty(recovery.ReadRetainedBindings());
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
            //◆ BoundInference:
            //◆   From:       Existing from the scripted exact append.
            //◆   Warrants:   Recovery accepts the idempotent repeat.
            offers.ScriptWrite(new FactWriteAnswer(FactWriteStatus.Existing, RecordFault.None, null));
            Reached(recovery, Request(binding));
            Assert.Equal(new[] { "job-2" }, offers.Created[0].DefinedJobs);
            Assert.Equal(new[] { "job-2" }, offers.Created[1].DefinedJobs);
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
                //◆ BoundInference:
                //◆   From:       A genuinely empty closed membership or an unestablished union.
                //◆   Warrants:   Empty can establish an empty job set. Unestablished cannot be substituted for it.
                if (arrangement == 0) union.ScriptJobs(Jobs());
                else if (arrangement == 3) union.ScriptJobs(default(ImmutableArray<VideoJob>));
                else union.ScriptJobs(Jobs("job-1"));
                IRecovery recovery = Recovery(offers, custody, read, union);
                Reached(recovery, Request(binding));
                Assert.True(offers.Created[0].DefinedJobs.Count == 0,
                    "arrangement " + arrangement + " appended " + offers.Created[0].DefinedJobs.Count + " job(s)");
            }
        }

        //◆ Scope:        A non-End Evidence read yields no job append and closes its cursor; an incomplete fold cannot
        //◆               certify cleanup membership.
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
            offers.ScriptClose(ScriptedCourse.StillHeld(RecordFault.Busy));
            ReconcileAnswer answer = recovery.ReconcileExecution(Request(binding), CancellationToken.None);
            Assert.Equal(ReconcileStatus.Unavailable, answer.Status);
            Assert.True(answer.NativeCustodyOwed);
            Assert.Equal(0, union.Merges);
            Assert.Equal(0, offers.Created[0].DefinedJobs.Count);
            Assert.Equal(1, Assert.Single(read.Opened).Closes);
            offers.Created[0].ScriptClose(ScriptedCourse.BothClosed());
            ReconcileAnswer retirement = recovery.Retire(Healthy(), CancellationToken.None);
            Assert.Equal(ReconcileStatus.Unavailable, retirement.Status);
            Assert.False(retirement.NativeCustodyOwed);
            Assert.Equal(new[] { ReconcilePending.CleanupOwed }, retirement.Pending);
        }

        //◆ Scope:
        //◆   Covers:     Exercise retained cursor custody across a scripted Owed close, competing refusal, independent
        //◆               progress and the exact later Retired close.
        //◆   Excludes:   An OS close stall or physical cursor release.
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
            CursorBlocked(recovery.ReconcileExecution(Request(binding), CancellationToken.None));
            Assert.Equal(1, read.Opened.Count);
            read.ScriptClose(ScriptedEvidenceCursor.Retired());
            ExecutionBinding other = Binding("exec-02", "activation-01");
            Reached(recovery, Request(other));
            Assert.Equal(new[] { "job-1" }, offers.Created[1].DefinedJobs);
            Assert.Equal(1, offers.Created[1].Closes);
            Assert.Equal(new[] { "exec-01" }, Executions(recovery.ReadRetainedBindings()));
            ReconcileAnswer disclosed = recovery.Retire(Healthy(), CancellationToken.None);
            Assert.Equal(ReconcileStatus.Pending, disclosed.Status);
            Assert.True(disclosed.NativeCustodyOwed);
            Assert.Equal(new[] { "exec-01" }, Executions(recovery.ReadRetainedBindings()));
            cursor.NextClose = ScriptedEvidenceCursor.Retired();
            Assert.Equal(ReconcileStatus.Settled, recovery.Retire(Healthy(), CancellationToken.None).Status);
            Assert.Empty(recovery.ReadRetainedBindings());
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Script a valid Evidence prefix but return no cursor from Open.
        //◇   Because:    This reaches cursor admission. The healthy retry checks that the refusal left no stale
        //◇               reservation.
        [Fact]
        public void ReconcileExecution_LeavesNoReservation_WhenTheEvidenceOpenHandsBackNoCursor()
        {
            var offers = new RecordCourseOffers();
            var custody = new RecoveryCustody();
            var read = new ScriptedRecordRead();
            var union = new ScriptedWindowUnion();
            ExecutionBinding binding = Binding("exec-01", "activation-01");
            read.ScriptRows(Rows(WindowRow(1, "window-a"),
                CaptureClosedRow(2, ImmutableArray.Create(new[] { "window-a" }))), RecordReadStatus.End);
            read.ScriptOpen(RecordReadStatus.Unavailable, true);
            union.ScriptJobs(Jobs("job-1"));
            IRecovery recovery = Recovery(offers, custody, read, union);
            ReconcileAnswer answer = recovery.ReconcileExecution(Request(binding), CancellationToken.None);
            Assert.Equal(ReconcileStatus.Unavailable, answer.Status);
            Assert.False(answer.NativeCustodyOwed);
            Assert.Empty(read.Opened);
            Assert.Equal(0, offers.Created[0].DefinedJobs.Count);
            read.ScriptOpen(RecordReadStatus.Read, false);
            Reached(recovery, Request(binding));
            Assert.Equal(new[] { "job-1" }, offers.Created[1].DefinedJobs);
            Assert.Equal(ReconcileStatus.Settled, recovery.Retire(Healthy(), CancellationToken.None).Status);
        }

        //◆ Scope:        Observe shutdown refusal before course Open and source or cursor reads, after baselining
        //◆               retirement's own cleanup read.
        [Fact]
        public void ReconcileExecution_StartsNoNativeWork_OnceRetirementClosedAdmission()
        {
            var offers = new RecordCourseOffers();
            var custody = new RecoveryCustody();
            var read = new ScriptedRecordRead();
            var union = new ScriptedWindowUnion();
            ExecutionBinding binding = Binding("exec-01", "activation-01");
            offers.ScriptClose(ScriptedCourse.StillHeld(RecordFault.Busy));
            union.ScriptJobs(Jobs("job-1"));
            IRecovery recovery = Recovery(offers, custody, read, union);
            Reached(recovery, Request(binding));
            ScriptedCourse course = Assert.Single(offers.Created);
            int opensBefore = course.Opens;
            Assert.Equal(ReconcileStatus.Pending, recovery.Retire(Healthy(), CancellationToken.None).Status);
            int sourceReadsBefore = read.SourceReads;
            Assert.Equal(new[] { "exec-01" }, Executions(recovery.ReadRetainedBindings()));
            read.ScriptRows(Rows(WindowRow(1, "window-a"),
                CaptureClosedRow(2, ImmutableArray.Create(new[] { "window-a" }))), RecordReadStatus.End);
            ReconcileAnswer afterShutdown = recovery.ReconcileExecution(Request(binding), CancellationToken.None);
            Assert.Equal(ReconcileStatus.Busy, afterShutdown.Status);
            Assert.Equal(opensBefore, course.Opens);
            Assert.Equal(sourceReadsBefore, read.SourceReads);
            Assert.Empty(read.Opened);
            Assert.Equal(0, course.DefinedJobs.Count);
        }

        //◆ Scope:        Check each pass opens its own course once and gives it back, with a fresh source pair on each
        //◆               pass.
        [Fact]
        public void ReconcileExecution_OpensItsCourseOnEachPass_AndFoldsAfreshAfterEachGiveBack()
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
            Assert.Equal(3, offers.Created.Count);
            Assert.All(offers.Created, course =>
            {
                Assert.Equal(1, course.Opens);
                Assert.Equal(1, course.Closes);
            });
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
            //◆ BoundInference:
            //◆   From:       Lazy Evidence absence, a damaged pair, or a pair for another execution.
            //◆   Warrants:   Lazy absence forms no jobs. The other outcomes are surfaced or refused rather than folded
            //◆               as trusted evidence.
            Reached(recovery, Request(binding));
            Assert.Equal(1, read.SourceReads);
            Assert.Empty(read.Opened);
            Assert.Equal(0, union.Merges);
            Assert.Equal(0, offers.Created[0].DefinedJobs.Count);
            ReaderCloseAnswer retired = ScriptedEvidenceCursor.Retired();
            read.ScriptSources(new SourceRead(RecordReadStatus.Incomplete, RecordFault.IncompleteTail, null, null,
                null, null, retired));
            ReconcileAnswer damaged = recovery.ReconcileExecution(Request(binding), CancellationToken.None);
            Assert.Equal(ReconcileStatus.Unavailable, damaged.Status);
            Assert.False(damaged.NativeCustodyOwed);
            Assert.Equal(0, offers.Created[1].DefinedJobs.Count);
            read.ScriptSources(new SourceRead(RecordReadStatus.Read, RecordFault.Missing,
                ScriptedCourse.PrefixFor(Binding("exec-99", "activation-01"), RecordStream.Commands), null,
                null, null));
            Assert.Equal(ReconcileStatus.Refused,
                recovery.ReconcileExecution(Request(binding), CancellationToken.None).Status);
            Assert.Equal(0, offers.Created[2].DefinedJobs.Count);
            Assert.Equal(ReconcileStatus.Settled, recovery.Retire(Healthy(), CancellationToken.None).Status);
        }

        [Fact]
        public void ReconcileExecution_AcquiresTornEvidenceOnceAfterTheProbeCloses_AndRereadsOnALaterPass()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var union = new ScriptedWindowUnion();
            ExecutionBinding binding = Binding("exec-01", "activation-01");
            RecordPrefix commands = ScriptedCourse.PrefixFor(binding, RecordStream.Commands);
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, union);
            ReconcileRequest request = Request(binding);

            read.ScriptSources(new SourceRead(RecordReadStatus.Incomplete, RecordFault.IncompleteTail,
                commands, null, null, null, ScriptedEvidenceCursor.Unreturned(RecordFault.Busy)));
            Assert.Equal(ReconcileStatus.Unavailable, recovery.ReconcileExecution(request, CancellationToken.None)
                .Status);
            ScriptedCourse course = Assert.Single(offers.Created);

            ReaderCloseAnswer retired = ScriptedEvidenceCursor.Retired();
            RecordPrefix foreign = ScriptedCourse.PrefixFor(Binding("exec-99", "activation-01"),
                RecordStream.Commands);
            read.ScriptSources(new SourceRead(RecordReadStatus.Incomplete, RecordFault.IncompleteTail,
                foreign, null, null, null, retired));
            Assert.Equal(ReconcileStatus.Unavailable, recovery.ReconcileExecution(request, CancellationToken.None)
                .Status);
            Assert.Equal(0, course.EvidenceAcquisitions);
            Assert.Equal(0, offers.Created[1].EvidenceAcquisitions);
            Assert.Equal(1, course.Closes);

            offers.ScriptEvidenceAcquisition();
            read.ScriptSources(new SourceRead(RecordReadStatus.Incomplete, RecordFault.IncompleteTail,
                commands, null, null, null, retired));
            int readsBeforeRepair = read.SourceReads;
            ReconcileAnswer repaired = recovery.ReconcileExecution(request, CancellationToken.None);
            ScriptedCourse acquiring = offers.Created[2];
            Assert.Equal(ReconcileStatus.Pending, repaired.Status);
            Assert.False(repaired.NativeCustodyOwed);
            Assert.Equal(readsBeforeRepair + 1, read.SourceReads);
            Assert.Equal(1, acquiring.EvidenceAcquisitions);
            Assert.Empty(read.Opened);
            Assert.Empty(acquiring.Appends);
            Assert.Equal(0, union.Merges);

            read.ScriptSources(null);
            read.ScriptRows(Rows(WindowRow(1, "window-a"),
                CaptureClosedRow(2, ImmutableArray.Create("window-a"))), RecordReadStatus.End);
            union.ScriptJobs(Jobs("job-1"));
            Reached(recovery, request);
            Assert.Equal(readsBeforeRepair + 2, read.SourceReads);
            Assert.Equal(1, acquiring.EvidenceAcquisitions);
            Assert.Equal(0, offers.Created[3].EvidenceAcquisitions);
            Assert.Single(read.Opened);
            Assert.Equal(new[] { "job-1" }, offers.Created[3].DefinedJobs);
            Assert.Equal(ReconcileStatus.Settled, recovery.Retire(Healthy(), CancellationToken.None).Status);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Try another pass while the exact prior cursor still owes its close.
        //◇   Because:    A guard that checked only the pass flag could admit a second cursor after the pass returned.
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
            CursorBlocked(recovery.ReconcileExecution(Request(binding), CancellationToken.None));
            Assert.Equal(1, read.Opened.Count);
            Assert.Equal(sourceReadsAfterFirst, read.SourceReads);
            Assert.Equal(1, owed.Closes);
            Assert.Equal(new[] { "exec-01" }, Executions(recovery.ReadRetainedBindings()));
            owed.NextClose = ScriptedEvidenceCursor.Retired();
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
            Assert.Equal(0, offers.Created[0].Opens);
            Assert.Equal(0, read.SourceReads);
            Assert.Empty(read.Opened);
            Assert.Equal(ReconcileStatus.Settled, recovery.Retire(Healthy(), CancellationToken.None).Status);
        }

        //◆ BoundInference:
        //◆   From:       An accepted terminal already present in this prefix.
        //◆   Warrants:   The fold proposes no replacement. Its Commands cursor still closes within the pass.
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
            Assert.Equal(1, Assert.Single(read.OpenedCommands).Closes);
            Assert.Equal(ReconcileStatus.Settled, recovery.Retire(Healthy(), CancellationToken.None).Status);
        }

        //◆ Scope:        A cause naming a command supplies that command's exact latest accepted revision to the outcome
        //◆               policy.
        [Fact]
        public void ReconcileExecution_SelectsTheExactCommandItsCauseNamesWithThatCommandsOwnSessionEnd()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var outcomes = new ScriptedOutcomePolicy();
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
            Assert.Null(facts.AcceptedTerminal);
            Assert.Equal("cause-1", Assert.Single(outcomes.PendingCauses).Identity);
            Assert.Equal("recovered-ownership-ended-exec-01-cause-1",
                Assert.Single(offers.Created[0].RecoveredCauses));
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Keep the unbound cause in both prefixes. Add a separate cause with an accepted command
        //◇               to the control.
        //◇   Because:    The first pass gives its course back without proposing an ending. The control elects the
        //◇               eligible cause and appends its ending, so an unbound cause cannot swallow eligible work.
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
            Assert.Equal(new[] { ReconcilePending.FinalizationOwed }, answer.Pending);
            Assert.False(answer.NativeCustodyOwed);
            Assert.Empty(outcomes.Proposed);
            Assert.Empty(offers.Created[0].RecoveredCauses);
            Assert.Empty(Proposals(offers.Created[0]));
            Assert.Empty(Ended(offers.Created[0]));
            Assert.Empty(offers.Created[0].Appends);
            Assert.Empty(recovery.ReadRetainedBindings());
            Assert.Equal(ReconcileStatus.Settled, recovery.Retire(Healthy(), CancellationToken.None).Status);
            Assert.Equal(1, offers.Created[0].Closes);
            Assert.Empty(recovery.ReadRetainedBindings());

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
            Assert.Equal(ReconcileStatus.Pending, progressed.Status);
            Assert.Contains("cause-2", Only(mixed.Created[0], LifecycleFactKind.LiveOwnershipEnded).Identity);
        }

        //◆ BoundInference:
        //◆   From:       There is no recorded cause in the selected fold.
        //◆   Warrants:   The frontier is the final admitted command's latest accepted revision.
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

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Interleave revisions of two commands.
        //◇   Because:    Each policy step must see its own command's previous state. The frontier follows command
        //◇               sequence rather than row order.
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
            Assert.Null(outcomes.FoldedPrevious[0]);
            Assert.Null(outcomes.FoldedPrevious[1]);
            Assert.Equal("admission-1", outcomes.FoldedPrevious[2].Command.AdmissionId);
            Assert.Equal(CommandStage.Admitted, outcomes.FoldedPrevious[2].Stage);
            Assert.Equal(CommandStage.Completed, outcomes.FoldedAccepted[2].Stage);
            Assert.Equal("admission-2", Assert.Single(outcomes.Proposed).PriorCommand.Command.AdmissionId);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Supply a successful end for a different session occurrence.
        //◇   Because:    Matching session text alone must not apply another occurrence's end to this probe.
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
            Assert.Null(facts.SessionEndCommand);
        }

        //◆ Scope:        Check the recovered lifecycle append carries the authority's exact proposed terminal, and
        //◆               surfaces a refused record append.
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
            Assert.False(answer.NativeCustodyOwed);
            string appended = Assert.Single(offers.Created[0].RecoveredCauses);
            Assert.Equal("recovered-ownership-ended-exec-01-cause-1", appended);
            Assert.NotEqual("cause-1", appended);
            Assert.Same(proposal, Assert.Single(offers.Created[0].RecoveredTerminals));
        }

        //◆ Scope:
        //◆   Covers:     Check the scripted encoder and file ports receive the exact job, windows, frozen terms,
        //◆               attempt, scratch locator and candidate. Assert publication request then artifact and
        //◆               completion appends.
        //◆   Excludes:   Native encoding and a no-replace rename.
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
            Assert.Equal(Ending(), offers.Created[0].Appends);
            Reached(recovery, Request(Binding("exec-01", "activation-01")));
            ProcessVideoRequest asked = Assert.Single(video.Encodes);
            Assert.Equal("job-1", asked.Job.JobId);
            Assert.Equal(new[] { "window-a" }, WindowIds(asked.Windows));
            Assert.NotNull(asked.Specification);
            Assert.NotNull(asked.Capture);
            Assert.NotNull(asked.Admission);
            //◆ BoundInference:
            //◆   From:       This selected prefix contains no established frame-source loss.
            //◆   Warrants:   The encode request carries an explicitly empty Losses array.
            Assert.False(asked.Losses.IsDefault);
            Assert.Empty(asked.Losses);
            Assert.Equal(asked.AttemptId, Assert.Single(files.Scratches));
            Assert.Contains(asked.AttemptId, asked.ScratchLocator);
            Assert.Equal(new[] { "job-1/" + asked.AttemptId }, files.PublishedOutputs);
            Assert.Equal(Ending("artifact:videos/job-1-" + asked.AttemptId + ".mp4",
                "progress:job-1/Completed"), offers.Created[1].Appends);
            QualifiedArtifact recorded = Assert.Single(offers.Created[1].Artifacts);
            Assert.Equal("sha-256-of-the-encoded-output", recorded.Content.Sha256);
            Assert.Equal(VideoRules.Mp4V1RuleId, recorded.QualificationRule);
            Assert.NotNull(recorded.SourceDigest);
            Assert.NotEqual("profile-digest", recorded.SourceDigest);
        }

        [Fact]
        public void ReconcileExecution_ResumesAlreadyPresentVerification_ThenRecordsOnlyTheMatchingBytes()
        {
            CheckAlreadyPresentResume(new ContentBinding(2048, "encoded-output"), true);
        }

        [Fact]
        public void ReconcileExecution_ResumesAlreadyPresentVerification_ButStopsOnADifferentLength()
        {
            CheckAlreadyPresentResume(new ContentBinding(2049, "encoded-output"), false);
        }

        [Fact]
        public void ReconcileExecution_ResumesAlreadyPresentVerification_ButStopsOnADifferentDigest()
        {
            CheckAlreadyPresentResume(new ContentBinding(2048, "other-output"), false);
        }

        private static void CheckAlreadyPresentResume(ContentBinding observed, bool matching)
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var video = new ScriptedVideo();
            var files = new ScriptedWorkFiles();
            var content = new ContentBinding(2048, "encoded-output");
            video.ScriptEncode(ScriptedVideo.Verified(@"C:\data\exec-01\.video-scratch\own.mp4", content));
            video.ScriptAnswer(ScriptedVideo.Deferred(VideoPendingReason.NativeTail));
            files.ScriptOutputPublication(OutputPublicationStanding.AlreadyPresent);
            Settling(read);
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, Union(),
                new ScriptedOutcomePolicy(), Assessed(), video, files);
            ReconcileRequest request = Request(Binding("exec-01", "activation-01"));
            Assert.Equal(ReconcileStatus.Pending, recovery.ReconcileExecution(request, CancellationToken.None).Status);
            Assert.Empty(video.Verifications);
            Assert.Equal(ReconcileStatus.Pending, recovery.ReconcileExecution(request, CancellationToken.None).Status);
            ProcessVideoRequest encoded = Assert.Single(video.Encodes);
            VideoVerificationRequest first = Assert.Single(video.Verifications);
            Assert.Equal(encoded.AttemptId, first.AttemptId);
            Assert.Equal("videos/job-1-" + encoded.AttemptId + ".mp4", first.OutputRelativePath);
            Assert.All(offers.Created, course =>
            {
                Assert.Empty(course.Artifacts);
                Assert.Empty(course.Progress);
            });

            video.ScriptEncode(new VideoProcessingAnswer(VideoProcessingStatus.Busy, null,
                VideoPendingReason.EncoderBusy, null, null));
            video.ScriptAnswer(new VideoProcessingAnswer(VideoProcessingStatus.Busy, null,
                VideoPendingReason.EncoderBusy, null, null));
            Assert.Equal(ReconcileStatus.Pending, recovery.ReconcileExecution(request, CancellationToken.None).Status);
            Assert.Single(video.Encodes);
            Assert.Equal(2, video.Verifications.Count);
            Assert.All(offers.Created, course =>
            {
                Assert.Empty(course.Artifacts);
                Assert.Empty(course.Progress);
            });

            video.ScriptAnswer(ScriptedVideo.Verified(first.OutputRelativePath, observed));
            Assert.Equal(ReconcileStatus.Pending, recovery.ReconcileExecution(request, CancellationToken.None).Status);
            recovery.ReconcileExecution(request, CancellationToken.None);
            Assert.Single(video.Encodes);
            Assert.Single(files.Scratches);
            Assert.Single(files.PublishedOutputs);
            Assert.Equal(3, video.Verifications.Count);
            Assert.All(video.Verifications, retry =>
            {
                Assert.Same(first.Binding, retry.Binding);
                Assert.Equal(first.Job.JobId, retry.Job.JobId);
                Assert.Equal(WindowIds(first.Windows), WindowIds(retry.Windows));
                Assert.Equal(first.Specification.MaxVideoBytes, retry.Specification.MaxVideoBytes);
                Assert.Equal(first.Capture.FrameCadence, retry.Capture.FrameCadence);
                Assert.Equal(first.AttemptId, retry.AttemptId);
                Assert.Equal(first.OutputRelativePath, retry.OutputRelativePath);
            });
            Assert.Empty(files.Removed);

            var artifacts = new List<QualifiedArtifact>();
            var completions = new List<JobProgress>();
            foreach (ScriptedCourse course in offers.Created)
            {
                artifacts.AddRange(course.Artifacts);
                completions.AddRange(course.Progress);
            }
            if (!matching)
            {
                Assert.Empty(artifacts);
                Assert.Empty(completions);
                return;
            }

            QualifiedArtifact artifact = Assert.Single(artifacts);
            JobProgress completion = Assert.Single(completions);
            Assert.Equal(first.OutputRelativePath, artifact.RelativePath);
            Assert.Equal(content.Length, artifact.Content.Length);
            Assert.Equal(content.Sha256, artifact.Content.Sha256);
            Assert.Equal(JobStanding.Completed, completion.Standing);
            Assert.Equal(encoded.AttemptId, completion.AttemptId);
            Assert.Same(artifact, completion.Output);
        }


        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use four separately valued gap shapes.
        //◇   Because:    Only the BrowserFrames-origin Missing extent reaches the encode request. Its exact coordinates
        //◇               distinguish the selected row.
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
            Reached(recovery, Request(Binding("exec-01", "activation-01")));
            ProcessVideoRequest asked = Assert.Single(video.Encodes);
            Assert.Equal("job-1", asked.Job.JobId);
            Assert.Equal(Ending("artifact:videos/job-1-" + asked.AttemptId + ".mp4",
                "progress:job-1/Completed"), offers.Created[1].Appends);
            MissingExtent selected = Assert.Single(asked.Losses);
            Assert.Equal("gap-clock-browserframes-missing", selected.From.ClockDomain);
            Assert.Equal(100L, selected.From.ReceiptTick);
            Assert.Equal("the extent this encode must receive", selected.Reason);
        }

        //◆ Scope:
        //◆   Covers:     A pass owing only accepted materialization gives its record course back, keeps no
        //◆               retained binding and discloses no custody, and the next pass takes a fresh course.
        //◆   Excludes:   Any media claim. This arrangement establishes no self identity, so it names no attempt.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Follow the released row with an owed read cursor, an unacknowledged closure and a held
        //◇               completion pair.
        //◇   Because:    Each leaves custody the predicate refuses to reproduce, the pair only once its media
        //◇               answer is applied a pass later. No boundary is taken in any.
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
            Assert.Equal(new[] { "recording-closed:recovered-recording-closed-exec-01",
                "handoff:recovered-handoff-exec-01" }, offers.Created[0].Appends);
            Assert.Equal(1, offers.Created[0].Closes);
            Assert.Empty(recovery.ReadRetainedBindings());
            Assert.False(released.NativeCustodyOwed);
            Assert.DoesNotContain(ReconcilePending.NativeCustodyOwed, released.Pending);
            ReconcileAnswer next = recovery.ReconcileExecution(Request(binding), CancellationToken.None);
            Assert.Equal(ReconcileStatus.Pending, next.Status);
            Assert.Equal(2, offers.Created.Count);
            Assert.Equal(1, offers.Created[1].Opens);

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

            var heldPair = new RecordCourseOffers();
            var heldRead = new ScriptedRecordRead();
            var video = new ScriptedVideo();
            Settling(heldRead);
            video.ScriptEncode(ScriptedVideo.Verified("C:\\data\\exec-01\\.video-scratch\\job-1-a.mp4",
                new ContentBinding(2048, "sha-256-of-the-held-output")));
            heldPair.ScriptArtifactAnswers(ScriptedCourse.Unacknowledged());
            IRecovery holdingPair = Recovery(heldPair, new RecoveryCustody(), heldRead, Union(),
                new ScriptedOutcomePolicy(), Assessed(), video, new ScriptedWorkFiles());
            Reached(holdingPair, Request(binding));
            ReconcileAnswer pair = holdingPair.ReconcileExecution(Request(binding), CancellationToken.None);
            Assert.NotEqual(ReconcileStatus.Settled, pair.Status);
            Assert.Equal(0, heldPair.Created[1].Closes);
            Assert.Single(holdingPair.ReadRetainedBindings());
        }

        //◆ Scope:        With no terminal standing in this fold, no closure and no handoff is authored, and the
        //◆               course is still given back at the pass boundary.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Fold one admitted command and no cause at all, so the policy elects nothing.
        //◇   Because:    The ending needs the durable terminal and the durable activation. Neither exists here, so
        //◇               no ending may be authored.
        [Fact]
        public void ReconcileExecution_AuthorsNoEndingAndGivesItsTenureBack_WhenNoTerminalStandsForThisExecution()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            Settling(read);
            read.ScriptCommandRows(CommandRows(
                CommandRow(1, Accepted("admission-1", 1, CommandStage.Completed, CommandIntent.EnterText,
                    Session("session-1", 1), ObjectiveResultKind.Failed))), RecordReadStatus.End);
            ExecutionBinding binding = Binding("exec-01", "activation-01");
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, Union(),
                new ScriptedOutcomePolicy(), Assessed(), new ScriptedVideo(), new ScriptedWorkFiles());
            ReconcileAnswer owed = recovery.ReconcileExecution(Request(binding), CancellationToken.None);
            Assert.Equal(ReconcileStatus.Pending, owed.Status);
            Assert.Contains(ReconcilePending.JobsPending, owed.Pending);
            Assert.Empty(offers.Created[0].Closures);
            Assert.Empty(offers.Created[0].Handoffs);
            Assert.Equal(1, offers.Created[0].Closes);
            Assert.Equal(2, offers.Created.Count);
            Assert.Equal(0, offers.Created[1].Opens);
            Assert.Single(recovery.ReadRetainedBindings());
            Assert.True(owed.NativeCustodyOwed);
        }

        //◆ Scope:        The live writer's own handoff naming the accepted terminal and the activation's exact host
        //◆               ends the tenure at the pass boundary, and recovery binds no handoff of its own.
        [Fact]
        public void ReconcileExecution_GivesItsCourseBackAtThePassBoundary_WhenTheLiveHandoffNamesItsTerminalAndHost()
        {
            var offers = new RecordCourseOffers();
            ExecutionBinding binding = Binding("exec-01", "activation-01");
            var host = new ParticipantIdentity(777, HostBirth, "runtime-host");
            IRecovery recovery = LiveHandedOff(offers, new TerminalBasis(BasisKind.Lifecycle, "cause-1"), host,
                host);
            ReconcileAnswer released = recovery.ReconcileExecution(Request(binding), CancellationToken.None);
            Assert.Equal(ReconcileStatus.Pending, released.Status);
            Assert.Contains(ReconcilePending.JobsPending, released.Pending);
            Assert.Empty(offers.Created[0].Handoffs);
            Assert.Equal(1, offers.Created[0].Closes);
            Assert.Empty(recovery.ReadRetainedBindings());
            Assert.False(released.NativeCustodyOwed);
            ReconcileAnswer next = recovery.ReconcileExecution(Request(binding), CancellationToken.None);
            Assert.Equal(ReconcileStatus.Pending, next.Status);
            Assert.Equal(2, offers.Created.Count);
            Assert.Equal(1, offers.Created[1].Opens);
        }

        //◆ Scope:
        //◆   Covers:     A live handoff naming another terminal fact, another basis kind, a recycled host PID
        //◆               of another birth, or no established host still gives the course back at the pass boundary.
        //◆   Excludes:   Any media claim. No self identity is established, so no attempt is named.
        [Fact]
        public void ReconcileExecution_GivesItsTenureBack_WhenTheLiveHandoffNamesAnotherTerminalOrHost()
        {
            var host = new ParticipantIdentity(777, HostBirth, "runtime-host");
            var recycled = new ParticipantIdentity(777, FreshBirth, "runtime-host");
            KeptTenure(new TerminalBasis(BasisKind.Lifecycle, "cause-2"), host, host);
            KeptTenure(new TerminalBasis(BasisKind.Command, "cause-1"), host, host);
            KeptTenure(new TerminalBasis(BasisKind.Lifecycle, "cause-1"), recycled, host);
            KeptTenure(new TerminalBasis(BasisKind.Lifecycle, "cause-1"), null, null);
        }

        private static void KeptTenure(TerminalBasis named, ParticipantIdentity handedBy,
            ParticipantIdentity activatedBy)
        {
            var offers = new RecordCourseOffers();
            IRecovery recovery = LiveHandedOff(offers, named, handedBy, activatedBy);
            ReconcileAnswer kept = recovery.ReconcileExecution(Request(Binding("exec-01", "activation-01")),
                CancellationToken.None);
            Assert.Equal(ReconcileStatus.Pending, kept.Status);
            Assert.Contains(ReconcilePending.JobsPending, kept.Pending);
            Assert.Equal(1, offers.Created[0].Closes);
            Assert.Empty(recovery.ReadRetainedBindings());
            Assert.False(kept.NativeCustodyOwed);
        }

        //◆ Scope:        Arrange an accepted prefix owing only materialization whose ending the live writer
        //◆               already closed and handed off, with no worker self identity.
        private static IRecovery LiveHandedOff(RecordCourseOffers offers, TerminalBasis named,
            ParticipantIdentity handedBy, ParticipantIdentity activatedBy)
        {
            var read = new ScriptedRecordRead();
            var processes = new ScriptedProcessRead();
            processes.ScriptNoSelf();
            SettlingWith(read, ClosureRow(3, "closure-of-its-own-producer"),
                HandoffRow(4, "digest-of-its-own-activation-and-purpose", named, handedBy));
            offers.ScriptRecordingAlreadyClosed();
            offers.ScriptActivationHost(activatedBy);
            return Recovery(offers, new RecoveryCustody(), read, Union(), new ScriptedOutcomePolicy(), Assessed(),
                new ScriptedVideo(), new ScriptedWorkFiles(), new ScriptedQualifier(), processes,
                new ScriptedHostObservation());
        }

        //◆ Scope:        Unestablished job membership still gives the course back once the handoff is bound.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Script a union that establishes no membership.
        //◇   Because:    The boundary follows reproducible custody, not the arm this pass took.
        [Fact]
        public void ReconcileExecution_GivesItsTenureBack_WhenItsOwnClosedJobMembershipIsNotEstablished()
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
            Assert.Equal(1, offers.Created[0].Closes);
            Assert.Empty(recovery.ReadRetainedBindings());
            Assert.False(unresolved.NativeCustodyOwed);
        }

        //◆ Scope:        A close that observed one stream leaves the course held and owing it, the next pass
        //◆               resumes that close before any ordinary work, and both-closed clears the entry.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Script a partial close and then a both-closed one.
        //◇   Because:    A half-closed course may have lost Evidence while Commands stayed writable, so no
        //◇               ordinary arm may run on it first.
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
            Assert.Equal(ReconcileStatus.Pending, partial.Status);
            Assert.Equal(1, offers.Created[0].Closes);
            Assert.True(partial.NativeCustodyOwed);
            Assert.Single(recovery.ReadRetainedBindings());

            ReconcileAnswer resumed = recovery.ReconcileExecution(Request(binding), CancellationToken.None);
            Assert.Equal(ReconcileStatus.Pending, resumed.Status);
            Assert.Equal(2, offers.Created[0].Closes);
            Assert.Single(offers.Created);
            Assert.Equal(new[] { "recording-closed:recovered-recording-closed-exec-01",
                "handoff:recovered-handoff-exec-01" }, offers.Created[0].Appends);
            Assert.True(resumed.NativeCustodyOwed);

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

        //◆ BoundInference:
        //◆   From:       The first relinquishment call leaves no answer.
        //◆   Warrants:   The exact course stays close-owed. Its next pass must retry Close before source discovery.
        [Fact]
        public void ReconcileExecution_RetriesTheSameClose_WhenTheFirstCloseThrows()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var processes = new ScriptedProcessRead();
            processes.ScriptNoSelf();
            var custody = new RecoveryCustody();
            Settling(read);
            ExecutionBinding binding = Binding("exec-01", "activation-01");
            IRecovery recovery = Recovery(offers, custody, read, Union(), new ScriptedOutcomePolicy(), Assessed(),
                new ScriptedVideo(), new ScriptedWorkFiles(), new ScriptedQualifier(), processes,
                new ScriptedHostObservation());
            var course = new ScriptedCourse(ScriptedCourse.Opened(), ScriptedCourse.BothClosed());
            var lost = new InvalidOperationException("lost scripted Close answer");
            course.BeforeCloseAnswer = () => throw lost;
            custody.Retain(binding, course, course, course);

            Assert.Same(lost, Assert.Throws<InvalidOperationException>(() => recovery.ReconcileExecution(
                Request(binding), CancellationToken.None)));
            Assert.Equal(1, course.Closes);
            int originalReads = read.SourceReads;
            Assert.True(originalReads > 0);
            Assert.Single(recovery.ReadRetainedBindings());

            course.BeforeCloseAnswer = null;
            ReconcileAnswer observed = recovery.ReconcileExecution(Request(binding), CancellationToken.None);
            Assert.Equal(ReconcileStatus.Pending, observed.Status);
            Assert.Equal(2, course.Closes);
            Assert.Equal(originalReads, read.SourceReads);
            Assert.False(observed.NativeCustodyOwed);
            Assert.Empty(recovery.ReadRetainedBindings());
        }

        //◆ Scope:        A fold of the exact closure under this writer's own key and observation discharges the
        //◆               remembered one; a closure under any other key discharges nothing.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Lose the first closure's acknowledgement, then fold a foreign key before the real one.
        //◇   Because:    Only a matching identity and instant may clear the slot that would otherwise veto
        //◇               this course's own boundary for ever.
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

            read.ScriptCommandRows(CommandRows(
                CommandRow(1, Accepted("admission-1", 1, CommandStage.Completed, CommandIntent.EnterText,
                    Session("session-1", 1), ObjectiveResultKind.Failed)),
                LifecycleRow(2, "cause-1", null, Latched("term-1", "cause-1")),
                ClosureRow(3, "closure-of-another-writer", authored.Observed)), RecordReadStatus.End);
            recovery.ReconcileExecution(Request(binding), CancellationToken.None);
            Assert.Equal(0, offers.Created[0].Closes);
            Assert.Single(recovery.ReadRetainedBindings());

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
            Assert.Single(offers.Created[0].Closures);
        }

        //◆ Scope:
        //◆   Covers:     Check a scripted retained tail reuses the exact attempt key and scratch across this
        //◆               course's own tenure boundary, appending nothing of that job.
        //◆   Excludes:   Continued work by a retained native session.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Let the first pass give its course back and the second open a fresh one.
        //◇   Because:    The attempt travels with the entry, so one native session stands and the scratch is
        //◇               named once.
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
            Assert.Single(files.Scratches);
            //◆ BoundInference:
            //◆   From:       One course taken at the start and one replacement per releasing pass.
            //◆   Warrants:   Each release crossed to exactly one new unopened course and did not reopen a closed
            //◆               course. The third course is the last unopened replacement.
            Assert.Equal(1, offers.Created[0].Closes);
            Assert.Equal(3, offers.Created.Count);
            Assert.Equal(1, offers.Created[1].Opens);
            Assert.Equal(1, offers.Created[1].Closes);
            Assert.Equal(0, offers.Created[2].Opens);
            Assert.Empty(offers.Created[2].Appends);
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Expect the ending pair on both courses.
            //◇   Because:    This home's record read is a static script, so the second tenure folds nothing the
            //◇               first one wrote and is asked for that pair again.
            Assert.Equal(new[] { "recording-closed:recovered-recording-closed-exec-01",
                "handoff:recovered-handoff-exec-01" }, offers.Created[0].Appends);
            Assert.Equal(new[] { "recording-closed:recovered-recording-closed-exec-01",
                "handoff:recovered-handoff-exec-01" }, offers.Created[1].Appends);
            Assert.Empty(offers.Created[0].Progress);
            Assert.Empty(offers.Created[1].Progress);
            Assert.Contains("no encode answer yet", first.Reason);
            Assert.Contains("native tail", again.Reason);
        }

        //◆ Scope:        A CPU observation preserves pending materialization. An unknown write still stops the pass.
        [Fact]
        public void ReconcileExecution_DistinguishesARefusedCpuObservationFromAnUnknownWrite()
        {
            CheckCpuObservationWrite(FactWriteStatus.Committed, RecordFault.None, ReconcileStatus.Pending);
            CheckCpuObservationWrite(FactWriteStatus.Refused, RecordFault.Capacity, ReconcileStatus.Pending);
            CheckCpuObservationWrite(FactWriteStatus.Uncertain, RecordFault.IoFailure, ReconcileStatus.Unavailable);
        }

        private static void CheckCpuObservationWrite(FactWriteStatus status, RecordFault fault,
            ReconcileStatus expected)
        {
            var offers = new RecordCourseOffers();
            offers.ScriptProgressAnswers(new FactWriteAnswer(status, fault, null));
            var read = new ScriptedRecordRead();
            var video = new ScriptedVideo();
            video.ScriptEncode(ScriptedVideo.Deferred(VideoPendingReason.Cpu));
            var host = new ScriptedHostObservation();
            host.ScriptAdvancing();
            Settling(read);
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, Union(),
                new ScriptedOutcomePolicy(), Assessed(), video, new ScriptedWorkFiles(), new ScriptedQualifier(),
                Successor(), host);

            Reached(recovery, Request(Binding("exec-01", "activation-01")));
            Assert.All(offers.Created, item => Assert.Empty(item.Progress));
            ReconcileAnswer answer = recovery.ReconcileExecution(
                Request(Binding("exec-01", "activation-01")), CancellationToken.None);

            Assert.Equal(expected, answer.Status);
            ScriptedCourse course = Assert.Single(offers.Created, item => item.Progress.Count > 0);
            JobProgress progress = Assert.Single(course.Progress);
            Assert.Equal(JobStanding.Pending, progress.Standing);
            Assert.Equal("Held for processor capacity", progress.Reason);
            Assert.Empty(course.Artifacts);
            if (expected == ReconcileStatus.Pending)
                Assert.Contains(ReconcilePending.JobsPending, answer.Pending);

            if (status == FactWriteStatus.Committed)
            {
                Settling(read, new RecordedEvidence(4, EvidenceFactKind.JobProgress, null, null, null,
                    null, null, null, progress, null, null));
                ReconcileAnswer again = recovery.ReconcileExecution(
                    Request(Binding("exec-01", "activation-01")), CancellationToken.None);
                Assert.Contains(ReconcilePending.JobsPending, again.Pending);
                Assert.Equal(3, video.Encodes.Count);
                Assert.Same(course, Assert.Single(offers.Created, item => item.Progress.Count > 0));
                Assert.Single(course.Progress);
            }
        }

        //◆ BoundInference:
        //◆   From:       A scripted Pending/AttemptEnded with established scratch absence.
        //◆   Warrants:   The exact reservation frees so the sibling reaches media in the same pass. Only the sibling's
        //◆               artifact and completion are submitted. The ended job stays Pending and reuses its derived key
        //◆               and locator.
        //◆ Scope:
        //◆   Covers:     Exercise the release through a static scripted Record prefix and the retained-tail control.
        //◆   Excludes:   Folding the sibling's new completion into a later pass. The real Record box owns that
        //◆               convergence.
        [Fact]
        public void ReconcileExecution_AdmitsTheSiblingJobInTheSamePass_WhenTheFirstAttemptsSessionEndedWithNothingRetained()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var video = new ScriptedVideo();
            var files = new ScriptedWorkFiles();
            var union = new ScriptedWindowUnion();
            union.ScriptJobs(Jobs("job-1", "job-2"));
            video.ScriptEncodeFor("job-1", new VideoProcessingAnswer(VideoProcessingStatus.Pending, null,
                VideoPendingReason.AttemptEnded, null, CleanupOutcome.Removed));
            video.ScriptEncode(ScriptedVideo.Verified("C:\\data\\exec-01\\.video-scratch\\job-2-a.mp4",
                new ContentBinding(2048, "sha-256-of-the-sibling-output")));
            Settling(read);
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, union,
                new ScriptedOutcomePolicy(), Assessed(), video, files);
            ExecutionBinding binding = Binding("exec-01", "activation-01");
            Reached(recovery, Request(binding));
            Assert.Single(video.Encodes);
            ReconcileAnswer owed = recovery.ReconcileExecution(Request(binding), CancellationToken.None);

            Assert.True(video.Encodes.Count == 2, "the sibling job of this same execution was not asked on the"
                + " pass that ended the first attempt: " + video.Encodes.Count + " encode(s), the pass answered "
                + owed.Status + " with \"" + owed.Reason + "\"");
            Assert.Equal("job-1", video.Encodes[0].Job.JobId);
            Assert.Equal("job-2", video.Encodes[1].Job.JobId);
            Assert.Equal(ReconcileStatus.Pending, owed.Status);
            Assert.True(owed.NativeCustodyOwed);

            Reached(recovery, Request(binding));
            Assert.Equal(Ending("artifact:videos/job-2-" + video.Encodes[1].AttemptId + ".mp4",
                "progress:job-2/Completed"), offers.Created[2].Appends);
            JobProgress completed = Assert.Single(offers.Created[2].Progress);
            Assert.Equal("job-2", completed.JobId);
            Assert.Equal(JobStanding.Completed, completed.Standing);

            recovery.ReconcileExecution(Request(binding), CancellationToken.None);
            Assert.Equal("job-1", video.Encodes[2].Job.JobId);
            Assert.Equal(video.Encodes[0].AttemptId, video.Encodes[2].AttemptId);
            Assert.Equal(video.Encodes[0].ScratchLocator, video.Encodes[2].ScratchLocator);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Change the released control only to Pending/Unknown with RemovalUnconfirmed.
        //◇   Because:    The first attempt must keep the course's reservation and block its sibling. Neither job
        //◇               appends a completion, artifact or input absence.
        [Fact]
        public void ReconcileExecution_KeepsTheAttemptSlotAndTheSiblingWaits_WhenItsScratchRemovalIsUnconfirmed()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var video = new ScriptedVideo();
            var files = new ScriptedWorkFiles();
            var union = new ScriptedWindowUnion();
            union.ScriptJobs(Jobs("job-1", "job-2"));
            video.ScriptEncodeFor("job-1", new VideoProcessingAnswer(VideoProcessingStatus.Pending, null,
                VideoPendingReason.Unknown, null, CleanupOutcome.RemovalUnconfirmed));
            video.ScriptEncode(ScriptedVideo.Verified("C:\\data\\exec-01\\.video-scratch\\job-2-a.mp4",
                new ContentBinding(2048, "sha-256-of-the-sibling-output")));
            Settling(read);
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, union,
                new ScriptedOutcomePolicy(), Assessed(), video, files);
            ExecutionBinding binding = Binding("exec-01", "activation-01");
            ReconcileAnswer kept = recovery.ReconcileExecution(Request(binding), CancellationToken.None);

            Assert.True(video.Encodes.Count == 1, "the unconfirmed scratch removal did not keep this course's"
                + " attempt slot: " + video.Encodes.Count + " encode(s), the pass answered " + kept.Status
                + " with \"" + kept.Reason + "\"");
            Assert.Equal("job-1", video.Encodes[0].Job.JobId);
            //◆ Invariant:    The ending is all that was appended: no media row of the held job and none of
            //◆               the waiting sibling.
            Assert.Equal(Ending(), offers.Created[0].Appends);
            Assert.Empty(offers.Created[0].Progress);
            Assert.Empty(offers.Created[0].Artifacts);
        }

        //◆ Scope:        Withhold scratch and encode requests when the worker process identity is unestablished.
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
            //◆ Invariant:    The ending needs the durable terminal alone, so it stands even where this
            //◆               worker could name no attempt. Nothing of the media arm was appended.
            Assert.Equal(Ending(), offers.Created[0].Appends);
            Assert.Contains("process identity is not established", owed.Reason);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Return a producer-shaped Verified candidate bound to different bytes than the accepted
        //◇               standing.
        //◇   Because:    Verification status alone cannot authorize completion, finalization, or publication against
        //◇               the old binding.
        [Fact]
        public void ReconcileExecution_RecordsNoCompletion_WhenThePublishedBytesNoLongerMatchTheAcceptedBinding()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var video = new ScriptedVideo();
            var files = new ScriptedWorkFiles();
            video.ScriptAnswer(ScriptedVideo.Verified("C:\\data\\exec-01\\videos\\job-1-attempt-1.mp4",
                new ContentBinding(999, "sha-256-of-some-other-bytes")));
            Settling(read, ProgressRow(4, "job-1", "attempt-1", JobStanding.Processing));
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, Union(),
                new ScriptedOutcomePolicy(), Assessed(), video, files);
            Reached(recovery, Request(Binding("exec-01", "activation-01")));
            ReconcileAnswer owed = recovery.ReconcileExecution(Request(Binding("exec-01", "activation-01")),
                CancellationToken.None);
            Assert.Single(video.Verifications);
            //◆ Invariant:    No artifact and no completion row joins the ending on a disproved binding.
            Assert.Equal(Ending(), offers.Created[0].Appends);
            Assert.Equal(Ending(), offers.Created[1].Appends);
            Assert.Empty(offers.Created[1].Progress);
            Assert.Empty(files.Removed);
            Assert.Contains("do not match the length and digest", owed.Reason);
        }

        //◆ Scope:
        //◆   Covers:     Check the scripted qualifier receives the rooted retained-still locator, frozen bounds and
        //◆               exact producer binding. Its Qualified answer supplies the requested artifact.
        //◆   Excludes:   A real image qualification or decoder measurement.
        [Fact]
        public void ReconcileExecution_QualifiesARetainedStillAtItsOwnNamedCandidate()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var files = new ScriptedWorkFiles();
            var qualifier = new ScriptedQualifier();
            qualifier.ScriptResult(ScriptedQualifier.Qualified());
            Settling(read, StillRow(5, "still-1", "frame-b"));
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, Union(), new ScriptedOutcomePolicy(),
                Assessed(), Encoded(), files, qualifier, new ScriptedProcessRead(), new ScriptedHostObservation());
            for (int pass = 0; pass < 3; pass++) Reached(recovery, Request(Binding("exec-01", "activation-01")));
            QualificationRequest asked = Assert.Single(qualifier.Asked);
            Assert.Equal("C:\\data\\exec-01\\frames/frame-b.jpg", asked.Locator);
            Assert.Equal(1048576L, asked.Bounds.MaxBytes);
            Assert.Equal(320, asked.Bounds.MaxWidth);
            Assert.Equal("sha-256-of-frame-b", asked.Binding.Sha256);
            Assert.Equal(new[] { "frame-b", "frame-b", "frame-b" }, files.Candidates);
            QualifiedArtifact still = Assert.Single(offers.Created[2].Artifacts);
            Assert.Null(still.JobId);
            Assert.Equal(RepresentationRules.JpegV1RuleId, still.QualificationRule);
            //◆ Invariant:    The expected still source digest is independently recomputed from the exact
            //◆               domain-separated frame input.
            Assert.Equal(ValueDigest.Of(ImmutableArray.Create(new[]
                { "mega-media-source-inputs-v1", "frame-b", "sha-256-of-frame-b" })), still.SourceDigest);
            Assert.NotEqual("frame-b|sha-256-of-frame-b", still.SourceDigest);
        }

        //◆ BoundInference:
        //◆   From:       A scripted definite qualification refusal.
        //◆   Warrants:   A typed gap names the refusal instead of a qualified artifact.
        [Fact]
        public void ReconcileExecution_RecordsATypedGap_ForAStillItsQualifierRefuses()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var qualifier = new ScriptedQualifier();
            qualifier.ScriptResult(ScriptedQualifier.Refused(QualificationRefusal.Truncated));
            Settling(read, StillRow(5, "still-1", "frame-b"));
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, Union(), new ScriptedOutcomePolicy(),
                Assessed(), Encoded(), new ScriptedWorkFiles(), qualifier, new ScriptedProcessRead(),
                new ScriptedHostObservation());
            for (int pass = 0; pass < 3; pass++) Reached(recovery, Request(Binding("exec-01", "activation-01")));
            Assert.Single(qualifier.Asked);
            Assert.Empty(offers.Created[2].Artifacts);
            GapFact gap = Assert.Single(offers.Created[2].Gaps);
            Assert.Equal("recovered-still-still-1", gap.Identity);
            Assert.Equal(GapKind.Truncated, gap.Kind);
            Assert.Contains("truncated", gap.Reason);

            //◆ BoundInference:
            //◆   From:       The pass that receives the scripted Changed reply.
            //◆   Warrants:   The pass requests no gap or artifact.
            //◆   LeavesOpen: Whether a later pass retries this candidate.
            var retryable = new RecordCourseOffers();
            var changedRead = new ScriptedRecordRead();
            var changedQualifier = new ScriptedQualifier();
            Settling(changedRead, StillRow(5, "still-1", "frame-b"));
            IRecovery changed = Recovery(retryable, new RecoveryCustody(), changedRead, Union(),
                new ScriptedOutcomePolicy(), Assessed(), Encoded(), new ScriptedWorkFiles(),
                changedQualifier, new ScriptedProcessRead(), new ScriptedHostObservation());
            for (int pass = 0; pass < 2; pass++) Reached(changed, Request(Binding("exec-01", "activation-01")));
            Assert.Single(changedQualifier.Asked);
            Reached(changed, Request(Binding("exec-01", "activation-01")));
            Assert.Empty(retryable.Created[2].Gaps);
            Assert.Empty(retryable.Created[2].Artifacts);
        }

        //◆ Scope:
        //◆   Covers:     A later pass over a prefix whose capture closure names its retained still and whose own
        //◆               earlier recovery appended that still's gap outside the seal.
        //◆   Excludes:   Record's own payload comparison of a retried fixed identity and its closure refusals, which
        //◆               the scripted course does not model and the real writer's own cases hold. The observation
        //◆               here is which qualification and gap this pass submits.
        //◆ BoundInference:
        //◆   From:       A still gap this execution already accepted under that still's identity.
        //◆   Warrants:   That deficit is settled, so a later pass asks no second qualification for the same still,
        //◆               authors no second gap, and seals and publishes on the terminal it already holds.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Let the qualifier repeat the same definite refusal, and read the clock forward.
        //◇   Because:    Truncated bytes stay truncated, so a repeated definite refusal is the course that actually
        //◇               recurs, and only a later observation distinguishes a re-authored gap from the accepted one.
        [Fact]
        public void ReconcileExecution_AsksNoSecondQualification_ForAStillGapItAlreadyAccepted()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var qualifier = new ScriptedQualifier();
            var host = new ScriptedHostObservation();
            qualifier.ScriptResult(ScriptedQualifier.Refused(QualificationRefusal.Truncated));
            host.ScriptAdvancing();
            ImmutableArray<RecordedEvidence> prefix =
                Staging(read, Stills(Still("still-2", "frame-c")), "still-2");
            //◆ Invariant:    Record authenticates only the next ordinal and refuses a closure naming an identity it
            //◆               has not accepted, so this arrangement must be one contiguous prefix from 1 whose
            //◆               closure names its sealed still and whose accepted gap is the row after that seal.
            Assert.Equal(Ordinals(prefix.Length), Sequences(prefix));
            Assert.Equal(new[] { "still-2" }, Ids(Closure(prefix).StillIds));
            Assert.Equal(EvidenceFactKind.Gap, prefix[prefix.Length - 1].Kind);
            ReconcileAnswer settled = Recovery(offers, new RecoveryCustody(), read, Union(),
                new ScriptedOutcomePolicy(), Assessed(), new ScriptedVideo(), new ScriptedWorkFiles(), qualifier,
                new ScriptedProcessRead(), host)
                .ReconcileExecution(Request(Binding("exec-01", "activation-01")), CancellationToken.None);
            Assert.Empty(qualifier.Asked);
            Assert.Empty(offers.Created[0].Gaps);
            Assert.Equal(ReconcileStatus.Settled, settled.Status);
            Assert.Equal(Ending("finalized:recovered-finalized-exec-01", "publication:Local/Verified",
                "publication:Configured/Verified"), offers.Created[0].Appends);
        }

        //◆ Scope:
        //◆   Covers:     The same prefix with a second retained still inside the closure, on its own frame and with
        //◆               no gap of its own, answered first by an ordinary qualification and then by an unavailable
        //◆               changed read.
        //◆   Excludes:   Real image bytes, decoding or file effects.
        //◆ BoundInference:
        //◆   From:       Exactly one qualification request, for the candidate without an accepted gap.
        //◆   Warrants:   Convergence is keyed to the exact still identity rather than to the presence of any still
        //◆               gap, so a sibling candidate keeps its ordinary course while the settled one is left alone.
        [Fact]
        public void ReconcileExecution_QualifiesOnlyTheStillWithoutAnAcceptedGap_WhenAnotherIsAlreadyGapped()
        {
            var healthy = new RecordCourseOffers();
            var healthyRead = new ScriptedRecordRead();
            var healthyQualifier = new ScriptedQualifier();
            healthyQualifier.ScriptResult(ScriptedQualifier.Qualified());
            ImmutableArray<RecordedEvidence> prefix = Staging(healthyRead,
                Stills(Still("still-2", "frame-c"), Still("still-3", "frame-d")), "still-2");
            Assert.Equal(Ordinals(prefix.Length), Sequences(prefix));
            //◆ Invariant:    The closure names every still it sealed and no identity accepted after it, so the
            //◆               recovered gap is not one of its members.
            Assert.Equal(new[] { "still-2", "still-3" }, Ids(Closure(prefix).StillIds));
            Assert.Empty(Ids(Closure(prefix).GapIds));
            IRecovery qualifying = Recovery(healthy, new RecoveryCustody(), healthyRead, Union(),
                new ScriptedOutcomePolicy(), Assessed(), new ScriptedVideo(), new ScriptedWorkFiles(),
                healthyQualifier, new ScriptedProcessRead(), new ScriptedHostObservation());
            Reached(qualifying, Request(Binding("exec-01", "activation-01")));
            Assert.Equal(Ending(), healthy.Created[0].Appends);
            ReconcileAnswer progressed = qualifying.ReconcileExecution(Request(Binding("exec-01", "activation-01")),
                CancellationToken.None);
            QualificationRequest asked = Assert.Single(healthyQualifier.Asked);
            Assert.Equal("C:\\data\\exec-01\\frames/frame-d.jpg", asked.Locator);
            Assert.Equal("sha-256-of-frame-d", asked.Binding.Sha256);
            QualifiedArtifact qualified = Assert.Single(healthy.Created[1].Artifacts);
            //◆ Invariant:    A still artifact is named from its frame's identity and digest, never from the still id
            //◆               that an accepted gap uses.
            Assert.Equal("artifact-" + ValueDigest.Of(ImmutableArray.Create(new[]
                { "mega-media-still-artifact-v1", "exec-01", "frame-d", "sha-256-of-frame-d" })),
                qualified.ArtifactId);
            Assert.Empty(healthy.Created[1].Gaps);
            Assert.Equal(Ending("artifact:frames/frame-d.jpg"), healthy.Created[1].Appends);
            Assert.Equal(ReconcileStatus.Pending, progressed.Status);

            //◆ BoundInference:
            //◆   From:       An Unavailable answer carrying the Changed refusal for that same sibling.
            //◆   Warrants:   The sibling stays retryable with nothing appended for it, and it is the candidate
            //◆               without a terminal that withholds the seal, not the settled gap.
            var retry = new RecordCourseOffers();
            var retryRead = new ScriptedRecordRead();
            var retryQualifier = new ScriptedQualifier();
            retryQualifier.ScriptResult(new QualificationResult(QualificationStatus.Unavailable,
                QualificationRefusal.Changed));
            Staging(retryRead, Stills(Still("still-2", "frame-c"), Still("still-3", "frame-d")), "still-2");
            IRecovery retrying = Recovery(retry, new RecoveryCustody(), retryRead, Union(),
                new ScriptedOutcomePolicy(), Assessed(), new ScriptedVideo(), new ScriptedWorkFiles(),
                retryQualifier, new ScriptedProcessRead(), new ScriptedHostObservation());
            Reached(retrying, Request(Binding("exec-01", "activation-01")));
            Assert.Equal("C:\\data\\exec-01\\frames/frame-d.jpg", Assert.Single(retryQualifier.Asked).Locator);
            ReconcileAnswer owed = retrying.ReconcileExecution(Request(Binding("exec-01", "activation-01")),
                CancellationToken.None);
            Assert.Empty(retry.Created[1].Artifacts);
            Assert.Empty(retry.Created[1].Gaps);
            Assert.Equal(Ending(), retry.Created[1].Appends);
            Assert.Equal(ReconcileStatus.Pending, owed.Status);
            Assert.Contains("neither qualified nor recorded as a gap", owed.Reason);
        }

        //◆ BoundInference:
        //◆   From:       A Pending answer from the qualifier for the one still candidate without an accepted gap.
        //◆   Warrants:   The still stays owed with no artifact and no gap appended for it, and the owed text names
        //◆               the answer as Pending, not as Refused or Expired.
        [Fact]
        public void ReconcileExecution_KeepsTheStillOwedAndNamesPending_WhenItsQualifierAnswersPending()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var qualifier = new ScriptedQualifier();
            qualifier.ScriptResult(new QualificationResult(QualificationStatus.Pending, QualificationRefusal.None));
            Staging(read, Stills(Still("still-2", "frame-c"), Still("still-3", "frame-d")), "still-2");
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, Union(),
                new ScriptedOutcomePolicy(), Assessed(), new ScriptedVideo(), new ScriptedWorkFiles(),
                qualifier, new ScriptedProcessRead(), new ScriptedHostObservation());
            Reached(recovery, Request(Binding("exec-01", "activation-01")));
            Assert.Equal("C:\\data\\exec-01\\frames/frame-d.jpg", Assert.Single(qualifier.Asked).Locator);
            ReconcileAnswer owed = recovery.ReconcileExecution(Request(Binding("exec-01", "activation-01")),
                CancellationToken.None);
            Assert.Empty(offers.Created[1].Artifacts);
            Assert.Empty(offers.Created[1].Gaps);
            Assert.Equal(ReconcileStatus.Pending, owed.Status);
            Assert.Contains("its qualifier answered Pending", owed.Reason);
        }

        //◆ Scope:        Check session-diagnostic coverage follows distinct observer identities and uses the repeated
        //◆               identity's later count.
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
            Assert.Equal(2, asked.UnassignedDiagnostics.Length);
            Assert.Equal(9L, asked.UnassignedDiagnostics[0].RecordedDiagnostics.Value);
            Assert.Equal(1L, asked.UnassignedDiagnostics[1].RecordedDiagnostics.Value);
            Assert.Equal(DiagnosticsCollection.Observed, asked.UnassignedDiagnostics[0].Collection);
        }

        //◆ Invariant:    The worker's authored facts use one scripted reading for the whole pass in that worker's own
        //◆               clock domain.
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
            IRecovery stamping = Recovery(offers, new RecoveryCustody(), read, Union(), new ScriptedOutcomePolicy(),
                Assessed(), video, new ScriptedWorkFiles(), new ScriptedQualifier(), new ScriptedProcessRead(),
                host);
            Reached(stamping, Request(Binding("exec-01", "activation-01")));
            Assert.Equal(1, host.Reads);
            Reached(stamping, Request(Binding("exec-01", "activation-01")));
            JobProgress completed = Assert.Single(offers.Created[1].Progress);
            Assert.Equal("mega-clock-recovery-test", completed.Observed.ClockDomain);
            Assert.Equal(7000000L, completed.Observed.ReceiptTick);
            Assert.Equal(2, host.Reads);

            var absent = new RecordCourseOffers();
            var absentRead = new ScriptedRecordRead();
            var silent = new ScriptedHostObservation();
            var absentVideo = new ScriptedVideo();
            absentVideo.ScriptAnswer(ScriptedVideo.Verified("C:\\data\\exec-01\\videos\\job-1-attempt-1.mp4",
                PublishedBytes()));
            silent.ScriptNoReading();
            Settling(absentRead, ProgressRow(4, "job-1", "attempt-1", JobStanding.Processing));
            IRecovery unstamping = Recovery(absent, new RecoveryCustody(), absentRead, Union(),
                new ScriptedOutcomePolicy(), Assessed(), absentVideo, new ScriptedWorkFiles(), new ScriptedQualifier(),
                new ScriptedProcessRead(), silent);
            Reached(unstamping, Request(Binding("exec-01", "activation-01")));
            Reached(unstamping, Request(Binding("exec-01", "activation-01")));
            JobProgress unstamped = Assert.Single(absent.Created[1].Progress);
            Assert.Null(unstamped.Observed);
            Assert.Equal(JobStanding.Completed, unstamped.Standing);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Compare the same accepted completion and eligible input under current positive output
        //◇               contradiction, unestablished verification and exact confirmation.
        //◇   Because:    Positive contradiction alone withdraws the accepted output's deletion authority. A read that
        //◇               establishes nothing leaves prior authority intact.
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
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, Union(),
                new ScriptedOutcomePolicy(), Assessed(), video, files);
            Reached(recovery, Request(Binding("exec-01", "activation-01")));
            ReconcileAnswer owed = recovery.ReconcileExecution(Request(Binding("exec-01", "activation-01")),
                CancellationToken.None);
            Assert.Single(video.Verifications);
            Assert.Empty(files.Removed);
            Assert.All(offers.Created, course =>
            {
                Assert.DoesNotContain("absence:frame-a", course.Appends);
                Assert.DoesNotContain("absence:frame-b", course.Appends);
            });
            Assert.Contains("do not match the length and digest", owed.Reason);
        }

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
            IRecovery confirming = Recovery(confirmed, new RecoveryCustody(), read, Union(),
                new ScriptedOutcomePolicy(), Assessed(), video, files);
            Reached(confirming, Request(Binding("exec-01", "activation-01")));
            Assert.Empty(files.Removed);
            Reached(confirming, Request(Binding("exec-01", "activation-01")));
            Assert.Single(video.Verifications);
            Assert.Equal(new[] { "frame-a", "frame-b" }, files.Removed);
            Assert.Equal(Ending("absence:frame-a", "absence:frame-b"), confirmed.Created[1].Appends);

            var unknown = new RecordCourseOffers();
            var unknownRead = new ScriptedRecordRead();
            var unknownFiles = new ScriptedWorkFiles();
            Settling(unknownRead, ProgressRow(4, "job-1", "attempt-1", JobStanding.Completed));
            IRecovery unestablished = Recovery(unknown, new RecoveryCustody(), unknownRead, Union(),
                new ScriptedOutcomePolicy(), Assessed(), new ScriptedVideo(), unknownFiles);
            Reached(unestablished, Request(Binding("exec-01", "activation-01")));
            Reached(unestablished, Request(Binding("exec-01", "activation-01")));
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
            //◆ Invariant:    An unknown job set withholds every reclamation and finalization row, and the
            //◆               ending is still the one thing this pass appended.
            Assert.Equal(Ending(), offers.Created[0].Appends);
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
            owedOffers.ScriptClose(ScriptedCourse.StillHeld(RecordFault.Busy));
            Reached(owedRecovery, Request(Binding("exec-01", "activation-01")));
            owedOffers.Created[0].ScriptClose(ScriptedCourse.BothClosed());
            Assert.Equal(ReconcileStatus.Pending,
                owedRecovery.Retire(Healthy(), CancellationToken.None).Status);
            Assert.Empty(owedCleanup.Swept);
            Assert.Single(owedRecovery.ReadRetainedBindings());
            Assert.Equal(1, owedOffers.Created[0].Closes);
            owedEncoder.ScriptStatus(VideoRetirementStatus.Retired);
            Assert.Equal(ReconcileStatus.Settled, owedRecovery.Retire(Healthy(), CancellationToken.None).Status);
            Assert.Equal(new[] { "frame-a", "frame-b" }, Assert.Single(owedCleanup.Swept));
            Assert.Empty(owedRecovery.ReadRetainedBindings());

            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var cleanup = new ScriptedFrameCleanup();
            //◆ Scope:        Check retirement performs one cleanup sweep naming deduplicated promised window frames and
            //◆               retained stills, and closes its own additional read.
            Settling(read, ProgressRow(4, "job-1", "attempt-1", JobStanding.Completed),
                StillRow(5, "still-1", "frame-b"));
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, Union(), Assessed(),
                new ScriptedWorkFiles(), cleanup, new ScriptedVideoRetirement(),
                new ScriptedQualificationRetirement());
            offers.ScriptClose(ScriptedCourse.StillHeld(RecordFault.Busy));
            Reached(recovery, Request(Binding("exec-01", "activation-01")));
            offers.Created[0].ScriptClose(ScriptedCourse.BothClosed());
            Assert.Equal(ReconcileStatus.Settled, recovery.Retire(Healthy(), CancellationToken.None).Status);
            Assert.Equal(new[] { "frame-a", "frame-b" }, Assert.Single(cleanup.Swept));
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
            offers.ScriptClose(ScriptedCourse.StillHeld(RecordFault.Busy));
            Reached(recovery, Request(binding));
            offers.Created[0].ScriptClose(ScriptedCourse.BothClosed());

            read.ScriptClose(ScriptedEvidenceCursor.Unreturned(RecordFault.Busy));
            Assert.Equal(ReconcileStatus.Pending, recovery.Retire(Healthy(), CancellationToken.None).Status);
            Assert.Empty(cleanup.Swept);
            Assert.Equal(1, offers.Created[0].Closes);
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
            offers.ScriptClose(ScriptedCourse.StillHeld(RecordFault.Busy));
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
            offers.ScriptClose(ScriptedCourse.StillHeld(RecordFault.Busy));
            Reached(recovery, Request(Binding("exec-01", "activation-01")));
            offers.Created[0].ScriptClose(ScriptedCourse.BothClosed());

            read.ScriptSources(new SourceRead(RecordReadStatus.Unavailable, RecordFault.IoFailure,
                null, null, null, null));
            ReconcileAnswer result = recovery.Retire(Healthy(), CancellationToken.None);
            Assert.Equal(ReconcileStatus.Unavailable, result.Status);
            Assert.False(result.NativeCustodyOwed);
            Assert.Equal(new[] { ReconcilePending.CleanupOwed }, result.Pending);
            Assert.Equal(2, offers.Created.Count);
            Assert.Equal(2, offers.Created[0].Closes);
            Assert.Equal(0, offers.Created[1].Opens);
            Assert.Empty(recovery.ReadRetainedBindings());
            Assert.Empty(cleanup.Swept);
        }

        //◆ Scope:
        //◆   Covers:     Check courses whose scripted Open refused or supplied no answer remain logically retained
        //◆               until retirement observes their scripted close. These courses have no established activation
        //◆               or cleanup membership; only the opened independent course is swept.
        //◆   Excludes:   Physical stream exclusion or native handle release.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Keep the never-opened and accepted-open paths distinct.
        //◇   Because:    Invented cleanup debt could turn a closed, never-opened course into an unfinishable
        //◇               retirement. A genuinely unsafe read after an accepted Open still withholds cleanup.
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

            offers.ScriptClose(ScriptedCourse.StillHeld(RecordFault.Busy));
            offers.ScriptOpen(ScriptedCourse.Unopened(RecordOpenStatus.Busy, RecordFault.Busy));
            ReconcileAnswer refused = recovery.ReconcileExecution(Request(Binding("exec-01", "activation-01")),
                CancellationToken.None);
            Assert.Equal(ReconcileStatus.Busy, refused.Status);
            Assert.True(refused.NativeCustodyOwed);
            offers.ScriptOpen(null);
            ReconcileAnswer unanswered = recovery.ReconcileExecution(Request(Binding("exec-02", "activation-01")),
                CancellationToken.None);
            Assert.Equal(ReconcileStatus.Unavailable, unanswered.Status);
            Assert.True(unanswered.NativeCustodyOwed);
            offers.ScriptOpen(ScriptedCourse.Opened());
            Reached(recovery, Request(Binding("exec-03", "activation-01")));
            Assert.Equal(new[] { "exec-01", "exec-02", "exec-03" },
                Executions(recovery.ReadRetainedBindings()));
            foreach (ScriptedCourse made in offers.Created) made.ScriptClose(ScriptedCourse.BothClosed());

            ReconcileAnswer retired = recovery.Retire(Healthy(), CancellationToken.None);
            Assert.Equal(4, offers.Created.Count);
            Assert.Equal(2, offers.Created[0].Closes);
            Assert.Equal(2, offers.Created[1].Closes);
            Assert.Equal(2, offers.Created[2].Closes);
            Assert.Equal(0, offers.Created[3].Opens);
            Assert.Empty(recovery.ReadRetainedBindings());
            Assert.Equal(new[] { "frame-a", "frame-b" }, Assert.Single(cleanup.Swept));
            Assert.Equal(2, read.Opened.Count);
            Assert.Equal(ReconcileStatus.Settled, retired.Status);
            Assert.False(retired.NativeCustodyOwed);
            Assert.Empty(retired.Pending);
        }

        //◆ Scope:
        //◆   Covers:     Check an accepted scripted activation with unavailable policy and no capture terms closes
        //◆               without authorizing a frame sweep. A separate healthy course still sweeps its own membership.
        //◆   Excludes:   Physical Commands exclusion. The tests observe scripted Open/Close and exact sweep requests.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Keep missing terms distinct from an explicitly empty promised set.
        //◇   Because:    An empty set can authorize removal of every unpromised frame. Whether a term-less execution
        //◇               can be proven to hold no frames remains unresolved, so the case expects reported cleanup debt.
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

            offers.ScriptClose(ScriptedCourse.StillHeld(RecordFault.Busy));
            offers.ScriptUnresolvedPolicy(true);
            Reached(recovery, Request(Binding("exec-01", "activation-01")));
            offers.ScriptUnresolvedPolicy(false);
            Reached(recovery, Request(Binding("exec-02", "activation-01")));
            Assert.Equal(new[] { "exec-01", "exec-02" }, Executions(recovery.ReadRetainedBindings()));
            Assert.Equal(4, offers.Created.Count);
            Assert.Equal(1, offers.Created[0].Opens);
            Assert.Equal(0, offers.Created[1].Opens);
            Assert.Equal(1, offers.Created[2].Opens);
            Assert.Equal(0, offers.Created[3].Opens);
            foreach (ScriptedCourse made in offers.Created) made.ScriptClose(ScriptedCourse.BothClosed());

            ReconcileAnswer retired = recovery.Retire(Healthy(), CancellationToken.None);
            Assert.Equal(2, offers.Created[0].Closes);
            Assert.Equal(2, offers.Created[2].Closes);
            Assert.Empty(recovery.ReadRetainedBindings());
            Assert.Equal(new[] { "frame-a", "frame-b" }, Assert.Single(cleanup.Swept));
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

        //◆ Scope:
        //◆   Covers:     A reserved pass when retirement skips a frame sweep for failed media or withheld cleanup.
        //◆   Excludes:   Native encoder and file retirement, whose answers are controlled here.
        [Fact]
        public void Retire_LeavesTheExactCourseToItsActingPass_WhenTheFrameSweepIsSkipped()
        {
            foreach (bool mediaFailed in new[] { true, false })
            {
                var custody = new RecoveryCustody();
                var cleanup = new ScriptedFrameCleanup();
                var encoder = new ScriptedVideoRetirement();
                if (mediaFailed) encoder.ScriptStatus(VideoRetirementStatus.Failed);
                IRecovery recovery = Recovery(new RecordCourseOffers(), custody, new ScriptedRecordRead(), Union(),
                    Assessed(), new ScriptedWorkFiles(), cleanup, encoder, new ScriptedQualificationRetirement());
                ExecutionBinding binding = Binding("exec-01", "activation-01");
                ReconcileAnswer overlapping = null;
                var course = new ReentrantOpenCourse(() => overlapping = recovery.Retire(Healthy(),
                    CancellationToken.None));
                custody.Retain(binding, course, course, course);
                if (!mediaFailed) custody.CleanupIsWithheld(binding, course, true);

                Assert.Equal(ReconcileStatus.Busy, recovery.ReconcileExecution(Request(binding),
                    CancellationToken.None).Status);
                Assert.Equal(ReconcileStatus.Pending, overlapping.Status);
                Assert.True(overlapping.NativeCustodyOwed);
                Assert.Equal(1, course.Closes);
                Assert.Empty(recovery.ReadRetainedBindings());

                ReconcileAnswer retired = recovery.Retire(Healthy(), CancellationToken.None);
                Assert.Equal(1, course.Closes);
                Assert.False(retired.NativeCustodyOwed);
                Assert.Equal(mediaFailed ? ReconcileStatus.Settled : ReconcileStatus.Unavailable, retired.Status);
                Assert.Equal(mediaFailed ? new ReconcilePending[0] : new[] { ReconcilePending.CleanupOwed },
                    retired.Pending);
                Assert.Empty(recovery.ReadRetainedBindings());
                Assert.Empty(cleanup.Swept);
            }
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Lose the artifact acknowledgement, then move the clock before retry.
        //◇   Because:    The original artifact identity and observation must be resubmitted unchanged before
        //◇               completion.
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
            offers.ScriptArtifactAnswers(ScriptedCourse.Unacknowledged(), ScriptedCourse.Accepted());
            Settling(read);
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, Union(),
                new ScriptedOutcomePolicy(), Assessed(), video, new ScriptedWorkFiles(), new ScriptedQualifier(),
                new ScriptedProcessRead(), host);
            ExecutionBinding binding = Binding("exec-01", "activation-01");
            Reached(recovery, Request(binding));
            Assert.Empty(offers.Created[0].Artifacts);
            Reached(recovery, Request(binding));
            Assert.Single(offers.Created[1].Artifacts);
            Assert.Empty(offers.Created[1].Progress);

            Reached(recovery, Request(binding));
            Assert.Equal(2, offers.Created[1].Artifacts.Count);
            Assert.Equal(offers.Created[1].Artifacts[0].ArtifactId, offers.Created[1].Artifacts[1].ArtifactId);
            Assert.Same(offers.Created[1].Artifacts[0].Observed, offers.Created[1].Artifacts[1].Observed);
            JobProgress completion = Assert.Single(offers.Created[1].Progress);
            Assert.Equal(JobStanding.Completed, completion.Standing);
            Assert.Same(offers.Created[1].Artifacts[0].Observed, completion.Observed);
            Assert.Equal(3, host.Reads);
            //◆ BoundInference:
            //◆   From:       One scripted encode request across the retry.
            //◆   Warrants:   The retry resubmitted the retained pair under that request's attempt key.
            //◆   LeavesOpen: Resumption of an actual retained native session.
            var asked = Assert.Single(video.Encodes);
            Assert.Equal(asked.AttemptId, completion.AttemptId);
            Assert.Equal("job-1", asked.Job.JobId);
        }

        //◆ Scope:        Check a refused completion after accepted artifact leaves one canonical pair to resubmit
        //◆               unchanged. The retry asks no second encode and keeps that request's attempt.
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
            offers.ScriptProgressAnswers(ScriptedCourse.Rejected(), ScriptedCourse.Accepted());
            Settling(read);
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, Union(),
                new ScriptedOutcomePolicy(), Assessed(), video, new ScriptedWorkFiles(), new ScriptedQualifier(),
                new ScriptedProcessRead(), host);
            ExecutionBinding binding = Binding("exec-01", "activation-01");
            Reached(recovery, Request(binding));
            Assert.Empty(offers.Created[0].Artifacts);
            ReconcileAnswer refused = recovery.ReconcileExecution(Request(binding), CancellationToken.None);
            Assert.Equal(ReconcileStatus.Refused, refused.Status);
            Assert.Single(offers.Created[1].Artifacts);
            Assert.Single(offers.Created[1].Progress);

            Reached(recovery, Request(binding));
            Assert.Equal(2, offers.Created[1].Artifacts.Count);
            Assert.Equal(offers.Created[1].Artifacts[0].ArtifactId, offers.Created[1].Artifacts[1].ArtifactId);
            Assert.Same(offers.Created[1].Artifacts[0].Observed, offers.Created[1].Artifacts[1].Observed);
            Assert.Equal(2, offers.Created[1].Progress.Count);
            Assert.Same(offers.Created[1].Progress[0].Observed, offers.Created[1].Progress[1].Observed);
            Assert.Equal(offers.Created[1].Progress[0].AttemptId, offers.Created[1].Progress[1].AttemptId);
            Assert.Equal(Assert.Single(video.Encodes).AttemptId, offers.Created[1].Progress[1].AttemptId);
        }

        //◆ Scope:
        //◆   Covers:     Settle the exact prefix a worker leaves when it is lost between its accepted video artifact
        //◆               and its own completion row. A successor with its own process identity and no retained
        //◆               custody must re-authenticate that same output and complete the job on it once.
        //◆   Excludes:   Native process loss, real encoding, a real decode and a no-replace rename. The lost
        //◆               attempt's pass is driven through the ordinary arm here, not interrupted.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Script a successful encode and publication for the successor as well.
        //◇   Because:    The prohibited second payload has to be able to happen for its absence to mean anything. A
        //◇               deferred or refused media answer would hide a re-encode under an unrelated stop.
        [Fact]
        public void ReconcileExecution_VerifiesAndCompletesTheStandingOutputOnce_WhenNoProgressStandsForItsJob()
        {
            string lost;
            QualifiedArtifact standing = PublishedByALostAttempt(4242, "a", out lost);
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var video = new ScriptedVideo();
            var files = new ScriptedWorkFiles();
            var host = new ScriptedHostObservation();
            host.ScriptAdvancing();
            //◆ Precondition: The successor must be able to publish if it wrongly chose to encode.
            video.ScriptEncode(ScriptedVideo.Verified(@"C:\data\exec-01\.video-scratch\job-1-b.mp4",
                new ContentBinding(4096, "sha-256-of-a-second-encode")));
            video.ScriptAnswer(ScriptedVideo.Verified(@"C:\data\exec-01\videos\stands.mp4", standing.Content));
            Settling(read, ArtifactRow(4, standing));
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, Union(),
                new ScriptedOutcomePolicy(), Assessed(), video, files, new ScriptedQualifier(), Successor(), host);

            Reached(recovery, Request(Binding("exec-01", "activation-01")));
            Assert.Equal(Ending(), offers.Created[0].Appends);
            Reached(recovery, Request(Binding("exec-01", "activation-01")));

            //◆ Invariant:    The pass re-authenticates the exact output that stands, at its own accepted path, under
            //◆               this successor's own attempt. It never verifies under the lost attempt's key.
            VideoVerificationRequest asked = Assert.Single(video.Verifications);
            Assert.Equal("job-1", asked.Job.JobId);
            Assert.Equal(standing.RelativePath, asked.OutputRelativePath);
            Assert.False(string.IsNullOrEmpty(asked.AttemptId));
            Assert.NotEqual(lost, asked.AttemptId);
            //◆ Invariant:    One accepted recording keeps one authoritative payload: no second encode, no second
            //◆               scratch and no second publication.
            Assert.Empty(video.Encodes);
            Assert.Empty(files.Scratches);
            Assert.Empty(files.PublishedOutputs);
            //◆ Invariant:    The artifact is retried verbatim, keeping its own key, metadata and original observation.
            QualifiedArtifact retried = Assert.Single(offers.Created[1].Artifacts);
            Assert.Same(standing, retried);
            Assert.Equal(standing.ArtifactId, retried.ArtifactId);
            Assert.Same(standing.Observed, retried.Observed);
            //◆ Invariant:    Exactly one terminal stands, naming the attempt that established completion. It claims
            //◆               no producer identity, carries this pass's own observation, and discloses the recovery in
            //◆               the reason an ordinary completion leaves unset.
            JobProgress terminal = Assert.Single(offers.Created[1].Progress);
            Assert.Equal("job-1", terminal.JobId);
            Assert.Equal(JobStanding.Completed, terminal.Standing);
            Assert.Equal(asked.AttemptId, terminal.AttemptId);
            Assert.NotEqual(lost, terminal.AttemptId);
            Assert.Same(standing, terminal.Output);
            Assert.Null(terminal.Worker);
            Assert.Null(terminal.Encoder);
            Assert.NotNull(terminal.Reason);
            Assert.NotSame(standing.Observed, terminal.Observed);
            Assert.Equal(Ending("artifact:" + standing.RelativePath, "progress:job-1/Completed"),
                offers.Created[1].Appends);
        }

        //◆ Scope:
        //◆   Covers:     The same successor arrangement with the one distinguishing fact removed, so no artifact of
        //◆               its own job stands. Calibrates the encode, scratch and publication probes the case above
        //◆               reads as absences, keeps a successor able to finish unstarted media, and establishes that an
        //◆               ordinary completion carries no reason, which is the recovered terminal's discriminator.
        //◆   Excludes:   The exact request contents, which
        //◆               ReconcileExecution_EncodesAndPublishesAJobWithNoOutputOfItsOwn already owns.
        [Fact]
        public void ReconcileExecution_EncodesAndPublishesThatJobOnce_WhenNoArtifactOfItsOwnJobStands()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var video = new ScriptedVideo();
            var files = new ScriptedWorkFiles();
            var host = new ScriptedHostObservation();
            host.ScriptAdvancing();
            video.ScriptEncode(ScriptedVideo.Verified(@"C:\data\exec-01\.video-scratch\job-1-b.mp4",
                new ContentBinding(2048, "sha-256-of-the-encoded-output")));
            Settling(read);
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, Union(),
                new ScriptedOutcomePolicy(), Assessed(), video, files, new ScriptedQualifier(), Successor(), host);

            Reached(recovery, Request(Binding("exec-01", "activation-01")));
            Reached(recovery, Request(Binding("exec-01", "activation-01")));

            ProcessVideoRequest asked = Assert.Single(video.Encodes);
            Assert.Equal("job-1", asked.Job.JobId);
            Assert.Equal(new[] { "job-1/" + asked.AttemptId }, files.PublishedOutputs);
            Assert.Equal(asked.AttemptId, Assert.Single(files.Scratches));
            Assert.Single(offers.Created[1].Artifacts);
            JobProgress terminal = Assert.Single(offers.Created[1].Progress);
            Assert.Equal(JobStanding.Completed, terminal.Standing);
            Assert.Null(terminal.Reason);
        }

        //◆ Scope:
        //◆   Covers:     The pre-fix history this repair cannot rewrite: two accepted artifacts of one job and no
        //◆               progress. Both are produced by real attempts, so they differ exactly as two live attempts
        //◆               would. The pass must elect neither and encode nothing beside them.
        //◆   Excludes:   Removing, rewriting or re-binding either row, which this owner never does.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Require no verification at all, not merely no completion.
        //◇   Because:    Verifying candidates would itself be a way of choosing one, and a decode of each is part of
        //◇               the cost this refusal exists to avoid.
        [Fact]
        public void ReconcileExecution_ElectsNeitherOutputAndEncodesNothing_WhenTwoArtifactsStandForOneJob()
        {
            string first;
            string second;
            QualifiedArtifact earlier = PublishedByALostAttempt(4242, "a", out first);
            QualifiedArtifact later = PublishedByALostAttempt(5252, "b", out second);
            Assert.NotEqual(first, second);
            Assert.NotEqual(earlier.ArtifactId, later.ArtifactId);
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var video = new ScriptedVideo();
            var files = new ScriptedWorkFiles();
            var host = new ScriptedHostObservation();
            host.ScriptAdvancing();
            video.ScriptEncode(ScriptedVideo.Verified(@"C:\data\exec-01\.video-scratch\job-1-c.mp4",
                new ContentBinding(4096, "sha-256-of-a-third-encode")));
            video.ScriptAnswer(ScriptedVideo.Verified(@"C:\data\exec-01\videos\stands.mp4", earlier.Content));
            Settling(read, ArtifactRow(4, earlier), ArtifactRow(5, later));
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, Union(),
                new ScriptedOutcomePolicy(), Assessed(), video, files, new ScriptedQualifier(), Successor(), host);

            ReconcileAnswer answer = recovery.ReconcileExecution(Request(Binding("exec-01", "activation-01")),
                CancellationToken.None);

            Assert.Equal(ReconcileStatus.Pending, answer.Status);
            Assert.Empty(video.Verifications);
            Assert.Empty(video.Encodes);
            Assert.Empty(files.Scratches);
            Assert.Empty(files.PublishedOutputs);
            //◆ Invariant:    Nothing of this job was appended. The ending this arrangement always authors is the only
            //◆               thing this pass wrote.
            Assert.Empty(offers.Created[0].Artifacts);
            Assert.Empty(offers.Created[0].Progress);
            Assert.Equal(Ending(), offers.Created[0].Appends);
        }

        //◆ Scope:
        //◆   Covers:     One artifact of this job whose every other field is a produced one's, but whose source
        //◆               digest names other frames than the job now selects. The pass must complete nothing on it
        //◆               and encode nothing beside it.
        //◆   Excludes:   Any judgement of which binding is correct, or repair of either.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Change only the source digest on a really produced artifact.
        //◇   Because:    Key, path, bytes, rule and observation stay exactly as a producer wrote them, so the source
        //◇               binding is the only fact that can carry this refusal.
        [Fact]
        public void ReconcileExecution_CompletesNothingAndEncodesNothing_WhenTheStandingArtifactNamesForeignInputs()
        {
            string lost;
            QualifiedArtifact produced = PublishedByALostAttempt(4242, "a", out lost);
            var foreign = new QualifiedArtifact(produced.ArtifactId, produced.JobId, null,
                produced.Representation, produced.QualificationRule, produced.RelativePath, produced.Content,
                "source-digest-of-frames-this-job-does-not-select", produced.Observed);
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var video = new ScriptedVideo();
            var files = new ScriptedWorkFiles();
            var host = new ScriptedHostObservation();
            host.ScriptAdvancing();
            video.ScriptEncode(ScriptedVideo.Verified(@"C:\data\exec-01\.video-scratch\job-1-b.mp4",
                new ContentBinding(4096, "sha-256-of-a-second-encode")));
            video.ScriptAnswer(ScriptedVideo.Verified(@"C:\data\exec-01\videos\stands.mp4", foreign.Content));
            Settling(read, ArtifactRow(4, foreign));
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, Union(),
                new ScriptedOutcomePolicy(), Assessed(), video, files, new ScriptedQualifier(), Successor(), host);

            ReconcileAnswer answer = recovery.ReconcileExecution(Request(Binding("exec-01", "activation-01")),
                CancellationToken.None);

            Assert.Equal(ReconcileStatus.Pending, answer.Status);
            Assert.Empty(video.Verifications);
            Assert.Empty(video.Encodes);
            Assert.Empty(files.Scratches);
            Assert.Empty(files.PublishedOutputs);
            Assert.Empty(offers.Created[0].Artifacts);
            Assert.Empty(offers.Created[0].Progress);
            Assert.Equal(Ending(), offers.Created[0].Appends);
        }

        //◆ Scope:
        //◆   Covers:     The standing output's bytes no longer match the artifact that names them. The recovered arm
        //◆               must inherit the existing mismatch law: no completion, no rebinding and no re-encode.
        //◆   Excludes:   The output-bearing progress variant, which
        //◆               ReconcileExecution_RecordsNoCompletion_WhenThePublishedBytesNoLongerMatchTheAcceptedBinding
        //◆               already owns on its own arrangement.
        [Fact]
        public void ReconcileExecution_RecordsNoCompletionAndReencodesNothing_WhenTheStandingOutputsBytesChanged()
        {
            string lost;
            QualifiedArtifact standing = PublishedByALostAttempt(4242, "a", out lost);
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var video = new ScriptedVideo();
            var files = new ScriptedWorkFiles();
            var host = new ScriptedHostObservation();
            host.ScriptAdvancing();
            video.ScriptEncode(ScriptedVideo.Verified(@"C:\data\exec-01\.video-scratch\job-1-b.mp4",
                new ContentBinding(4096, "sha-256-of-a-second-encode")));
            video.ScriptAnswer(ScriptedVideo.Verified(@"C:\data\exec-01\videos\stands.mp4",
                new ContentBinding(standing.Content.Length, "sha-256-of-other-bytes-now-at-that-name")));
            Settling(read, ArtifactRow(4, standing));
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, Union(),
                new ScriptedOutcomePolicy(), Assessed(), video, files, new ScriptedQualifier(), Successor(), host);

            Reached(recovery, Request(Binding("exec-01", "activation-01")));
            Reached(recovery, Request(Binding("exec-01", "activation-01")));

            //◆ Invariant:    The mismatch is established by an actual verification of that exact path, then refused.
            Assert.Equal(standing.RelativePath, Assert.Single(video.Verifications).OutputRelativePath);
            Assert.Empty(video.Encodes);
            Assert.Empty(files.Scratches);
            Assert.Empty(files.PublishedOutputs);
            Assert.All(offers.Created, course =>
            {
                Assert.Empty(course.Artifacts);
                Assert.Empty(course.Progress);
            });
            Assert.Equal(Ending(), offers.Created[0].Appends);
            Assert.Equal(Ending(), offers.Created[1].Appends);
        }

        //◆ Scope:
        //◆   Covers:     Earlier-worker safety when a predecessor is slow but alive. This owner's pass exclusion is
        //◆               process-local custody, so it cannot see another process's pass; the record's one terminal
        //◆               slot per job is the actual backstop. A predecessor's differing terminal must refuse this
        //◆               pass rather than be overwritten, while the verbatim artifact still converges.
        //◆   Excludes:   Two real processes, real file locking and the record's own key law, which
        //◆               ExecutionFactRecord owns. The scripted Conflict stands for that answer only.
        [Fact]
        public void ReconcileExecution_RefusesAndOverwritesNothing_WhenAnotherWritersTerminalHoldsTheSlot()
        {
            string lost;
            QualifiedArtifact standing = PublishedByALostAttempt(4242, "a", out lost);
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var video = new ScriptedVideo();
            var files = new ScriptedWorkFiles();
            var host = new ScriptedHostObservation();
            host.ScriptAdvancing();
            video.ScriptAnswer(ScriptedVideo.Verified(@"C:\data\exec-01\videos\stands.mp4", standing.Content));
            //◆ BoundInference:
            //◆   From:       Conflict on this job's own terminal slot.
            //◆   Warrants:   A differing terminal of this job already stands, so this pass established no completion
            //◆               and replaced nothing. It does not establish which writer wrote the other one.
            offers.ScriptProgressAnswers(new FactWriteAnswer(FactWriteStatus.Conflict, RecordFault.Invalid, null));
            Settling(read, ArtifactRow(4, standing));
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, Union(),
                new ScriptedOutcomePolicy(), Assessed(), video, files, new ScriptedQualifier(), Successor(), host);

            Reached(recovery, Request(Binding("exec-01", "activation-01")));
            ReconcileAnswer answer = recovery.ReconcileExecution(Request(Binding("exec-01", "activation-01")),
                CancellationToken.None);

            Assert.Equal(ReconcileStatus.Refused, answer.Status);
            Assert.Empty(offers.Created[0].Artifacts);
            Assert.Same(standing, Assert.Single(offers.Created[1].Artifacts));
            Assert.Equal(JobStanding.Completed, Assert.Single(offers.Created[1].Progress).Standing);
            Assert.Empty(video.Encodes);
            Assert.Empty(files.Scratches);
            Assert.Empty(files.PublishedOutputs);
        }

        //◆ Scope:
        //◆   Covers:     Drive one real attempt through the ordinary encode and publish arm and return the exact
        //◆               artifact row it accepted, with the attempt key it used.
        //◆   Excludes:   The successor's own pass, which each case arranges, and any interruption, which this seat
        //◆               cannot perform.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Produce the standing artifact instead of authoring its fields.
        //◇   Because:    Its key, published name, source digest and original observation all come from the
        //◇               producer's own derivations. Hand-written fields would let a case pass against an artifact
        //◇               no attempt could have accepted, and the source binding is one of the facts under test.
        private static QualifiedArtifact PublishedByALostAttempt(int pid, string mark, out string attemptId)
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var video = new ScriptedVideo();
            var files = new ScriptedWorkFiles();
            var host = new ScriptedHostObservation();
            var producer = new ScriptedProcessRead();
            host.ScriptAdvancing();
            producer.ScriptSelf(pid, new DateTimeOffset(2026, 11, 1, 12, 0, 0, TimeSpan.Zero));
            video.ScriptEncode(ScriptedVideo.Verified(
                @"C:\data\exec-01\.video-scratch\job-1-" + mark + ".mp4",
                new ContentBinding(2048, "sha-256-of-the-output-of-attempt-" + mark)));
            Settling(read);
            IRecovery producing = Recovery(offers, new RecoveryCustody(), read, Union(),
                new ScriptedOutcomePolicy(), Assessed(), video, files, new ScriptedQualifier(), producer, host);
            Reached(producing, Request(Binding("exec-01", "activation-01")));
            Reached(producing, Request(Binding("exec-01", "activation-01")));
            //◆ Precondition: This arrangement must really have produced one accepted artifact and its completion, or
            //◆               the cases built on it would assert against nothing.
            QualifiedArtifact accepted = Assert.Single(offers.Created[1].Artifacts);
            Assert.Equal("job-1", accepted.JobId);
            Assert.Equal(JobStanding.Completed, Assert.Single(offers.Created[1].Progress).Standing);
            attemptId = Assert.Single(video.Encodes).AttemptId;
            Assert.Contains(attemptId, accepted.RelativePath);
            return accepted;
        }

        //◆ Scope:        One successor process identity, distinct from every producer identity above, so a recovered
        //◆               attempt key can never coincide with the one that published the bytes.
        private static ScriptedProcessRead Successor()
        {
            var successor = new ScriptedProcessRead();
            successor.ScriptSelf(5151, new DateTimeOffset(2026, 11, 1, 13, 30, 0, TimeSpan.Zero));
            return successor;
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
            recovery.ReconcileExecution(request, CancellationToken.None);
            Assert.Equal(2, offers.Created.Count);
            var course = offers.Created[1];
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

            Assert.Same(course, offers.Created[1]);
            Assert.Equal(2, course.Progress.Count);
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
            recovery.ReconcileExecution(request, CancellationToken.None);
            Assert.Equal(2, offers.Created.Count);
            var course = offers.Created[1];
            JobProgress original = Assert.Single(course.Progress);
            Assert.Equal(JobStanding.Irrecoverable, original.Standing);
            Assert.Equal("original encoder verdict; scratch removal unconfirmed", original.Reason);

            recovery.ReconcileExecution(request, CancellationToken.None);

            Assert.Single(video.Encodes);
            Assert.Equal(2, course.Progress.Count);
            Assert.Same(original, course.Progress[1]);
        }

        //◆ Scope:
        //◆   Covers:     Observe a new recovery ending from the original recorded cause, preserving the authority's
        //◆               proposed terminal basis.
        //◆   Excludes:   Process exit or native effects inferred from writer exclusion.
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
            LifecycleFact asked = Assert.Single(outcomes.PendingCauses);
            Assert.Equal("cause-1", asked.Identity);
            Assert.Equal(LifecycleFactKind.Deadline, asked.Kind);
            LifecycleFact appended = Only(offers.Created[0], LifecycleFactKind.LiveOwnershipEnded);
            Assert.NotEqual("cause-1", appended.Identity);
            Assert.Contains("cause-1", appended.Identity);
            Assert.Equal(LifecycleFactKind.LiveOwnershipEnded, appended.Kind);
            Assert.Equal(BoundaryKind.None, appended.Boundary);
            Assert.Equal(BoundaryObservationKind.None, appended.Observation);
            Assert.Equal(ObservedEffect.None, appended.Effect);
            Assert.Null(appended.Participant);
            Assert.Equal(OwnClosureScope.None, appended.ClosureScope);
            Assert.Equal("admission-1", appended.Command.AdmissionId);
            Assert.Equal("mega-clock-recovery-test", appended.Observed.ClockDomain);
            Assert.Same(proposal, Assert.Single(Proposals(offers.Created[0])));
            Assert.Equal("cause-1", proposal.Basis.FactId);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Provide a context-only cause and a later eligible cause.
        //◇   Because:    Only a cause for which the authority actually proposes a terminal can produce a recovered
        //◇               ending.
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
            Assert.Equal(2, outcomes.PendingCauses.Count);
            Assert.Equal("context-1", outcomes.PendingCauses[0].Identity);
            Assert.Equal("cause-2", outcomes.PendingCauses[1].Identity);
            LifecycleFact appended = Only(offers.Created[0], LifecycleFactKind.LiveOwnershipEnded);
            Assert.Contains("cause-2", appended.Identity);
            Assert.DoesNotContain("context-1", appended.Identity);
            Assert.Same(proposal, Assert.Single(Proposals(offers.Created[0])));
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use a finished prefix with neither an accepted terminal, an eligible recorded cause nor exact
        //◇               host-loss evidence, then add an accepted terminal as control.
        //◇   Because:    Recovery must name the unavailable obligation without fabricating an ending in the first
        //◇               arrangement. The accepted-terminal control can settle.
        [Fact]
        public void ReconcileExecution_AnswersOwedFinalizationAsUnadvanceable_WhenNoCauseOfItsOwnWasRecorded()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var files = new ScriptedWorkFiles();
            Finished(read);
            read.ScriptCommandRows(CommandRows(
                CommandRow(1, Accepted("admission-1", 1, CommandStage.Completed, CommandIntent.EnterText,
                    Session("session-1", 1), ObjectiveResultKind.Failed))), RecordReadStatus.End);
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, Union(),
                new ScriptedOutcomePolicy(), Assessed(), new ScriptedVideo(), files);
            ExecutionBinding binding = Binding("exec-01", "activation-01");
            ReconcileAnswer blocked = recovery.ReconcileExecution(Request(binding), CancellationToken.None);
            Assert.Equal(ReconcileStatus.Unavailable, blocked.Status);
            Assert.Equal(new[] { ReconcilePending.FinalizationOwed }, blocked.Pending);
            Assert.False(blocked.NativeCustodyOwed);
            Assert.Empty(Proposals(offers.Created[0]));
            Assert.Empty(Ended(offers.Created[0]));
            Assert.Empty(offers.Created[0].Appends);
            Assert.Empty(offers.Created[0].Publications);
            Assert.Empty(files.Published);
            Assert.Empty(recovery.ReadRetainedBindings());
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

        //◆ Scope:
        //◆   Covers:     Check the exact recorded host identity is queried and its scripted nonpresence becomes a
        //◆               participant observation.
        //◆   Excludes:   An exit, disconnection, lifecycle boundary or terminal election.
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
            ObserveProcessesRequest asked = Assert.Single(host.Observed);
            ProcessRef subject = Assert.Single(asked.Processes);
            Assert.Equal(777, subject.Pid);
            Assert.Equal(HostBirth, subject.StartTime);
            LifecycleFact appended = Assert.Single(
                Observations(offers.Created[0], BoundaryObservationKind.ProcessNotPresent));
            Assert.Equal(LifecycleFactKind.Participant, appended.Kind);
            Assert.Equal(BoundaryKind.RuntimeHost, appended.Boundary);
            Assert.Equal(BoundaryObservationKind.ProcessNotPresent, appended.Observation);
            Assert.Equal(777, appended.Participant.Pid);
            Assert.Equal(HostBirth, appended.Participant.StartTime);
            Assert.Equal("runtime-host", appended.Participant.Role);
            Assert.Equal("runtime-host", appended.ParticipantId);
            Assert.Equal("mega-clock-host-reader", appended.Observed.ClockDomain);
            Assert.Equal(9100000L, appended.Observed.ReceiptTick);
            Assert.Null(appended.Source);
            Assert.Null(appended.Command);
            Assert.Equal(ObservedEffect.None, appended.Effect);
            Assert.Equal(OwnClosureScope.None, appended.ClosureScope);
            Assert.Null(appended.Session);
            Assert.Empty(Proposals(offers.Created[0]));
            Assert.Contains("exec-01", appended.Identity);
            Assert.DoesNotContain("9100000", appended.Identity);
        }

        //◆ Invariant:    Each eligible predecessor identity is requested once per pass. A durable accepted exit or
        //◆               absence suppresses later requests and stamps for that identity.
        [Fact]
        public void ReconcileExecution_ObservesAPreviousWorkersIdentityOnce_AndNeverObservesItsOwnObservation()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var host = new ScriptedHostObservation();
            var dead = new ParticipantIdentity(5150, WorkerBirth, "shared-video-worker");
            host.ScriptStanding(5150, WorkerBirth, ProcessState.Exited, Occurred(9200000L), Finding(9200000L));
            SettlingWith(read, IdentityRow(3, "worker-identity-1", dead));
            Reached(Recovery(offers, new RecoveryCustody(), read, Union(), new ScriptedOutcomePolicy(),
                Assessed(), new ScriptedVideo(), new ScriptedWorkFiles(), new ScriptedQualifier(),
                new ScriptedProcessRead(), host), Request(Binding("exec-01", "activation-01")));
            ProcessRef subject = Assert.Single(Assert.Single(host.Observed).Processes);
            Assert.Equal(5150, subject.Pid);
            Assert.DoesNotContain(FirstWorkerPid, AskedPids(host));
            LifecycleFact appended = Assert.Single(
                Observations(offers.Created[0], BoundaryObservationKind.ProcessExitObserved));
            Assert.Equal(LifecycleFactKind.Participant, appended.Kind);
            Assert.Equal(BoundaryKind.SharedVideoWorker, appended.Boundary);
            Assert.Equal(5150, appended.Participant.Pid);
            Assert.Equal(WorkerBirth, appended.Participant.StartTime);
            Assert.Equal("shared-video-worker", appended.Participant.Role);
            //◆ BoundInference:
            //◆   From:       The scripted exact predecessor exit.
            //◆   Warrants:   The accepted observation preserves its supplied occurrence and receipt domain without
            //◆               inventing a source tick.
            Assert.Equal(Disposition.Observed, appended.Source.UtcDisposition);
            Assert.Equal(ExitUtc, appended.Source.UtcBefore);
            Assert.Equal(ExitUtc + ExitResolution, appended.Source.UtcAfter);
            Assert.Equal(TimeShape.Interval, appended.Source.Shape);
            Assert.Equal(ExitResolution, appended.Source.Precision);
            Assert.False(appended.Source.SourceKnown);
            Assert.Equal(0L, appended.Source.SourceTick);
            Assert.Equal(9200000L, appended.Observed.ReceiptTick);
            Assert.Equal(appended.Observed.ClockDomain, appended.Source.ClockDomain);
            LifecycleFact mine = Assert.Single(
                Observations(offers.Created[0], BoundaryObservationKind.ProcessIdentityObserved));
            Assert.Equal(FirstWorkerPid, mine.Participant.Pid);
            Assert.Equal(FirstWorkerBirth, mine.Participant.StartTime);

            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Use a fresh worker over the accepted exit plus another predecessor lacking an accepted
            //◇               answer.
            //◇   Because:    Only the latter identity is requested. Its Alive result produces no exit row.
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
            ProcessRef reasked = Assert.Single(Assert.Single(laterHost.Observed).Processes);
            Assert.Equal(FirstWorkerPid, reasked.Pid);
            Assert.Equal(FirstWorkerBirth, reasked.StartTime);
            Assert.DoesNotContain(5150, AskedPids(laterHost));
            Assert.Empty(Deaths(second.Created[0]));
            Assert.Equal(ExitUtc, appended.Source.UtcBefore);
            Assert.Equal(9200000L, appended.Observed.ReceiptTick);
            LifecycleFact theirs = Assert.Single(second.Created[0].RecoveredLifecycles);
            Assert.Equal(BoundaryObservationKind.ProcessIdentityObserved, theirs.Observation);
            Assert.Equal(6200, theirs.Participant.Pid);
            Assert.Equal(FreshBirth, theirs.Participant.StartTime);
            Assert.NotEqual(mine.Identity, theirs.Identity);

            //◆ BoundInference:
            //◆   From:       The host reader reports an exit without an established occurrence.
            //◆   Warrants:   The recovery records exit with occurrence unavailable.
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

        //◆ Scope:        Check Alive, Unknown and a different birth identity produce no fabricated death or boundary.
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
            Assert.Single(video.Encodes);

            var unknown = new RecordCourseOffers();
            var unknownRead = new ScriptedRecordRead();
            unknown.ScriptActivationHost(new ParticipantIdentity(777, HostBirth, "runtime-host"));
            Settling(unknownRead);
            ReconcileAnswer unreadable = Observing(unknown, unknownRead, new ScriptedHostObservation());
            Assert.Empty(Deaths(unknown.Created[0]));
            Assert.Contains("Unknown", unreadable.Reason);

            var misnamed = new RecordCourseOffers();
            var misnamedRead = new ScriptedRecordRead();
            var misnamedHost = new ScriptedHostObservation();
            misnamed.ScriptActivationHost(new ParticipantIdentity(777, HostBirth, "runtime-host"));
            misnamedHost.ScriptMisnamedStanding(777, WorkerBirth, ProcessState.NotPresent);
            Settling(misnamedRead);
            ReconcileAnswer wrong = Observing(misnamed, misnamedRead, misnamedHost);
            Assert.Empty(Deaths(misnamed.Created[0]));
            Assert.Contains("another process identity", wrong.Reason);

            //◆ Scope:        Check unestablished participant observation remains an assessment note while a healthy
            //◆               execution can still settle and publish.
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
            Assert.Empty(settled.Pending);
            Assert.DoesNotContain("still owed", settled.Reason);
            Assert.Contains("participant notes: ", settled.Reason);
            Assert.Contains("Alive", settled.Reason);
            Assert.Contains("reconciled, finalized and published", settled.Reason);
            Assert.Empty(Deaths(settling.Created[0]));
        }

        //◆ Scope:        Check an already finalized execution is not queried again for participant observation and no
        //◆               new gap or row replaces the accepted record.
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
            Assert.Equal(ReconcileStatus.Settled, settled.Status);
            Assert.DoesNotContain("still owed", settled.Reason);

            //◆ Scope:        Observe later settlement of a recording already closed by its own producer.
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

            //◆ BoundInference:
            //◆   From:       An ended host reading.
            //◆   Warrants:   The stop is reported as itself and no participant observation is appended.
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

        //◆ Scope:
        //◆   Covers:     Check the refused worker-identity append prevents scratch and encoder requests. An accepted
        //◆               identity is reused for this execution across jobs and later passes.
        //◆   Excludes:   Ordering identity ahead of opening or reading Record.
        [Fact]
        public void ReconcileExecution_RecordsItsOwnProducerIdentityBeforeNativeMedia_OnceForTheWholeExecution()
        {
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

            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Use two jobs and an advancing clock, then fold the accepted worker identity on a later
            //◇               pass.
            //◇   Because:    The identity is keyed to the worker and execution, so neither job count nor a fresh
            //◇               observation should restamp it.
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
            Assert.Null(mine.Source);
            Assert.Null(mine.Command);
            Assert.Empty(Proposals(offers.Created[0]));
            Assert.Empty(Ended(offers.Created[0]));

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

                Observing(offers, read, host);

                ProcessRef observedHost = Assert.Single(Assert.Single(host.Observed).Processes);
                Assert.Equal(777, observedHost.Pid);
                Assert.Equal(HostBirth, observedHost.StartTime);
                Assert.Empty(Deaths(Assert.Single(offers.Created)));
                Assert.Empty(offers.Created[0].DefinedJobs);
            }
        }

        private static ReconcileAnswer Observing(RecordCourseOffers offers, ScriptedRecordRead read,
            ScriptedHostObservation host)
        {
            return Recovery(offers, new RecoveryCustody(), read, Union(), new ScriptedOutcomePolicy(), Assessed(),
                    new ScriptedVideo(), new ScriptedWorkFiles(), new ScriptedQualifier(),
                    new ScriptedProcessRead(), host)
                .ReconcileExecution(Request(Binding("exec-01", "activation-01")), CancellationToken.None);
        }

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

        private static RecordedCommand LifecycleRow(long sequence, LifecycleFact fact)
        {
            return new RecordedCommand(sequence, CommandFactKind.Lifecycle, null, null, fact, null, null, null,
                null, null, null);
        }

        //◆ Invariant:    The scripted host finding uses a distinct receipt domain from the worker's clock.
        private static ObservationTime Finding(long receiptTick)
        {
            return new ObservationTime("mega-clock-host-reader", false, 0, receiptTick, Disposition.Observed,
                new DateTimeOffset(2026, 11, 1, 13, 0, 0, TimeSpan.Zero),
                new DateTimeOffset(2026, 11, 1, 13, 0, 0, TimeSpan.Zero), TimeShape.Point, TimeSpan.FromTicks(1));
        }

        //◆ Scope:
        //◆   Covers:     Model an observed UTC exit interval with SourceKnown false, no source tick and a separate
        //◆               receipt domain. This fixture supplies the same value for its bracket width and precision.
        //◆   Excludes:   Independently reproducing the real reader's clock-derived precision.
        private static ObservationTime Occurred(long receiptTick)
        {
            return new ObservationTime("mega-clock-host-reader", false, 0, receiptTick, Disposition.Observed,
                ExitUtc, ExitUtc + ExitResolution, TimeShape.Interval, ExitResolution);
        }

        //◆ BoundInference:
        //◆   From:       The fixture supplies no occurrence.
        //◆   Warrants:   UTC is Unavailable and source time remains unestablished.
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

        private const int FirstWorkerPid = 4242;

        private static readonly DateTimeOffset FirstWorkerBirth =
            new DateTimeOffset(2026, 11, 1, 12, 0, 0, TimeSpan.Zero);

        private static readonly DateTimeOffset ExitUtc =
            new DateTimeOffset(2026, 11, 1, 12, 59, 0, TimeSpan.Zero);

        private static readonly TimeSpan ExitResolution = TimeSpan.FromMilliseconds(1);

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

        private static List<int> AskedPids(ScriptedHostObservation host)
        {
            var asked = new List<int>();
            for (int i = 0; i < host.Observed.Count; i++)
                for (int p = 0; p < host.Observed[i].Processes.Length; p++)
                    asked.Add(host.Observed[i].Processes[p].Pid);
            return asked;
        }

        private static List<LifecycleFact> Deaths(ScriptedCourse course)
        {
            var found = Observations(course, BoundaryObservationKind.ProcessExitObserved);
            found.AddRange(Observations(course, BoundaryObservationKind.ProcessNotPresent));
            return found;
        }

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

        private static void Reached(IRecovery recovery, ReconcileRequest request)
        {
            recovery.ReconcileExecution(request, CancellationToken.None);
        }

        //◆ Invariant:    A course whose read cursor close is owed answers blocked on native custody, which only
        //◆               retirement discharges, rather than Busy as for a pass in flight.
        private static void CursorBlocked(ReconcileAnswer answer)
        {
            Assert.True(answer.Status == ReconcileStatus.Unavailable && answer.NativeCustodyOwed,
                "the pass answered " + answer.Status + ", NativeCustodyOwed=" + answer.NativeCustodyOwed + ": "
                    + answer.Reason);
            Assert.Equal(new[] { ReconcilePending.NativeCustodyOwed }, answer.Pending);
        }

        private static IRecovery Recovery(RecordCourseOffers offers, RecoveryCustody custody)
        {
            return Recovery(offers, custody, new ScriptedRecordRead(), new ScriptedWindowUnion());
        }

        private static IRecovery Recovery(RecordCourseOffers offers, RecoveryCustody custody,
            ScriptedRecordRead read, ScriptedWindowUnion union)
        {
            return Recovery(offers, custody, read, union, new ScriptedOutcomePolicy());
        }

        //◆ Scope:
        //◆   Covers:     Supply all required collaborator substitutes. The default process and clock observations
        //◆               remain unestablished. Publication destination is an absent capability. Cases about fold
        //◆               selection supply their own outcome policy.
        //◆   Excludes:   The policy's decision correctness or actual worker observations.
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

        private static IRecovery Recovery(RecordCourseOffers offers, RecoveryCustody custody,
            ScriptedRecordRead read, ScriptedWindowUnion union, ScriptedOutcomePolicy outcomes,
            ScriptedCompleteness completeness, ScriptedVideo video, ScriptedWorkFiles files)
        {
            return Recovery(offers, custody, read, union, outcomes, completeness, video, files,
                new ScriptedQualifier(), new ScriptedProcessRead(), new ScriptedHostObservation());
        }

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

        private static IRecovery Recovery(RecordCourseOffers offers, RecoveryCustody custody,
            ScriptedRecordRead read, ScriptedWindowUnion union, ScriptedCompleteness completeness,
            ScriptedWorkFiles files, ScriptedFrameCleanup cleanup, ScriptedVideoRetirement encoder,
            ScriptedQualificationRetirement qualifier)
        {
            return Recovery(offers, custody, read, union, completeness, files, cleanup, encoder, qualifier,
                TimeProvider.System);
        }

        private static IRecovery Recovery(RecordCourseOffers offers, RecoveryCustody custody,
            ScriptedRecordRead read, ScriptedWindowUnion union, ScriptedCompleteness completeness,
            ScriptedWorkFiles files, ScriptedFrameCleanup cleanup, ScriptedVideoRetirement encoder,
            ScriptedQualificationRetirement qualifier, TimeProvider time)
        {
            Wired(offers, read);
            return new ExecutionRecovery(Root, offers, read, new ScriptedOutcomePolicy(), union, cleanup,
                new ScriptedVideo(), encoder, new ScriptedQualifier(), qualifier, completeness,
                new ScriptedProcessRead(), new ScriptedHostObservation(), files, custody, Destination, time);
        }

        //◆ Scope:        Arrange one published record activated under ReleasedHost, and retirement whose frame sweep
        //◆               the case observes.
        private static IRecovery Concluding(RecordCourseOffers offers, RecoveryCustody custody,
            ScriptedRecordRead read, ScriptedFrameCleanup cleanup, TimeProvider time)
        {
            offers.ScriptActivationHost(ReleasedHost);
            Published(read, 6);
            return Recovery(offers, custody, read, Union(), Assessed(), new ScriptedWorkFiles(), cleanup,
                new ScriptedVideoRetirement(), new ScriptedQualificationRetirement(), time);
        }

        //◆ Scope:        Leave a binding released under ReleasedHost, as a concluding pass's observed close leaves it.
        private static void ReleasedUnder(RecoveryCustody custody, ExecutionBinding binding)
        {
            var course = new ScriptedCourse(ScriptedCourse.Opened(), ScriptedCourse.BothClosed());
            custody.Retain(binding, course, course, course);
            custody.AcceptOpen(binding, course, new RecordOpenAnswer(RecordOpenStatus.Opened, RecordFault.None,
                ScriptedCourse.ActivationFor(binding, ReleasedHost),
                ScriptedCourse.PrefixFor(binding, RecordStream.Commands), null));
            Assert.True(custody.ConfirmRelinquished(binding, course, ScriptedCourse.BothClosed(), null, null, null,
                true));
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Seed the write substitute with the exact accepted terminal from the scripted read prefix.
        //◇   Because:    The finalization check must compare to an independent accepted basis, and no prerequisite is
        //◇               manufactured when the prefix has none.
        private static void Wired(RecordCourseOffers offers, ScriptedRecordRead read)
        {
            TerminalSnapshot latched = read.LatchedTerminal;
            if (latched != null) offers.ScriptAcceptedTerminal(latched.Basis);
        }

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
            return CaptureClosedRow(sequence, windowIds, ImmutableArray<string>.Empty);
        }

        //◆ Invariant:    A closure names only promises this prefix already accepted, so an arrangement's own stills
        //◆               are named here and a gap a later pass appends outside the seal is not.
        private static RecordedEvidence CaptureClosedRow(long sequence, ImmutableArray<string> windowIds,
            ImmutableArray<string> stillIds)
        {
            var closed = new CaptureClosure("capture-01", 1, null, CaptureClosureReason.Ended, windowIds,
                stillIds, ImmutableArray<string>.Empty);
            return new RecordedEvidence(sequence, EvidenceFactKind.CaptureClosed, closed, null, null, null, null,
                null, null, null, null);
        }

        private static RecordedEvidence GapRow(long sequence, GapFact gap)
        {
            return new RecordedEvidence(sequence, EvidenceFactKind.Gap, null, null, null, null, gap, null,
                null, null, null);
        }

        private static GapFact Gap(string identity, EvidenceSourceKind? origin, GapKind kind, MissingExtent extent)
        {
            return new GapFact(identity, "degradation-text", origin, kind, "reason-text", null, null, extent,
                null, null);
        }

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

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Name the approved ending once and prepend it to each expected sequence.
        //◇   Because:    Every Settling prefix latches a terminal and carries no closure or handoff, so
        //◇               that pair is the first thing such a pass appends, before any arm that defers.
        //◇               Spelling the two rows out at each site would bury the rows a case is about.
        private static string[] Ending(params string[] then)
        {
            var rows = new string[then.Length + 2];
            rows[0] = "recording-closed:recovered-recording-closed-exec-01";
            rows[1] = "handoff:recovered-handoff-exec-01";
            for (int i = 0; i < then.Length; i++) rows[i + 2] = then[i];
            return rows;
        }

        //◆ BoundInference:
        //◆   From:       A prefix that already holds this writer's own accepted closure.
        //◆   Warrants:   Only the handoff is authored. The closure arm proves the exact row under its own
        //◆               key and reuses it verbatim rather than appending a second one.
        private static string[] Handed(params string[] then)
        {
            var rows = new string[then.Length + 1];
            rows[0] = "handoff:recovered-handoff-exec-01";
            for (int i = 0; i < then.Length; i++) rows[i + 1] = then[i];
            return rows;
        }

        //◆ Scope:        Arrange an accepted execution prefix ready to settle, with its promised frames and its own
        //◆               durable terminal.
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

        //◆ Invariant:    The video job's encode answers Verified with its binding, so its attempt ends and frees the
        //◆               course's one attempt slot for a still.
        private static ScriptedVideo Encoded()
        {
            var video = new ScriptedVideo();
            video.ScriptEncode(ScriptedVideo.Verified("C:\\data\\exec-01\\.video-scratch\\job-1-a.mp4",
                new ContentBinding(2048, "sha-256-of-the-encoded-output")));
            return video;
        }

        //◆ Scope:        Arrange completed accepted materialization and the payloads it actually names.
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

        private static void Settled(ScriptedRecordRead read)
        {
            Finished(read);
            //◆ Invariant:    Finalization latches the exact Evidence extent the source read discovers.
            read.ScriptFinalized(new FinalizedFact("recovered-finalized-exec-01",
                new TerminalBasis(BasisKind.Lifecycle, "cause-1"),
                ScriptedCourse.PrefixFor(Binding("exec-01", "activation-01"), RecordStream.Evidence),
                EvidenceCompleteness.Complete, ObservedEffect.Unknown, null));
            read.ScriptCommandRows(CommandRows(
                CommandRow(1, Accepted("admission-1", 1, CommandStage.Completed, CommandIntent.EnterText,
                    Session("session-1", 1), ObjectiveResultKind.Failed)),
                LifecycleRow(2, "cause-1", null, Latched("term-1", "cause-1")),
                FinalizedRow(3, "recovered-finalized-exec-01"),
                PublicationRow(4, PublicationScope.Local, PublicationStanding.Verified),
                PublicationRow(5, PublicationScope.Configured, PublicationStanding.Verified)),
                RecordReadStatus.End);
        }

        private static void Published(ScriptedRecordRead read, int visibleRows)
        {
            Published(read, visibleRows, true);
        }

        //◆ Invariant:    A prior world the real Record can hold: its own closure and an exact host loss, then
        //◆               finalization over the Evidence extent it sealed, whose Commands boundary ends at that
        //◆               Finalized row, then local and configured publication under their own identities bound to
        //◆               that boundary and extent. The current Commands prefix runs past the boundary to hold both.
        //◆               No handoff stands, which the Record permits, so a later pass authors that ending row.
        //◆ Invariant:    The origin keeps its first visibleRows Evidence rows: all six when intact, only the window
        //◆               before CaptureClosed when cut back, or none when its Evidence file is gone, which the source
        //◆               read reports as Missing. A cut-back prefix has its own end, sequence and chain digest.
        //◆ Invariant:    Without evidenceSealed the origin never held Evidence. Finalization sealed that lawful
        //◆               absence as Degraded, its capture closure unknown, and both publications name no Evidence.
        private static void Published(ScriptedRecordRead read, int visibleRows, bool evidenceSealed)
        {
            ExecutionBinding binding = Binding("exec-01", "activation-01");
            RecordPrefix sealedEvidence = evidenceSealed
                ? new RecordPrefix(binding, RecordStream.Evidence, "source-01", 6144, 6, "chain-evidence-6")
                : null;
            var finalCommands = new RecordPrefix(binding, RecordStream.Commands, "source-01", 5120, 5,
                "chain-commands-5");
            var commands = new RecordPrefix(binding, RecordStream.Commands, "source-01", 7168, 7,
                "chain-commands-7");
            if (evidenceSealed) Finished(read);
            RecordPrefix visible = visibleRows == 0 ? null : sealedEvidence;
            if (visibleRows == 1)
            {
                visible = new RecordPrefix(binding, RecordStream.Evidence, "source-01", 1024, 1,
                    "chain-evidence-1");
                read.ScriptRows(Rows(WindowRow(1, "window-a", "frame-a", "frame-b")), RecordReadStatus.End);
            }
            var finalized = new FinalizedFact("recovered-finalized-exec-01",
                new TerminalBasis(BasisKind.Lifecycle, "cause-1"), sealedEvidence,
                evidenceSealed ? EvidenceCompleteness.Complete : EvidenceCompleteness.Degraded, ObservedEffect.Unknown,
                null);
            RecordFault fault = visible == null ? RecordFault.Missing : RecordFault.None;
            read.ScriptSources(new SourceRead(RecordReadStatus.Read, fault, commands, visible, finalized,
                finalCommands));
            read.ScriptCommandRows(CommandRows(
                CommandRow(1, Accepted("admission-1", 1, CommandStage.Completed, CommandIntent.EnterText,
                    Session("session-1", 1), ObjectiveResultKind.Failed)),
                LifecycleRow(2, "cause-1", null, Latched("term-1", "cause-1")),
                ClosureRow(3, "recovered-recording-closed-exec-01"),
                HostLossRow(4),
                new RecordedCommand(5, CommandFactKind.Finalized, null, null, null, null, null, null, finalized,
                    null, null),
                PublicationRow(6, "recovered-published-local-exec-01", finalCommands, sealedEvidence,
                    PublicationScope.Local),
                PublicationRow(7, "recovered-published-configured-exec-01", finalCommands, sealedEvidence,
                    PublicationScope.Configured)),
                RecordReadStatus.End);
        }

        //◆ Scope:        Arrange this Recovery's own durable observation that the activation host exited.
        private static RecordedCommand HostLossRow(long sequence)
        {
            var host = new ParticipantIdentity(777, HostBirth, "runtime-host");
            var fact = new LifecycleFact("recovered-host-observed-exec-01", LifecycleFactKind.Participant,
                BoundaryKind.RuntimeHost, BoundaryObservationKind.ProcessExitObserved, ObservedEffect.None,
                TerminalDeliveryStanding.None, host.Role, host, null, Finding(9100000L), null, null,
                OwnClosureScope.None, null, null, 1L);
            return LifecycleRow(sequence, fact);
        }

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

        private static RecordedEvidence DiagnosticsRow(long sequence, string identity, int diagnostics)
        {
            var held = new ResultDiagnostic[diagnostics];
            for (int i = 0; i < diagnostics; i++) held[i] = null;
            var seen = new UnassignedDiagnostics(identity, Session("session-1", 1),
                ImmutableArray.Create(held), DiagnosticsCollection.Observed, diagnostics, 0, 0, true, 1, null);
            return new RecordedEvidence(sequence, EvidenceFactKind.SessionDiagnostics, null, null, null, null,
                null, null, null, null, null, seen);
        }

        private static RecordedEvidence AbsenceRow(long sequence, string frameId, string jobId)
        {
            var absence = new InputAbsence(frameId, "frames/" + frameId + ".jpg", jobId, Disposition.Absent,
                "removed after its own accepted completion", null);
            return new RecordedEvidence(sequence, EvidenceFactKind.InputAbsence, null, null, null, null, null,
                null, null, null, absence);
        }

        private static RecordedEvidence ArtifactRow(long sequence, string artifactId, string jobId,
            string representation, string ruleId, string relativePath)
        {
            var artifact = new QualifiedArtifact(artifactId, jobId, null, representation, ruleId, relativePath,
                PublishedBytes(), "source-digest", null);
            return new RecordedEvidence(sequence, EvidenceFactKind.QualifiedArtifact, null, null, null, null, null,
                null, null, artifact, null);
        }

        //◆ Scope:        Place an exact already-accepted artifact in a read prefix, so a case can re-present one a
        //◆               producer really wrote rather than author its fields.
        private static RecordedEvidence ArtifactRow(long sequence, QualifiedArtifact artifact)
        {
            return new RecordedEvidence(sequence, EvidenceFactKind.QualifiedArtifact, null, null, null, null, null,
                null, null, artifact, null);
        }

        private static RecordedCommand HandoffRow(long sequence, string identity, TerminalBasis terminal,
            ParticipantIdentity host)
        {
            var handoff = new HandoffFact(identity, terminal, ObservedEffect.Observed,
                TerminalDeliveryStanding.Delivered, null, null, RecordFault.Missing, host, null);
            return new RecordedCommand(sequence, CommandFactKind.Handoff, null, null, null, null, null, handoff,
                null, null, null);
        }

        private static RecordedCommand ClosureRow(long sequence, string identity, ObservationTime observed)
        {
            var closure = new RecordingClosure(identity, new TerminalBasis(BasisKind.Lifecycle, "cause-1"),
                observed);
            return new RecordedCommand(sequence, CommandFactKind.RecordingClosed, null, null, null, null, closure,
                null, null, null, null);
        }

        private static RecordedCommand ClosureRow(long sequence, string identity)
        {
            var closure = new RecordingClosure(identity, new TerminalBasis(BasisKind.Lifecycle, "cause-1"), null);
            return new RecordedCommand(sequence, CommandFactKind.RecordingClosed, null, null, null, null, closure,
                null, null, null, null);
        }

        //◆ Invariant:    The scripted prior world has accepted closure, exact finalized source pair and local
        //◆               publication. Only configured standing is owed. The namespace fixture projects the exact
        //◆               Evidence extent from that supplied finalized row.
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

        private static ImmutableArray<RecordedEvidence> Staging(ScriptedRecordRead read)
        {
            return Staging(read, ImmutableArray<StillFact>.Empty, null);
        }

        //◆ Invariant:    Record authenticates each appended row at the previous sequence plus one and seals new
        //◆               window and still promises at CaptureClosed, refusing a closure that names an identity it
        //◆               has not accepted. So this prefix is numbered contiguously from 1 in append order: the
        //◆               promised frames, every supplied still, the closure naming exactly those stills, then the
        //◆               closed job's materialization and payloads, the reclaimed inputs and last, outside the
        //◆               seal, the still gap an earlier recovery pass appended.
        //◆ Invariant:    Only the window's own frames carry an input disposition. A still's frame is its own, so no
        //◆               row claims a frame was both removed with the video's inputs and retained for a still.
        private static ImmutableArray<RecordedEvidence> Staging(ScriptedRecordRead read,
            ImmutableArray<StillFact> stills, string gappedStillId)
        {
            var rows = new RecordedEvidence[8 + stills.Length + (gappedStillId == null ? 0 : 1)];
            long at = 1;
            rows[0] = WindowRow(at++, "window-a", "frame-a", "frame-b");
            for (int i = 0; i < stills.Length; i++) rows[i + 1] = StillRow(at++, stills[i]);
            int next = 1 + stills.Length;
            rows[next] = CaptureClosedRow(at++, ImmutableArray.Create(new[] { "window-a" }), StillIds(stills));
            rows[next + 1] = JobRow(at++, Job("job-1", "window-a"));
            rows[next + 2] = ProgressRow(at++, "job-1", "attempt-1", JobStanding.Completed);
            rows[next + 3] = ArtifactRow(at++, "artifact-1", "job-1", "Mp4", VideoRules.Mp4V1RuleId,
                "videos/job-1.mp4");
            rows[next + 4] = ArtifactRow(at++, "artifact-2", null, "Jpeg", RepresentationRules.JpegV1RuleId,
                "stills/still-1.jpg");
            rows[next + 5] = AbsenceRow(at++, "frame-a", "job-1");
            rows[next + 6] = AbsenceRow(at++, "frame-b", "job-1");
            if (gappedStillId != null) rows[next + 7] = AcceptedStillGapRow(at, gappedStillId);
            ImmutableArray<RecordedEvidence> prefix = ImmutableArray.Create(rows);
            read.ScriptRows(prefix, RecordReadStatus.End);
            read.ScriptCommandRows(CommandRows(
                CommandRow(1, Accepted("admission-1", 1, CommandStage.Completed, CommandIntent.EnterText,
                    Session("session-1", 1), ObjectiveResultKind.Failed)),
                LifecycleRow(2, "cause-1", null, Latched("term-1", "cause-1"))), RecordReadStatus.End);
            return prefix;
        }

        private static RecordedEvidence StillRow(long sequence, string stillId, string frameId)
        {
            return StillRow(sequence, Still(stillId, frameId));
        }

        private static RecordedEvidence StillRow(long sequence, StillFact still)
        {
            return new RecordedEvidence(sequence, EvidenceFactKind.Still, null, null, still, null, null, null,
                null, null, null);
        }

        //◆ Invariant:    A verification still carries its own captured frame, not one of a window's promised frames.
        private static StillFact Still(string stillId, string frameId)
        {
            return new StillFact(stillId, null, null, Frame(frameId));
        }

        private static ImmutableArray<StillFact> Stills(params StillFact[] stills)
        {
            return ImmutableArray.Create(stills);
        }

        private static string[] Ids(ImmutableArray<string> identities)
        {
            var found = new string[identities.Length];
            for (int i = 0; i < identities.Length; i++) found[i] = identities[i];
            return found;
        }

        private static ImmutableArray<string> StillIds(ImmutableArray<StillFact> stills)
        {
            var ids = new string[stills.Length];
            for (int i = 0; i < stills.Length; i++) ids[i] = stills[i].StillId;
            return ImmutableArray.Create(ids);
        }

        private static long[] Sequences(ImmutableArray<RecordedEvidence> rows)
        {
            var found = new long[rows.Length];
            for (int i = 0; i < rows.Length; i++) found[i] = rows[i].Sequence;
            return found;
        }

        private static long[] Ordinals(int count)
        {
            var expected = new long[count];
            for (int i = 0; i < count; i++) expected[i] = i + 1;
            return expected;
        }

        private static CaptureClosure Closure(ImmutableArray<RecordedEvidence> rows)
        {
            for (int i = 0; i < rows.Length; i++)
                if (rows[i].Kind == EvidenceFactKind.CaptureClosed) return rows[i].CaptureClosed;
            return null;
        }

        //◆ Scope:
        //◆   Covers:     Re-present the still gap an earlier pass durably accepted, with that pass's own earlier
        //◆               coordinate in the clock domain this pass reads.
        //◆   Excludes:   Record's own payload comparison of the fixed identity.
        private static RecordedEvidence AcceptedStillGapRow(long sequence, string stillId)
        {
            DateTimeOffset earlier = new DateTimeOffset(2026, 11, 1, 11, 59, 0, TimeSpan.Zero);
            var observed = new ObservationTime("mega-clock-recovery-test", false, 0, 6000000L,
                Disposition.Observed, earlier, earlier, TimeShape.Point, TimeSpan.FromTicks(1));
            return GapRow(sequence, new GapFact("recovered-still-" + stillId, "VerificationStills",
                EvidenceSourceKind.VerificationStills, GapKind.Truncated, "Refused: truncated bytes", null, null,
                null, null, observed));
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

        private static RecordedCommand PublicationRow(long sequence, string identity, RecordPrefix commands,
            RecordPrefix evidence, PublicationScope scope)
        {
            var publication = new PublicationFact(identity, commands, evidence, scope, Destination,
                PublicationStanding.Verified, "its own recorded standing", null);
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

        private static RecordedCommand CommandRow(long sequence, CommandFact fact)
        {
            CommandFactKind kind = fact.Stage == CommandStage.Uncertain ? CommandFactKind.Uncertainty
                : fact.Result != null ? CommandFactKind.Result : CommandFactKind.Admission;
            return new RecordedCommand(sequence, kind, null, fact, null, null, null, null, null, null, null);
        }

        private static RecordedCommand LifecycleRow(long sequence, string identity, CommandReference named,
            TerminalSnapshot terminal)
        {
            var fact = new LifecycleFact(identity, LifecycleFactKind.Deadline, BoundaryKind.None,
                BoundaryObservationKind.None, ObservedEffect.None, TerminalDeliveryStanding.None, null, null,
                named, null, null, null, OwnClosureScope.None, null, null, 1L);
            return new RecordedCommand(sequence, CommandFactKind.Lifecycle, null, null, fact, terminal, null, null,
                null, null, null);
        }

        //◆ Invariant:    The scripted accepted terminal binds the original elected cause rather than the later
        //◆               recovered ending.
        private static TerminalSnapshot Latched(string identity, string cause)
        {
            return new TerminalSnapshot(identity, TerminalOutcome.Failed, 1L, 1L, null,
                new TerminalBasis(BasisKind.Lifecycle, cause));
        }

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

        //◆ BoundInference:
        //◆   From:       The admitted command has no later outcome observation.
        //◆   Warrants:   Its coverage stays unestablished.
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
            return new ReconcileRequest(binding, null, Healthy());
        }

        private static ReconcileRequest Request(ExecutionBinding binding, ParticipantIdentity discoveredHost)
        {
            return new ReconcileRequest(binding, discoveredHost, Healthy());
        }

        private static MonotonicCut Cut(AdvanceableRecoveryClock clock)
        {
            return new MonotonicCut(clock.GetTimestamp(), RetirementCut);
        }

        //◆ Invariant:    The worker's retirement budget, so a case's cut ends where a real retirement call's does.
        private static readonly TimeSpan RetirementCut = TimeSpan.FromSeconds(10);

        private static readonly ParticipantIdentity ReleasedHost =
            new ParticipantIdentity(777, HostBirth, "runtime-host");

        private static readonly ParticipantIdentity LaterHost =
            new ParticipantIdentity(888, FreshBirth, "runtime-host");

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

        private static readonly MonotonicCut Lapsed = new MonotonicCut(0, TimeSpan.Zero);
    }
}
