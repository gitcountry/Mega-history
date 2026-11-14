//◆ Scope: Checks real later-writer job rebuild, publication and confirmed release of record custody.
using System;
using System.Collections.Immutable;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Threading;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecution.Settles_ExecutionObligations;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.TestExecutionReview.Serves_ReviewReads;
using Xunit;
namespace Mega.Tests.CooperationGuarantees
{
    //◆ Scope:
    //◆   Covers:     The later writer acquires the departed producer's record, folds the accepted pair and persists
    //◆               Job rows from the production window union. Rebuild alone returns a named Pending obligation.
    //◆   Excludes:   Media and publication from the rebuild-only cases.
    //◆ Scope:
    //◆   Covers:     Publishing cases use real Record, union, assessor, WorkFiles and no-replace publication with
    //◆               controlled scratch bytes.
    //◆   Excludes:   Native encode in the controlled scratch cases. The held verification case runs the real
    //◆               video box and its retirement with controlled host readings.
    public sealed class RecoveryRebuildsRecordJobsCooperationTest
    {
        private const string WindowId = "window-recovered-1";
        private const string OverlappedId = "window-recovered-2";
        private const string ProfileDigest = "profile-digest-coop";
        private const string Cause = "deadline-recovered-1";
        private const string HeldFrameId = "frame-held-recovered-1";
        private const string HeldFramePath = "frames/held-recovered-1.jpg";
        private const int HeldPasses = 4;
        private const int ReleasedPasses = 3;
        private const string StillId = "still-recovered-1";
        private const string StillPath = "frames/still-recovered-1.jpg";
        private const int TurnRounds = 12;
        private static readonly TimeSpan PassCeiling = TimeSpan.FromMinutes(2);

        //◆ Invariant:    A retry of the rebuild must converge on one persisted Job per derived job, with no duplicate
        //◆               append.
        [Fact]
        public void Recovery_RebuildsTheClosedCapturesJobsAsPersistedRecordRows_AndReleasesItsCourses()
        {
            new ReadSelectionRecordCourse("RecoveryRebuildsRecordJobs").Run(course =>
            {
                ExecutionFactsOffer facts = course.Records();
                WriteClosedCapture(course, facts, Overlapping(course, WindowId, 100L, 600L));

                IRecovery recovery = Worker(course, facts);
                Owed(recovery, course, facts);
                VideoJob[] persisted = PersistedJobs(course, facts);
                Assert.Single(persisted);
                Assert.Equal(new[] { WindowId }, Names(persisted[0].WindowIds));

                OwedWithMedia(recovery, course, facts);
                Assert.Equal(JobIds(persisted), JobIds(PersistedJobs(course, facts)));

                Assert.Equal(ReconcileStatus.Settled,
                    recovery.Retire(course.Cut(), CancellationToken.None).Status);
                Assert.Empty(recovery.ReadRetainedBindings());
            });
        }

        //◆ Invariant:    The two overlapping windows in the same domain form one job covering both.
        [Fact]
        public void Recovery_PersistsOneClosedJobRow_ForTwoOverlappingAcceptedWindows()
        {
            new ReadSelectionRecordCourse("RecoveryUnionsOverlappingWindows").Run(course =>
            {
                ExecutionFactsOffer facts = course.Records();
                WriteClosedCapture(course, facts, Overlapping(course, WindowId, 100L, 600L),
                    Overlapping(course, OverlappedId, 250L, 500L));

                IRecovery recovery = Worker(course, facts);
                Owed(recovery, course, facts);

                VideoJob[] persisted = PersistedJobs(course, facts);
                Assert.Single(persisted);
                string[] covered = Names(persisted[0].WindowIds);
                Assert.Equal(2, covered.Length);
                Assert.Contains(WindowId, covered);
                Assert.Contains(OverlappedId, covered);

                Assert.Equal(ReconcileStatus.Settled,
                    recovery.Retire(course.Cut(), CancellationToken.None).Status);
            });
        }

        //◆ Invariant:    No closed window set means no persisted recovery Job.
        [Fact]
        public void Recovery_PersistsNoJobRow_WhenTheRealCaptureWasNeverClosed()
        {
            new ReadSelectionRecordCourse("RecoveryLeavesUnclosedCapture").Run(course =>
            {
                ExecutionFactsOffer facts = course.Records();
                WriteWindowWithoutClosing(course, facts, Overlapping(course, WindowId, 100L, 600L));

                IRecovery recovery = Worker(course, facts);
                Owed(recovery, course, facts);

                Assert.Empty(PersistedJobs(course, facts));
                Assert.Equal(ReconcileStatus.Settled,
                    recovery.Retire(course.Cut(), CancellationToken.None).Status);
            });
        }

        //◇ CiteReliedOnFact:
        //◇   Source:     Fixture declaration.
        //◇   Fact:       The prior producer is absent. The record and takeover remain real.
        [Fact]
        public void Recovery_InterruptsAndRebuildsAcceptedVideo_WhenTheExactHostIsAbsentWithoutADurableFailure()
        {
            new ReadSelectionRecordCourse("RecoveryClosesLostCapture").Run(course =>
            {
                ExecutionFactsOffer facts = course.Records();
                Windows(course, facts, new[] { Overlapping(course, WindowId, 100L, 600L) }, false);
                ParticipantIdentity host = course.Activation().Host;
                var absence = new LifecycleFact("recovered-host-observed-" + course.Binding.ExecutionId,
                    LifecycleFactKind.Participant, BoundaryKind.RuntimeHost, BoundaryObservationKind.ProcessNotPresent,
                    ObservedEffect.None, TerminalDeliveryStanding.None, "runtime-host", host, null,
                    course.Observed(800L), null, null, OwnClosureScope.None, null, null, 1L);
                Committed("host absence", facts.Commands.RecordLifecycle(absence, null, course.Cut(),
                    CancellationToken.None));
                Departed(course, facts);
                Assert.DoesNotContain(PersistedRows(course, facts), row => row.CaptureClosed != null);
                Assert.Empty(PersistedJobs(course, facts));

                IRecovery recovery = Worker(course, facts);
                Owed(recovery, course, facts);
                //◆ BoundInference:
                //◆   From:       The pass that closes this lost capture.
                //◆   Warrants:   It reached a releasable branch over its own durable ending, so it returns
                //◆               the record course on that pass and the following passes reacquire it.
                Relinquished(recovery, course, facts);
                OwedWithMedia(recovery, course, facts);
                OwedWithMedia(recovery, course, facts);
                RecordedEvidence closed = Assert.Single(PersistedRows(course, facts)
                    .FindAll(row => row.CaptureClosed != null));
                Assert.Equal(CaptureClosureReason.LostOwner, closed.CaptureClosed.Reason);
                Assert.Null(closed.CaptureClosed.AdmissionMark);
                Assert.Null(closed.CaptureClosed.SourceCutoff);
                Assert.Equal(new[] { WindowId }, Names(closed.CaptureClosed.WindowIds));
                VideoJob job = Assert.Single(PersistedJobs(course, facts));
                Assert.Equal(new[] { WindowId }, Names(job.WindowIds));
                RecordedCommand terminal = Assert.Single(Array.FindAll(PersistedCommands(course, facts), row => row.Terminal != null));
                Assert.Equal(TerminalOutcome.Interrupted, terminal.Terminal.Outcome);
                Assert.Equal(LifecycleFactKind.LiveOwnershipEnded, terminal.Lifecycle.Kind);
                Assert.Null(terminal.Lifecycle.Command);
                Assert.Equal(ReconcileStatus.Settled, recovery.Retire(course.Cut(), CancellationToken.None).Status);
            });
        }

        [Fact]
        public void Recovery_LeavesFinalizationPending_WhenItFirstObservesHostLossAfterCaptureClosed()
        {
            new ReadSelectionRecordCourse("RecoveryRetriesExactHostLoss").Run(course =>
            {
                ExecutionFactsOffer facts = course.Records();
                Windows(course, facts, Array.Empty<WindowFact>(), false);
                Committed("close capture", facts.Capture.CloseCapture(
                    new CaptureClosure("closed-before-loss", 1L, course.Observed(700L), CaptureClosureReason.Ended,
                        ImmutableArray<string>.Empty, ImmutableArray<string>.Empty, ImmutableArray<string>.Empty),
                    course.Cut(), CancellationToken.None));
                Departed(course, facts);

                IRecovery recovery = Spine(course, facts, new UnstartedEncoder());
                ReconcileAnswer first = Reconciled(recovery, course, ReconcileStatus.Pending);
                Assert.Contains(ReconcilePending.FinalizationOwed, first.Pending);
                RecordedCommand[] observed = PersistedCommands(course, facts);
                Assert.DoesNotContain(observed, row => row.Terminal != null);
                LifecycleFact loss = Assert.Single(Array.FindAll(observed, row => row.Lifecycle != null
                    && row.Lifecycle.Boundary == BoundaryKind.RuntimeHost)).Lifecycle;
                Assert.Equal(BoundaryObservationKind.ProcessNotPresent, loss.Observation);
                Assert.Equal(course.Activation().Host.Pid, loss.Participant.Pid);
                Assert.Equal(course.Activation().Host.StartTime, loss.Participant.StartTime);
                Owed(recovery, course, facts);
                RecordedCommand terminal = Assert.Single(Array.FindAll(PersistedCommands(course, facts),
                    row => row.Terminal != null));
                Assert.Equal(TerminalOutcome.Interrupted, terminal.Terminal.Outcome);
                Assert.Equal(ReconcileStatus.Settled, recovery.Retire(course.Cut(), CancellationToken.None).Status);
            });
        }

        [Fact]
        public void Recovery_ResumesTheRealHeldPublishedVerificationWithoutReencoding()
        {
            new ReadSelectionRecordCourse("HeldPublishedVerification").Run(course =>
                QueuedVideoMedia.Run(course, 16 * 1024 * 1024, media =>
            {
                ExecutionFactsOffer facts = course.Records();
                RecordOpenAnswer opened = course.Open(facts);
                Assert.Equal(RecordOpenStatus.Opened, opened.Status);
                Committed("activate", facts.Commands.Activate(media.Activation(course.Binding), course.Cut(),
                    CancellationToken.None));
                const string admission = "admission-published-verify";
                const string windowId = "window-published-verify";
                Committed("admit", facts.Commands.Admit(course.Admission(admission, 1L, BrowserReadKind.TableRow),
                    course.Cut(), CancellationToken.None).Write);
                WindowFact window = media.Window(windowId,
                    new CommandReference(course.Binding.ExecutionId, admission, 1L));
                Committed("window", facts.Capture.RecordWindow(window, course.Cut(), CancellationToken.None));
                Committed("capture close", facts.Capture.CloseCapture(course.Closure("cc-published-verify", windowId),
                    course.Cut(), CancellationToken.None));
                LifecycleFact ending = course.BoundaryCause(Cause);
                var terminal = new TerminalProposal(TerminalOutcome.Failed, 1L, ending.Observed,
                    new TerminalBasis(BasisKind.Lifecycle, ending.Identity));
                Committed("terminal", facts.Commands.RecordLifecycle(ending, terminal, course.Cut(),
                    CancellationToken.None));
                Departed(course, facts);

                var observed = new HoldsPublishedVerification(course, media.Processing);
                IRecovery recovery = Spine(course, facts, observed, media.Retirement);
                ReconcileAnswer retired = null;
                try
                {
                    MonotonicCut cut = PassedUntil(recovery, course, () => observed.VerifyCalls > 0,
                        () => new MonotonicCut(course.Clock.GetTimestamp(), TimeSpan.FromSeconds(20)));
                    Assert.NotNull(observed.Expected);
                    Assert.Equal(1, observed.VerifyCalls);
                    Assert.Equal(VideoPendingReason.NativeTail, observed.HeldAnswer.Pending);
                    Assert.Equal(cut, observed.First.Cut);

                    RecordedEvidenceRead before = ReadAcceptedEvidence(course, facts);
                    Assert.DoesNotContain(before.Rows, row => row.Artifact != null
                        || (row.JobProgress != null && row.JobProgress.Standing == JobStanding.Completed));
                    PassedUntil(recovery, course, () => Completed(ReadAcceptedEvidence(course, facts)), course.Cut);
                    //◆ BoundInference:
                    //◆   From:       One Verified encode answer delivered through the seam across the whole case.
                    //◆   Warrants:   Recovery completed one encode and reused it for the held and the resumed
                    //◆               verification.
                    //◆   LeavesOpen: A native encode that ran without delivering Verified; the loaded and shipping
                    //◆               witnesses keep native work.
                    Assert.Equal(1, observed.VerifiedEncodes);
                    Assert.True(observed.VerifyCalls > 1, "the held verification was never asked again");
                    Assert.Equal(observed.First.AttemptId, observed.Resumed.AttemptId);
                    Assert.Equal(observed.First.Job.JobId, observed.Resumed.Job.JobId);
                    Assert.Equal(observed.First.OutputRelativePath, observed.Resumed.OutputRelativePath);
                    Assert.Equal(VideoProcessingStatus.Verified, observed.ResumedAnswer.Status);

                    RecordedEvidenceRead after = ReadAcceptedEvidence(course, facts);
                    RecordedEvidence artifact = Assert.Single(after.Rows, row => row.Artifact != null);
                    RecordedEvidence completed = Assert.Single(after.Rows, row => row.JobProgress != null
                        && row.JobProgress.Standing == JobStanding.Completed);
                    Assert.Equal(observed.First.OutputRelativePath, artifact.Artifact.RelativePath);
                    Assert.Equal(observed.Expected.Length, artifact.Artifact.Content.Length);
                    Assert.Equal(observed.Expected.Sha256, artifact.Artifact.Content.Sha256);
                    Assert.Equal(artifact.Artifact.ArtifactId, completed.JobProgress.Output.ArtifactId);
                    Assert.Equal(observed.First.AttemptId, completed.JobProgress.AttemptId);
                }
                finally { retired = recovery.Retire(course.Cut(), CancellationToken.None); }
                Assert.Equal(ReconcileStatus.Settled, retired.Status);
                Assert.False(retired.NativeCustodyOwed);
                Assert.Empty(recovery.ReadRetainedBindings());
            }, course.RootPath));
        }

        private static RecordedEvidenceRead ReadAcceptedEvidence(ReadSelectionRecordCourse course,
            ExecutionFactsOffer facts)
        {
            RecordedEvidenceRead read = QueuedVideoMedia.ReadEvidence(course, facts);
            Assert.Equal(RecordReadStatus.Read, read.SourceStatus);
            Assert.Equal(RecordReadStatus.Read, read.OpenStatus);
            Assert.Equal(RecordReadStatus.End, read.EndStatus);
            Assert.Equal(ReaderCloseStatus.Retired, read.CloseStatus);
            return read;
        }

        private static bool Completed(RecordedEvidenceRead read)
        {
            foreach (RecordedEvidence row in read.Rows)
                if (row.JobProgress != null && row.JobProgress.Standing == JobStanding.Completed) return true;
            return false;
        }

        //◆ Duty:
        //◆   Actor:      The case, as the caller that recovery answers one pass at a time.
        //◆   Do:         Run passes, each on its own fresh cut, until the case's condition holds, and return the last
        //◆               pass's cut. A real-time ceiling turns a course that never gets there into a failed case rather
        //◆               than a hung run.
        private static MonotonicCut PassedUntil(IRecovery recovery, ReadSelectionRecordCourse course,
            Func<bool> reached, Func<MonotonicCut> cutOf)
        {
            System.Diagnostics.Stopwatch watch = System.Diagnostics.Stopwatch.StartNew();
            while (true)
            {
                MonotonicCut cut = cutOf();
                ReconcileAnswer answer = recovery.ReconcileExecution(new ReconcileRequest(course.Binding, null, cut),
                    CancellationToken.None);
                if (reached()) return cut;
                Assert.True(watch.Elapsed < PassCeiling, "the condition did not hold within the case's ceiling; the"
                    + " last pass answered " + answer.Status + "/" + Pending(answer) + ": " + answer.Reason);
                Thread.Sleep(10);
            }
        }


        private static void WriteClosedCapture(ReadSelectionRecordCourse course, ExecutionFactsOffer facts,
            params WindowFact[] windows)
        {
            WriteClosedCaptureWith(course, facts, null, windows);
        }

        private static void WriteClosedCaptureWith(ReadSelectionRecordCourse course, ExecutionFactsOffer facts,
            StillFact still, params WindowFact[] windows)
        {
            Windows(course, facts, windows);
            if (still != null)
                Committed("still", facts.Capture.RecordStill(still, course.Cut(), CancellationToken.None));
            var named = new string[windows.Length];
            for (int at = 0; at < windows.Length; at++) named[at] = windows[at].WindowId;
            Committed("close capture", facts.Capture.CloseCapture(
                new CaptureClosure("cc-recovered-1", 1L, course.Observed(700L), CaptureClosureReason.Deadline,
                    ImmutableArray.Create(named),
                    still == null ? ImmutableArray<string>.Empty : ImmutableArray.Create(still.StillId),
                    ImmutableArray<string>.Empty),
                course.Cut(), CancellationToken.None));
            Departed(course, facts);
        }

        private static void WriteWindowWithoutClosing(ReadSelectionRecordCourse course, ExecutionFactsOffer facts,
            params WindowFact[] windows)
        {
            Windows(course, facts, windows);
            Departed(course, facts);
        }

        private static void Windows(ReadSelectionRecordCourse course, ExecutionFactsOffer facts,
            WindowFact[] windows, bool recordCause = true)
        {
            RecordOpenAnswer opened = course.Open(facts);
            Assert.True(opened.Status == RecordOpenStatus.Opened,
                "the public course open answered " + opened.Status + "/" + opened.Fault);
            Committed("activate", facts.Commands.Activate(
                course.Activation(course.VideoObligation(TriggerClass.ExecutionTimeout)), course.Cut(),
                CancellationToken.None));
            if (recordCause)
                Committed("lifecycle", facts.Commands.RecordLifecycle(course.BoundaryCause(Cause), null, course.Cut(),
                    CancellationToken.None));
            for (int at = 0; at < windows.Length; at++)
                Committed("window " + windows[at].WindowId,
                    facts.Capture.RecordWindow(windows[at], course.Cut(), CancellationToken.None));
        }

        private static WindowFact Overlapping(ReadSelectionRecordCourse course, string windowId, long from,
            long to)
        {
            return Overlapping(course, windowId, from, to, ImmutableArray<FrameReference>.Empty);
        }

        private static WindowFact Overlapping(ReadSelectionRecordCourse course, string windowId, long from,
            long to, ImmutableArray<FrameReference> frames)
        {
            return new WindowFact(windowId, null, TriggerClass.ExecutionTimeout,
                course.VideoObligation(TriggerClass.ExecutionTimeout), ProfileDigest, course.Observed(from),
                course.Observed(to), false, course.Observed(from), frames,
                ImmutableArray<MissingExtent>.Empty, Cause);
        }

        //◆ Precondition: Release producer exclusion and handles before the later writer can acquire the record.
        private static void Departed(ReadSelectionRecordCourse course, ExecutionFactsOffer facts)
        {
            RecordCloseAnswer closed = facts.Control.Close(course.Cut(), CancellationToken.None);
            Assert.True(closed.CommandsClosed && closed.EvidenceClosed,
                "the live producer did not release both streams, so recovery could not become the later writer: "
                    + closed.Fault);
        }

        //◆ Invariant:    Recovery preserves the original cause and records one new ownership-end observation. The
        //◆               policy latches a terminal on the original basis.
        [Fact]
        public void Recovery_RecordsItsOwnOwnershipEnd_WithoutRewritingTheRealOriginalCause()
        {
            new ReadSelectionRecordCourse("RecoveryTakesOverOwnership").Run(course =>
            {
                ExecutionFactsOffer facts = course.Records();
                WriteClosedCapture(course, facts, Overlapping(course, WindowId, 100L, 600L));
                IRecovery recovery = Worker(course, facts);
                Owed(recovery, course, facts);

                RecordedCommand[] rows = PersistedCommands(course, facts);
                RecordedCommand original = null;
                RecordedCommand ended = null;
                for (int at = 0; at < rows.Length; at++)
                {
                    if (rows[at].Lifecycle == null) continue;
                    if (string.Equals(rows[at].Lifecycle.Identity, Cause)) original = rows[at];
                    else if (rows[at].Lifecycle.Kind == LifecycleFactKind.LiveOwnershipEnded) ended = rows[at];
                }
                Assert.NotNull(original);
                Assert.Equal(LifecycleFactKind.Deadline, original.Lifecycle.Kind);
                Assert.Null(original.Terminal);
                Assert.NotNull(ended);
                Assert.NotEqual(Cause, ended.Lifecycle.Identity);
                Assert.Contains(Cause, ended.Lifecycle.Identity);
                Assert.Equal(BoundaryKind.None, ended.Lifecycle.Boundary);
                Assert.Equal(BoundaryObservationKind.None, ended.Lifecycle.Observation);
                Assert.Equal(ObservedEffect.None, ended.Lifecycle.Effect);
                Assert.NotNull(ended.Terminal);
                Assert.Equal(Cause, ended.Terminal.Basis.FactId);

                //◆ Invariant:    The accepted terminal fences the outcome, so the next pass appends no new
                //◆               ownership-end row.
                OwedWithMedia(recovery, course, facts);
                RecordedCommand[] retried = PersistedCommands(course, facts);
                RecordedCommand latched = Assert.Single(Array.FindAll(retried, row => row.Terminal != null));
                Assert.Equal(ended.Lifecycle.Identity, latched.Lifecycle.Identity);
                Assert.Equal(Cause, latched.Terminal.Basis.FactId);
                Assert.Equal(LifecycleFactKind.Deadline, Assert.Single(Array.FindAll(retried,
                    row => row.Lifecycle != null && string.Equals(row.Lifecycle.Identity, Cause))).Lifecycle.Kind);
                //◆ BoundInference:
                //◆   From:       Every row this later pass appended, each classified by its own kind.
                //◆   Warrants:   One recording closure and one handoff, both on the original cause; the handoff names
                //◆               the accepted activation’s host. Every other appended row is an inert participant
                //◆               observation, and none carries a new terminal.
                int closures = 0;
                int handoffs = 0;
                for (int at = rows.Length; at < retried.Length; at++)
                {
                    RecordedCommand added = retried[at];
                    Assert.Null(added.Terminal);
                    if (added.RecordingClosed != null)
                    {
                        closures++;
                        Assert.Equal(Cause, added.RecordingClosed.Terminal.FactId);
                        continue;
                    }
                    if (added.Handoff != null)
                    {
                        handoffs++;
                        Assert.Equal(Cause, added.Handoff.Terminal.FactId);
                        Assert.Equal(course.Activation().Host.Pid, added.Handoff.Host.Pid);
                        Assert.Equal(course.Activation().Host.StartTime, added.Handoff.Host.StartTime);
                        continue;
                    }
                    Assert.NotNull(added.Lifecycle);
                    Assert.Equal(LifecycleFactKind.Participant, added.Lifecycle.Kind);
                }
                Assert.Equal(1, closures);
                Assert.Equal(1, handoffs);
                OwedWithMedia(recovery, course, facts);
                Assert.Equal(retried.Length, PersistedCommands(course, facts).Length);

                Assert.Equal(ReconcileStatus.Settled,
                    recovery.Retire(course.Cut(), CancellationToken.None).Status);
            });
        }

        //◆ Scope:        Recovery gives the controlled producer a contained scratch locator, publishes without
        //◆               replacement and binds Completed to the accepted artifact.
        [Fact]
        public void Recovery_EncodesAndPublishesItsOwnJob_ThroughTheRealRecordAndFiles()
        {
            new ReadSelectionRecordCourse("RecoveryPublishesEncodedJob").Run(course =>
            {
                ExecutionFactsOffer facts = course.Records();
                WriteClosedCapture(course, facts, Overlapping(course, WindowId, 100L, 600L));
                var encoder = new ControlledEncoder(new byte[] { 7, 7, 7, 7, 7, 7, 7, 7 });
                IRecovery recovery = Spine(course, facts, encoder);

                //◆ Precondition: Fold the accepted terminal write again before starting media work.
                Reconciled(recovery, course, ReconcileStatus.Pending);
                Assert.Empty(encoder.Wrote);
                RecordedCommand accepted = Assert.Single(Array.FindAll(PersistedCommands(course, facts),
                    row => row.Terminal != null));
                Assert.Equal(Cause, accepted.Terminal.Basis.FactId);
                Reconciled(recovery, course, ReconcileStatus.Pending);
                string scratch = Assert.Single(encoder.Wrote);
                Assert.StartsWith(course.OwnedRoot, scratch, StringComparison.OrdinalIgnoreCase);
                //◆ Precondition: Apply the encode answer on the pass after the one that asked for it once it had
                //◆               given its course back.
                Reconciled(recovery, course, ReconcileStatus.Pending);
                Assert.Single(encoder.Wrote);
                Assert.False(File.Exists(scratch), "the no-replace publication must have moved the scratch");

                ContentBinding produced = ControlledEncoder.Binding(new byte[] { 7, 7, 7, 7, 7, 7, 7, 7 });
                QualifiedArtifact artifact = Assert.Single(PersistedArtifacts(course, facts));
                Assert.Equal(produced.Length, artifact.Content.Length);
                Assert.Equal(produced.Sha256, artifact.Content.Sha256);
                Assert.NotNull(artifact.SourceDigest);
                JobProgress completed = Assert.Single(PersistedProgress(course, facts));
                Assert.Equal(JobStanding.Completed, completed.Standing);
                Assert.Equal(artifact.ArtifactId, completed.Output.ArtifactId);
                Assert.True(File.Exists(Published(course, artifact.RelativePath)),
                    "the artifact's own relative path must name the published file");

                Reconciled(recovery, course, ReconcileStatus.Settled);
                //◆ Invariant:    An established empty frame set leaves no raw input eligible for reclamation, so
                //◆               recovery owes no output verification.
                Assert.Single(encoder.Wrote);
                Assert.Equal(0, encoder.Verifications);
                Assert.Single(PersistedProgress(course, facts));

                //◆ BoundInference:
                //◆   From:       The persisted finalization.
                //◆   Warrants:   The real assessor did not establish Complete, and the seal binds the exact assessed
                //◆               Evidence extent.
                SourceRead settled = facts.Read.ReadSources(course.Root, course.Binding, course.Cut(),
                    CancellationToken.None);
                Assert.NotNull(settled.Finalized);
                Assert.NotEqual(EvidenceCompleteness.Complete, settled.Finalized.Completeness);
                Assert.Equal(settled.Evidence.End, settled.Finalized.Evidence.End);
                Assert.Equal(settled.Evidence.ChainDigest, settled.Finalized.Evidence.ChainDigest);
                //◆ BoundInference:
                //◆   From:       Public read at the configured destination with the original execution binding.
                //◆   Warrants:   The copied pair stands at the sealed boundary.
                SourceRead received = facts.Read.ReadSources(new StorageRoot(course.PublicationRoot),
                    course.Binding, course.Cut(), CancellationToken.None);
                Assert.NotNull(received.Finalized);
                Assert.Equal(settled.Evidence.ChainDigest, received.Evidence.ChainDigest);
                Assert.Equal(settled.Finalized.Terminal.FactId, received.Finalized.Terminal.FactId);
                //◆ BoundInference:
                //◆   From:       Exactly one handoff row standing in this real Record's own Commands.
                //◆   Warrants:   The ending this later writer owed is durable here, on the same terminal
                //◆               its finalization binds and on the accepted activation's own host. That is
                //◆               why the review below owes no handoff, rather than having stopped
                //◆               reporting one.
                HandoffFact handed = Assert.Single(Array.FindAll(PersistedCommands(course, facts),
                    row => row.Handoff != null)).Handoff;
                Assert.Equal(settled.Finalized.Terminal.FactId, handed.Terminal.FactId);
                Assert.Equal(course.Activation().Host.Pid, handed.Host.Pid);
                Assert.Equal(course.Activation().Host.StartTime, handed.Host.StartTime);
                ReviewReadsOffer local = ReviewReadsBox.Create(course.Root, facts.Read,
                    new ReviewReadLimits(2, 256, 64, 8 * 1024 * 1024, 16, 1024 * 1024), TimeProvider.System);
                try
                {
                    ReviewAnswer review = local.Review.OpenReview(new OpenReviewRequest(course.Binding, course.Cut()),
                        CancellationToken.None);
                    Assert.Equal(ReviewStatus.Found, review.Status);
                    Assert.True(review.Final);
                    Assert.DoesNotContain(PendingWorkReason.HandoffOwed, review.Readiness.Pending);
                    Assert.Contains(PendingWorkReason.CleanupOwed, review.Readiness.Pending);
                    FinalWaitAnswer waited = local.Wait.Wait(new FinalWaitRequest(ImmutableArray.Create(course.Binding),
                        TimeSpan.FromSeconds(2), TimeSpan.FromMilliseconds(50)), CancellationToken.None);
                    Assert.Equal(FinalWaitExit.Ready, waited.Exit);
                }
                finally
                {
                    foreach (IReviewRetirement retirement in local.Retirements)
                        retirement.Retire(course.Cut(), CancellationToken.None);
                }

                RecordingClosure closedRecording = null;
                RecordedCommand[] tail = PersistedCommands(course, facts);
                for (int at = 0; at < tail.Length; at++)
                    if (tail[at].RecordingClosed != null) closedRecording = tail[at].RecordingClosed;
                Assert.NotNull(closedRecording);
                Assert.Equal(settled.Finalized.Terminal.FactId, closedRecording.Terminal.FactId);
                //◆ Invariant:    The sealed namespace carries the exact accepted scratch bytes at the recorded
                //◆               execution-relative path.
                string carried = Path.Combine(course.PublicationRoot,
                    course.Binding.ExecutionId.ToLowerInvariant(),
                    artifact.RelativePath.Replace('/', Path.DirectorySeparatorChar));
                Assert.True(File.Exists(carried),
                    "the sealed namespace must carry the payload its own pair names: " + carried);
                Assert.Equal(produced.Sha256, ControlledEncoder.Binding(File.ReadAllBytes(carried)).Sha256);
                //◆ BoundInference:
                //◆   From:       Only the sealed namespace under the configured parent.
                //◆   Warrants:   No stage shell remains.
                Assert.Equal(new[] { course.Binding.ExecutionId.ToLowerInvariant() },
                    Named(Directory.GetDirectories(course.PublicationRoot)));

                Assert.Equal(ReconcileStatus.Settled,
                    recovery.Retire(course.Cut(), CancellationToken.None).Status);
            });
        }

        //◆ Scope:        Holds one completed job’s raw input without delete sharing, then releases it and observes
        //◆               reclamation of the same path.
        [Fact]
        public void Recovery_RecordsNoAbsenceAndSealsNothing_WhenTheEligibleInputsRemovalIsDenied()
        {
            new ReadSelectionRecordCourse("RecoveryHoldsInput").Run(course =>
            {
                ExecutionFactsOffer facts = course.Records();
                string locator;
                FrameReference frame = Eligible(course, out locator);
                WriteClosedCapture(course, facts,
                    Overlapping(course, WindowId, 100L, 600L, ImmutableArray.Create(frame)));
                var encoder = new ControlledEncoder(new byte[] { 5, 5, 5, 5, 5, 5, 5, 5 });
                IRecovery recovery = Spine(course, facts, encoder);

                //◆ Precondition: Acquire the no-delete-sharing handle before the first recovery pass and keep it
                //◆               through the held observations.
                FileStream holder = new FileStream(locator, FileMode.Open, FileAccess.Read, FileShare.Read);
                ReconcileAnswer retired = null;
                try
                {
                    JobProgress completion = null;
                    QualifiedArtifact output = null;
                    for (int pass = 1; pass <= HeldPasses; pass++)
                    {
                        ReconcileAnswer answer = recovery.ReconcileExecution(
                            new ReconcileRequest(course.Binding, null, course.Cut()), CancellationToken.None);
                        Assert.True(answer.Status == ReconcileStatus.Pending
                                || answer.Status == ReconcileStatus.Unavailable,
                            "held pass " + pass + " answered " + answer.Status + "/" + Pending(answer)
                                + " while this execution's own input reclamation was owed; its reason is "
                                + (answer.Reason == null ? "absent" : "\"" + answer.Reason + "\""));
                        //◆ BoundInference:
                        //◆   From:       The controlled verification count after folding completion.
                        //◆   Warrants:   Recovery reached output confirmation for eligible reclamation.
                        //◆   LeavesOpen: Whether a native deletion was submitted or refused.
                        if (encoder.Verifications == 0) continue;
                        completion = Assert.Single(PersistedProgress(course, facts));
                        Assert.Equal(JobStanding.Completed, completion.Standing);
                        Assert.NotNull(completion.Output);
                        output = Assert.Single(PersistedArtifacts(course, facts));
                        Assert.Equal(completion.Output.ArtifactId, output.ArtifactId);
                        Assert.True(File.Exists(Published(course, output.RelativePath)),
                            "the completed output's own relative path must name the published file");
                        Assert.True(File.Exists(locator),
                            "the refused input must still stand after held pass " + pass + ": " + locator);
                        //◆ Invariant:    While the exact input stays held, no accepted absence or finalization may
                        //◆               stand.
                        InputAbsence[] attempted = PersistedAbsences(course, facts);
                        Assert.True(attempted.Length == 0, "held pass " + pass + " left "
                            + Dispositions(attempted)
                            + " for an input it did not remove, which still stands at " + locator);
                        Assert.True(facts.Read.ReadSources(course.Root, course.Binding, course.Cut(),
                                CancellationToken.None).Finalized == null,
                            "held pass " + pass + " sealed this execution's prefix while its own input"
                                + " reclamation was owed");
                    }
                    Assert.True(encoder.Verifications > 0,
                        "no held pass reached reclamation, so nothing was refused: the completed output was"
                            + " never confirmed and the eligible input was never attempted");
                    Assert.Single(encoder.Wrote);

                    holder.Dispose();

                    ReconcileStatus reached = ReconcileStatus.Pending;
                    for (int pass = 1; pass <= ReleasedPasses && reached != ReconcileStatus.Settled; pass++)
                    {
                        ReconcileAnswer answer = recovery.ReconcileExecution(
                            new ReconcileRequest(course.Binding, null, course.Cut()), CancellationToken.None);
                        reached = answer.Status;
                        Assert.True(reached == ReconcileStatus.Pending || reached == ReconcileStatus.Settled,
                            "the released pass " + pass + " answered " + reached + "/" + Pending(answer)
                                + ", reason " + (answer.Reason == null ? "absent" : "\"" + answer.Reason + "\""));
                    }
                    Assert.Equal(ReconcileStatus.Settled, reached);

                    //◆ BoundInference:
                    //◆   From:       One Absent row naming the completed job and held path, with that exact file gone.
                    //◆   Warrants:   The later pass reclaimed the input after the fixture released it.
                    InputAbsence established = Assert.Single(PersistedAbsences(course, facts));
                    Assert.Equal(Disposition.Absent, established.Absence);
                    Assert.Equal(HeldFrameId, established.FrameId);
                    Assert.Equal(HeldFramePath, established.RelativePath);
                    Assert.Equal(completion.JobId, established.CompletedJobId);
                    Assert.False(File.Exists(locator),
                        "an established absence must name a file that is actually gone: " + locator);

                    //◆ Invariant:    The same artifact, digest and completion survive reclamation without a second
                    //◆               encode.
                    QualifiedArtifact after = Assert.Single(PersistedArtifacts(course, facts));
                    Assert.Equal(output.ArtifactId, after.ArtifactId);
                    Assert.Equal(output.Content.Sha256, after.Content.Sha256);
                    Assert.True(File.Exists(Published(course, after.RelativePath)),
                        "the reused artifact's own relative path must still name the published file");
                    JobProgress kept = Assert.Single(PersistedProgress(course, facts));
                    Assert.Equal(JobStanding.Completed, kept.Standing);
                    Assert.Equal(completion.AttemptId, kept.AttemptId);
                    Assert.Single(encoder.Wrote);

                    SourceRead settled = facts.Read.ReadSources(course.Root, course.Binding, course.Cut(),
                        CancellationToken.None);
                    Assert.NotNull(settled.Finalized);
                    Assert.Equal(settled.Evidence.End, settled.Finalized.Evidence.End);
                    Assert.Equal(settled.Evidence.ChainDigest, settled.Finalized.Evidence.ChainDigest);
                }
                finally
                {
                    //◆ Duty:
                    //◆   Actor:      The fixture
                    //◆   Do:         Release the hold and attempt retirement on failure while preserving the original
                    //◆               failure.
                    holder.Dispose();
                    retired = recovery.Retire(course.Cut(), CancellationToken.None);
                }
                Assert.Equal(ReconcileStatus.Settled, retired.Status);
                Assert.Empty(recovery.ReadRetainedBindings());
            });
        }

        [Fact]
        public void Recovery_SealsOneInputAbsence_WhenMergedWindowsShareTheSameFrame()
        {
            new ReadSelectionRecordCourse("RecoverySharesInput").Run(course =>
            {
                ExecutionFactsOffer facts = course.Records();
                FrameReference frame = Eligible(course, out string locator);
                ImmutableArray<FrameReference> shared = ImmutableArray.Create(frame);
                WriteClosedCapture(course, facts, Overlapping(course, WindowId, 100L, 600L, shared),
                    Overlapping(course, OverlappedId, 150L, 500L, shared));
                var encoder = new ControlledEncoder(new byte[] { 5, 5, 5, 5, 5, 5, 5, 5 });
                IRecovery recovery = Spine(course, facts, encoder);
                ReconcileAnswer retired = null;
                try
                {
                    ReconcileStatus reached = ReconcileStatus.Pending;
                    for (int pass = 0; pass < 7 && reached != ReconcileStatus.Settled; pass++)
                    {
                        ReconcileAnswer answer = recovery.ReconcileExecution(
                            new ReconcileRequest(course.Binding, null, course.Cut()), CancellationToken.None);
                        reached = answer.Status;
                        Assert.True(reached == ReconcileStatus.Pending || reached == ReconcileStatus.Settled,
                            "Shared frame " + frame.Identity + " on pass " + (pass + 1)
                            + " answered " + reached + "/" + Pending(answer) + ": " + answer.Reason);
                    }
                    Assert.Equal(ReconcileStatus.Settled, reached);
                    VideoJob job = Assert.Single(PersistedJobs(course, facts));
                    Assert.Equal(2, job.WindowIds.Length);
                    Assert.Contains(WindowId, job.WindowIds);
                    Assert.Contains(OverlappedId, job.WindowIds);
                    Assert.Single(encoder.Wrote);
                    InputAbsence absence = Assert.Single(PersistedAbsences(course, facts));
                    Assert.Equal(frame.Identity, absence.FrameId);
                    Assert.Equal(job.JobId, absence.CompletedJobId);
                    Assert.Equal(Disposition.Absent, absence.Absence);
                    Assert.False(File.Exists(locator));
                    SourceRead settled = facts.Read.ReadSources(course.Root, course.Binding, course.Cut(),
                        CancellationToken.None);
                    Assert.NotNull(settled.Finalized);
                    Assert.Equal(settled.Evidence.ChainDigest, settled.Finalized.Evidence.ChainDigest);
                }
                finally { retired = recovery.Retire(course.Cut(), CancellationToken.None); }
                Assert.Equal(ReconcileStatus.Settled, retired.Status);
                Assert.Empty(recovery.ReadRetainedBindings());
            });
        }


        //◆ Scope:
        //◆   Covers:     One worker over the real Record and the real qualifier, passing over two executions of one
        //◆               root in turn. Each has one accepted window with one eligible frame and one still of its own
        //◆               JPEG bytes. Both seal and Review answers Ready for both; each job is encoded once, each
        //◆               eligible frame is reclaimed and each still's file stays.
        //◆   Excludes:   Native encoding and a real owner process: the encoder and host readings are controlled.
        //◆ BoundInference:
        //◆   From:       Each still ask returning only once no other still's decode acts, so the other execution's
        //◆               decode has finished before this one is submitted.
        //◆   Warrants:   A finished decode is collected by its own execution's next pass although the other still's
        //◆               decode was submitted after it finished.
        [Fact]
        public void Recovery_QualifiesAndFinalizesBothExecutionsStills_WhenOneWorkerPassesOverThemInTurn()
        {
            new ReadSelectionRecordCourse("RecoveryQualifiesTwoStills").Run(course => course.Sibling().Run(sibling =>
            {
                ExecutionFactsOffer facts = course.Records();
                ExecutionFactsOffer siblingFacts = sibling.Records();
                string firstInput;
                string secondInput;
                string firstStill = Stilled(course, facts, Color.DarkSlateBlue, 48, 32, out firstInput);
                string secondStill = Stilled(sibling, siblingFacts, Color.Goldenrod, 40, 24, out secondInput);
                var encoder = new ControlledEncoder(new byte[] { 6, 6, 6, 6, 6, 6, 6, 6 });
                EvidenceBytesOffer bytes = EvidenceBytesBox.Create(
                    new EvidenceBytesOptions(course.RootPath, course.Clock), EvidenceBytesBox.CreateJpegRules());
                IRecovery recovery = Spine(course, facts, encoder, qualifier: new AsksAgainWhileBusy(bytes.Qualification),
                    qualifierRetirement: bytes.Retirement);
                ReconcileAnswer retired = null;
                try
                {
                    var answered = new System.Collections.Generic.List<string>();
                    ReconcileStatus first = ReconcileStatus.Pending;
                    ReconcileStatus second = ReconcileStatus.Pending;
                    for (int round = 0; round < TurnRounds
                        && (first != ReconcileStatus.Settled || second != ReconcileStatus.Settled); round++)
                    {
                        if (first != ReconcileStatus.Settled) first = Turn(recovery, course, answered);
                        if (second != ReconcileStatus.Settled) second = Turn(recovery, sibling, answered);
                    }
                    Assert.True(first == ReconcileStatus.Settled && second == ReconcileStatus.Settled,
                        "both executions did not settle within " + TurnRounds + " rounds: "
                            + string.Join(" | ", answered));
                    Finished(course, facts, encoder, firstStill, firstInput);
                    Finished(sibling, siblingFacts, encoder, secondStill, secondInput);
                    Assert.Equal(2, encoder.Wrote.Count);

                    ReviewReadsOffer reviews = course.Reviews(facts.Read);
                    foreach (ExecutionBinding binding in new[] { course.Binding, sibling.Binding })
                    {
                        ReviewAnswer review = reviews.Review.OpenReview(new OpenReviewRequest(binding, course.Cut()),
                            CancellationToken.None);
                        Assert.Equal(ReviewStatus.Found, review.Status);
                        Assert.True(review.Final);
                        Assert.DoesNotContain(PendingWorkReason.FinalizeOwed, review.Readiness.Pending);
                        Assert.DoesNotContain(PendingWorkReason.JobsPending, review.Readiness.Pending);
                    }
                    FinalWaitAnswer waited = reviews.Wait.Wait(new FinalWaitRequest(
                        ImmutableArray.Create(course.Binding, sibling.Binding), TimeSpan.FromSeconds(2),
                        TimeSpan.FromMilliseconds(50)), CancellationToken.None);
                    Assert.Equal(FinalWaitExit.Ready, waited.Exit);
                }
                finally { retired = recovery.Retire(course.Cut(), CancellationToken.None); }
                Assert.Equal(ReconcileStatus.Settled, retired.Status);
                Assert.Empty(recovery.ReadRetainedBindings());
            }));
        }

        private static ReconcileStatus Turn(IRecovery recovery, ReadSelectionRecordCourse course,
            System.Collections.Generic.List<string> answered)
        {
            ReconcileAnswer answer = recovery.ReconcileExecution(
                new ReconcileRequest(course.Binding, null, course.Cut()), CancellationToken.None);
            answered.Add(course.Binding.ExecutionId.Substring(0, 6) + ":" + answer.Status + ": " + answer.Reason);
            Assert.True(answer.Status == ReconcileStatus.Pending || answer.Status == ReconcileStatus.Settled,
                "a pass answered " + answer.Status + "/" + Pending(answer) + ": " + string.Join(" | ", answered));
            return answer.Status;
        }

        //◆ Duty:
        //◆   Actor:      The case.
        //◆   Do:         Write one execution's closed capture: one accepted window over one eligible frame, and one
        //◆               still whose own JPEG of the given fill and size sits under that execution's folder. Answer
        //◆               the still's path and give the frame's.
        private static string Stilled(ReadSelectionRecordCourse course, ExecutionFactsOffer facts, Color fill,
            int width, int height, out string input)
        {
            FrameReference frame = Eligible(course, out input);
            string path = Published(course, StillPath);
            using (var surface = new Bitmap(width, height, PixelFormat.Format24bppRgb))
            {
                using (Graphics canvas = Graphics.FromImage(surface))
                using (var brush = new SolidBrush(fill))
                    canvas.FillRectangle(brush, 0, 0, width, height);
                surface.Save(path, ImageFormat.Jpeg);
            }
            var still = new StillFact(StillId, null, null, new FrameReference(StillId, StillPath,
                ControlledEncoder.Binding(File.ReadAllBytes(path)), null, course.Observed(300L),
                course.Observed(300L), FrameRepresentation.Observed, 2L));
            WriteClosedCaptureWith(course, facts, still, Overlapping(course, WindowId, 100L, 600L,
                ImmutableArray.Create(frame)));
            return path;
        }

        //◆ Duty:
        //◆   Actor:      The case.
        //◆   Do:         Check one settled execution: its sealed prefix, its one job encoded once and completed, its
        //◆               still qualified as an artifact of its exact bytes, its eligible frame reclaimed with one
        //◆               absence, and its still's file kept.
        private static void Finished(ReadSelectionRecordCourse course, ExecutionFactsOffer facts,
            ControlledEncoder encoder, string still, string input)
        {
            SourceRead settled = facts.Read.ReadSources(course.Root, course.Binding, course.Cut(),
                CancellationToken.None);
            Assert.NotNull(settled.Finalized);
            Assert.Equal(settled.Evidence.ChainDigest, settled.Finalized.Evidence.ChainDigest);
            string own = Path.DirectorySeparatorChar + course.Binding.ExecutionId.ToLowerInvariant()
                + Path.DirectorySeparatorChar;
            Assert.Single(encoder.Wrote, scratch => scratch.IndexOf(own, StringComparison.OrdinalIgnoreCase) >= 0);
            JobProgress completed = Assert.Single(PersistedProgress(course, facts));
            Assert.Equal(JobStanding.Completed, completed.Standing);
            QualifiedArtifact kept = Assert.Single(PersistedArtifacts(course, facts), row => row.JobId == null);
            Assert.Equal(StillPath, kept.RelativePath);
            Assert.Equal(ControlledEncoder.Binding(File.ReadAllBytes(still)).Sha256, kept.Content.Sha256);
            InputAbsence absence = Assert.Single(PersistedAbsences(course, facts));
            Assert.Equal(Disposition.Absent, absence.Absence);
            Assert.Equal(HeldFrameId, absence.FrameId);
            Assert.Equal(completed.JobId, absence.CompletedJobId);
            Assert.False(File.Exists(input), "the eligible frame still stands at " + input);
            Assert.True(File.Exists(still), "the still's own file is gone from " + still);
        }

        [Fact]
        public void Recovery_RecordsOneAbsenceAfterReentry_WhenTheCutEndsAfterDeletion()
        {
            var clock = new LapseAfterInputDeletion();
            new ReadSelectionRecordCourse("RecoveryCutAfterDelete", clock).Run(course =>
            {
                ExecutionFactsOffer facts = course.Records();
                FrameReference frame = Eligible(course, out string input);
                WriteClosedCapture(course, facts,
                    Overlapping(course, WindowId, 100L, 600L, ImmutableArray.Create(frame)));
                var encoder = new ControlledEncoder(new byte[] { 5, 5, 5, 5, 5, 5, 5, 5 });
                IRecovery first = Spine(course, facts, encoder);
                ReconcileAnswer retired = null;
                JobProgress completion = null;
                try
                {
                    for (int pass = 0; pass < 4 && completion == null; pass++)
                    {
                        Reconciled(first, course, ReconcileStatus.Pending);
                        JobProgress[] progress = PersistedProgress(course, facts);
                        if (progress.Length != 0) completion = Assert.Single(progress);
                    }
                    Assert.NotNull(completion);
                    Assert.Equal(JobStanding.Completed, completion.Standing);
                    Assert.True(File.Exists(input));
                    Assert.Empty(PersistedAbsences(course, facts));

                    clock.Arm(input);
                    //◆ Precondition: Apply the output verification's answer on the pass after the one that asked for
                    //◆               it once it had given its course back.
                    Reconciled(first, course, ReconcileStatus.Pending);
                    Reconciled(first, course, ReconcileStatus.Expired);
                    Assert.True(clock.Lapsed);
                    Assert.False(File.Exists(input));
                    Assert.Empty(PersistedAbsences(course, facts));
                    Assert.Null(facts.Read.ReadSources(course.Root, course.Binding, course.Cut(),
                        CancellationToken.None).Finalized);
                }
                finally { retired = first.Retire(course.Cut(), CancellationToken.None); }
                Assert.Equal(ReconcileStatus.Settled, retired.Status);
                Assert.Empty(first.ReadRetainedBindings());

                IRecovery later = Spine(course, facts, encoder);
                try
                {
                    ReconcileStatus reached = ReconcileStatus.Pending;
                    for (int pass = 0; pass < ReleasedPasses && reached != ReconcileStatus.Settled; pass++)
                    {
                        ReconcileAnswer answer = later.ReconcileExecution(
                            new ReconcileRequest(course.Binding, null, course.Cut()), CancellationToken.None);
                        reached = answer.Status;
                        Assert.True(reached == ReconcileStatus.Pending || reached == ReconcileStatus.Settled,
                            reached + "/" + Pending(answer) + ": " + answer.Reason);
                    }
                    Assert.Equal(ReconcileStatus.Settled, reached);
                    InputAbsence absence = Assert.Single(PersistedAbsences(course, facts));
                    Assert.Equal(Disposition.Absent, absence.Absence);
                    Assert.Equal(frame.Identity, absence.FrameId);
                    Assert.Equal(completion.JobId, absence.CompletedJobId);
                    Assert.Single(encoder.Wrote);
                    SourceRead settled = facts.Read.ReadSources(course.Root, course.Binding, course.Cut(),
                        CancellationToken.None);
                    Assert.NotNull(settled.Finalized);
                    Assert.Equal(settled.Evidence.ChainDigest, settled.Finalized.Evidence.ChainDigest);
                }
                finally { retired = later.Retire(course.Cut(), CancellationToken.None); }
                Assert.Equal(ReconcileStatus.Settled, retired.Status);
                Assert.Empty(later.ReadRetainedBindings());
            });
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Derive the execution-relative locator from the public record binding.
        //◇   Because:    The production locator helper is internal.
        private static FrameReference Eligible(ReadSelectionRecordCourse course, out string locator)
        {
            locator = Published(course, HeldFramePath);
            Directory.CreateDirectory(Path.GetDirectoryName(locator));
            byte[] bytes = new byte[] { 3, 1, 4, 1, 5, 9, 2, 6 };
            File.WriteAllBytes(locator, bytes);
            return new FrameReference(HeldFrameId, HeldFramePath, ControlledEncoder.Binding(bytes), null,
                course.Observed(200L), course.Observed(200L), FrameRepresentation.Observed, 1L);
        }

        private static string Dispositions(InputAbsence[] rows)
        {
            if (rows.Length == 0) return "no absence row";
            string named = string.Empty;
            for (int at = 0; at < rows.Length; at++)
                named = (at == 0 ? "" : named + " + ") + rows[at].FrameId + " persisted as " + rows[at].Absence;
            return named;
        }

        private static InputAbsence[] PersistedAbsences(ReadSelectionRecordCourse course,
            ExecutionFactsOffer facts)
        {
            var found = new System.Collections.Generic.List<InputAbsence>();
            foreach (RecordedEvidence row in PersistedRows(course, facts))
                if (row.Kind == EvidenceFactKind.InputAbsence && row.InputAbsence != null)
                    found.Add(row.InputAbsence);
            return found.ToArray();
        }

        //◆ Scope:        A new recovery composition reuses the persisted artifact and completion after the original
        //◆               retires and releases its course.
        //◆ Scope:        Exercises replacement of a retired composition. AcceptedVideoWorkerLoss is the separate
        //◆               operating-system loss obligation.
        [Fact]
        public void Recovery_ReusesTheDurableArtifact_WhenAFreshCompositionTakesOverAReleasedCourse()
        {
            new ReadSelectionRecordCourse("RecoveryReusesArtifact").Run(course =>
            {
                ExecutionFactsOffer facts = course.Records();
                WriteClosedCapture(course, facts, Overlapping(course, WindowId, 100L, 600L));
                var first = new ControlledEncoder(new byte[] { 9, 9, 9, 9, 9, 9, 9, 9 });
                IRecovery original = Spine(course, facts, first);
                Reconciled(original, course, ReconcileStatus.Pending);
                Assert.Empty(first.Wrote);
                RecordedCommand accepted = Assert.Single(Array.FindAll(PersistedCommands(course, facts),
                    row => row.Terminal != null));
                Assert.Equal(Cause, accepted.Terminal.Basis.FactId);
                Reconciled(original, course, ReconcileStatus.Pending);
                //◆ Precondition: Apply the encode answer on the pass after the one that asked for it once it had
                //◆               given its course back.
                Reconciled(original, course, ReconcileStatus.Pending);
                QualifiedArtifact durable = Assert.Single(PersistedArtifacts(course, facts));
                JobProgress standing = Assert.Single(PersistedProgress(course, facts));
                Assert.Equal(JobStanding.Completed, standing.Standing);
                Assert.Single(first.Wrote);

                Assert.Equal(ReconcileStatus.Settled,
                    original.Retire(course.Cut(), CancellationToken.None).Status);
                Assert.Empty(original.ReadRetainedBindings());

                var replacement = new ControlledEncoder(new byte[] { 1, 1, 1, 1, 1, 1, 1, 1 });
                IRecovery reborn = Spine(course, facts, replacement);
                Reconciled(reborn, course, ReconcileStatus.Settled);

                Assert.Empty(replacement.Wrote);
                //◆ Invariant:    The new composition must reuse the original artifact identity and observation rather
                //◆               than re-stamp accepted evidence.
                QualifiedArtifact after = Assert.Single(PersistedArtifacts(course, facts));
                Assert.Equal(durable.ArtifactId, after.ArtifactId);
                Assert.Equal(durable.Content.Sha256, after.Content.Sha256);
                Assert.Equal(durable.RelativePath, after.RelativePath);
                Assert.NotNull(after.Observed);
                Assert.Equal(durable.Observed.ReceiptTick, after.Observed.ReceiptTick);
                Assert.Equal(durable.Observed.UtcBefore, after.Observed.UtcBefore);
                JobProgress kept = Assert.Single(PersistedProgress(course, facts));
                Assert.Equal(JobStanding.Completed, kept.Standing);
                Assert.Equal(standing.AttemptId, kept.AttemptId);
                Assert.Equal(standing.Observed.ReceiptTick, kept.Observed.ReceiptTick);
                Assert.Equal(0, replacement.Verifications);
                Assert.True(File.Exists(Published(course, after.RelativePath)),
                    "the reused artifact's own relative path must still name the published file");

                Assert.Equal(ReconcileStatus.Settled,
                    reborn.Retire(course.Cut(), CancellationToken.None).Status);
            });
        }

        //◆ Scope:
        //◆   Covers:     Answers a resumed verification from the bytes actually standing at the published relative
        //◆               path, so both the matching and the changed arm are driven by real file content.
        //◆   Excludes:   Encoding, decoding and every MP4 structure judgement, which the real media box owns. An
        //◆               encode request is refused outright, because a pass that reaches one has already failed the
        //◆               claim these cases make.
        private sealed class VerifiesPublishedBytes : IVideoProcessing
        {
            private readonly ReadSelectionRecordCourse _course;

            internal VerifiesPublishedBytes(ReadSelectionRecordCourse course) { _course = course; }

            internal int Encodes { get; private set; }
            internal int Verifications { get; private set; }
            internal string VerifiedPath { get; private set; }

            public VideoProcessingAnswer ProcessVideo(ProcessVideoRequest request, CancellationToken cancellation)
            {
                Encodes++;
                return new VideoProcessingAnswer(VideoProcessingStatus.Refused, null, VideoPendingReason.None,
                    null, null);
            }

            public VideoProcessingAnswer VerifyExisting(VideoVerificationRequest request,
                CancellationToken cancellation)
            {
                Verifications++;
                if (request == null || string.IsNullOrEmpty(request.OutputRelativePath))
                    return new VideoProcessingAnswer(VideoProcessingStatus.Refused, null,
                        VideoPendingReason.None, null, null);
                string standing = Published(_course, request.OutputRelativePath);
                if (!File.Exists(standing))
                    return new VideoProcessingAnswer(VideoProcessingStatus.Unavailable, null,
                        VideoPendingReason.IoFailure, null, null);
                VerifiedPath = request.OutputRelativePath;
                byte[] bytes = File.ReadAllBytes(standing);
                return new VideoProcessingAnswer(VideoProcessingStatus.Verified,
                    new VerifiedVideoCandidate(standing, ControlledEncoder.Binding(bytes)),
                    VideoPendingReason.None, null, null);
            }
        }

        //◆ Scope:
        //◆   Covers:     Drives one real producer pass to the exact durable state a writer lost between its two
        //◆               appends leaves: its own artifact row committed by the real record, its authored completion
        //◆               never written, the published file standing and its inputs untouched. Returns that artifact.
        //◆   Excludes:   The successor's pass, which each case composes for itself against the unwrapped record, and
        //◆               any physical death, which this seat cannot perform.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Learn the job from a real rebuild, then wrap that same offer's real course factory.
        //◇   Because:    The forwarding boundary is told which job to withhold rather than discovering it, and the
        //◇               record it forwards to is the one this composition would have used anyway.
        private static QualifiedArtifact ArtifactWithoutItsCompletion(ReadSelectionRecordCourse course,
            ExecutionFactsOffer facts, out VideoJob job, out string input, bool observeCpuHold = false)
        {
            FrameReference frame = Eligible(course, out input);
            WriteClosedCapture(course, facts,
                Overlapping(course, WindowId, 100L, 600L, ImmutableArray.Create(frame)));

            IRecovery rebuild = Worker(course, facts);
            Owed(rebuild, course, facts);
            job = Assert.Single(PersistedJobs(course, facts));
            Assert.Equal(ReconcileStatus.Settled, rebuild.Retire(course.Cut(), CancellationToken.None).Status);
            Assert.Empty(rebuild.ReadRetainedBindings());

            var gate = new WithheldJobCompletion(facts.Courses, job.JobId);
            var producer = new ControlledEncoder(new byte[] { 4, 2, 4, 2, 4, 2, 4, 2 });
            IRecovery losing = Spine(course, facts, producer, null, gate);
            ReconcileAnswer declined = null;
            ReconcileAnswer released = null;
            try
            {
                if (observeCpuHold)
                {
                    producer.Failure = new VideoProcessingAnswer(VideoProcessingStatus.Pending, null,
                        VideoPendingReason.Cpu, null, null);
                    JobProgress[] holds = Array.Empty<JobProgress>();
                    ReconcileAnswer pendingAnswer = null;
                    for (int pass = 0; pass < HeldPasses && holds.Length == 0; pass++)
                    {
                        pendingAnswer = Reconciled(losing, course, ReconcileStatus.Pending);
                        holds = PersistedProgress(course, facts);
                    }
                    Assert.True(holds.Length == 1, pendingAnswer?.Reason);
                    JobProgress held = holds[0];
                    Assert.Equal(job.JobId, held.JobId);
                    Assert.Equal(JobStanding.Pending, held.Standing);
                    Assert.Equal("Held for processor capacity", held.Reason);
                    Assert.NotNull(held.Observed);
                    Assert.Null(held.Output);
                    for (int pass = 0; pass < 3; pass++)
                        Reconciled(losing, course, ReconcileStatus.Pending);
                    Assert.Single(PersistedProgress(course, facts));
                    Assert.Empty(producer.Wrote);
                    Assert.Empty(PersistedArtifacts(course, facts));
                    ReviewAnswer review = course.Reviews(facts.Read).Review.OpenReview(
                        new OpenReviewRequest(course.Binding, course.Cut()), CancellationToken.None);
                    Assert.Equal(ReviewStatus.Found, review.Status);
                    PendingJob pending = Assert.Single(review.Readiness.PendingJobs);
                    Assert.Equal(job.JobId, pending.JobId);
                    Assert.Equal(JobStanding.Pending, pending.Standing);
                    Assert.Equal("Held for processor capacity", pending.Reason);
                    producer.Failure = null;
                }
                for (int pass = 0; pass < HeldPasses && gate.Withheld == 0; pass++)
                    declined = losing.ReconcileExecution(
                        new ReconcileRequest(course.Binding, null, course.Cut()), CancellationToken.None);
                //◆ Invariant:    Exactly one completion was declined, it was this job's own Completed submission,
                //◆               and the real record had already committed this job's artifact when it was declined.
                Assert.Equal(1, gate.Withheld);
                Assert.True(gate.ArtifactCommitted,
                    "the real record must have committed this job's artifact before its completion was declined");
                Assert.NotNull(gate.Declined);
                Assert.Equal(job.JobId, gate.Declined.JobId);
                Assert.Equal(JobStanding.Completed, gate.Declined.Standing);
                Assert.NotNull(declined);
                Assert.Equal(ReconcileStatus.Refused, declined.Status);
                Assert.Single(producer.Wrote);
            }
            finally { released = losing.Retire(course.Cut(), CancellationToken.None); }
            Assert.Equal(ReconcileStatus.Settled, released.Status);
            Assert.Empty(losing.ReadRetainedBindings());

            //◆ Invariant:    The real file and artifact stand with no terminal progress.
            QualifiedArtifact durable = Assert.Single(PersistedArtifacts(course, facts));
            Assert.Equal(job.JobId, durable.JobId);
            JobProgress[] progress = PersistedProgress(course, facts);
            if (observeCpuHold)
                Assert.Equal(JobStanding.Pending, Assert.Single(progress).Standing);
            else
                Assert.Empty(progress);
            string published = Published(course, durable.RelativePath);
            Assert.True(File.Exists(published),
                "the published output must stand at the relative path its own accepted artifact names");
            byte[] onDisk = File.ReadAllBytes(published);
            Assert.Equal(durable.Content.Length, onDisk.Length);
            Assert.Equal(durable.Content.Sha256, ControlledEncoder.Binding(onDisk).Sha256);
            Assert.True(File.Exists(input), "the job's own source input must still be protected");
            Assert.Empty(PersistedAbsences(course, facts));
            return durable;
        }

        //◆ Scope:
        //◆   Covers:     A fresh composition over a wholly unwrapped real record reads the artifact-only durable
        //◆               state, re-authenticates that exact output once, completes the job on it without encoding
        //◆               or publishing again, keeps the artifact's own identity and observation, reclaims the input
        //◆               only after the completion stands, and appends nothing on a further pass.
        //◆   Excludes:   Any physical process death, which stays owed and named in the freeze.
        [Fact]
        public void Recovery_CompletesTheRealStandingArtifactOnce_WhenItsOwnCompletionNeverReachedTheRecord()
        {
            CheckStandingArtifact("RecoveryCompletesRealArtifactOnlyPrefix", observeCpuHold: false);
        }

        //◆ Scope:        A recorded CPU hold stays advisory when a fresh owner recovers the standing artifact.
        [Fact]
        public void Recovery_ReusesTheRealStandingArtifactWithoutEncodingAgain_AfterARecordedCpuHold()
        {
            CheckStandingArtifact("RecoveryCompletesArtifactAfterCpuHold", observeCpuHold: true);
        }

        private static void CheckStandingArtifact(string caseName, bool observeCpuHold)
        {
            new ReadSelectionRecordCourse(caseName).Run(course =>
            {
                ExecutionFactsOffer facts = course.Records();
                QualifiedArtifact durable = ArtifactWithoutItsCompletion(course, facts, out VideoJob job,
                    out string input, observeCpuHold);

                var verifier = new VerifiesPublishedBytes(course);
                IRecovery fresh = Spine(course, facts, verifier);
                ReconcileAnswer retired = null;
                try
                {
                    JobProgress completion = null;
                    int verifiedWhenCompleted = 0;
                    for (int pass = 0; pass < HeldPasses && completion == null; pass++)
                    {
                        Reconciled(fresh, course, ReconcileStatus.Pending);
                        foreach (JobProgress row in PersistedProgress(course, facts))
                            if (row.Standing == JobStanding.Completed) completion = row;
                        if (completion != null) verifiedWhenCompleted = verifier.Verifications;
                    }
                    //◆ Invariant:    One re-authentication of that exact published path completed the job. Nothing
                    //◆               was encoded, no scratch was written and no second payload was published.
                    Assert.NotNull(completion);
                    Assert.Equal(1, verifiedWhenCompleted);
                    Assert.Equal(0, verifier.Encodes);
                    Assert.Equal(durable.RelativePath, verifier.VerifiedPath);
                    Assert.Equal(job.JobId, completion.JobId);
                    //◆ Invariant:    The recovered terminal names the attempt that established completion, claims no
                    //◆               producer identity, and discloses the recovery in the reason an ordinary
                    //◆               completion leaves unset.
                    Assert.NotNull(completion.Reason);
                    Assert.Null(completion.Worker);
                    Assert.Null(completion.Encoder);
                    //◆ Invariant:    The accepted artifact keeps its own key, path, bytes and original observation.
                    QualifiedArtifact after = Assert.Single(PersistedArtifacts(course, facts));
                    Assert.Equal(durable.ArtifactId, after.ArtifactId);
                    Assert.Equal(durable.RelativePath, after.RelativePath);
                    Assert.Equal(durable.Content.Sha256, after.Content.Sha256);
                    Assert.Equal(durable.Observed.ReceiptTick, after.Observed.ReceiptTick);
                    Assert.Equal(durable.Observed.UtcBefore, after.Observed.UtcBefore);
                    Assert.NotNull(completion.Output);
                    Assert.Equal(durable.ArtifactId, completion.Output.ArtifactId);
                    //◆ Invariant:    The input was still protected when the completion was recorded.
                    Assert.True(File.Exists(input),
                        "the input must still stand on the pass that recorded the completion");
                    Assert.Empty(PersistedAbsences(course, facts));

                    ReconcileStatus reached = ReconcileStatus.Pending;
                    for (int pass = 0; pass < HeldPasses && reached != ReconcileStatus.Settled; pass++)
                    {
                        ReconcileAnswer answer = fresh.ReconcileExecution(
                            new ReconcileRequest(course.Binding, null, course.Cut()), CancellationToken.None);
                        reached = answer.Status;
                        Assert.True(reached == ReconcileStatus.Pending || reached == ReconcileStatus.Settled,
                            reached + "/" + Pending(answer) + ": " + answer.Reason);
                    }
                    Assert.Equal(ReconcileStatus.Settled, reached);
                    //◆ Invariant:    Normal reclamation followed the accepted completion, on this job's own input.
                    InputAbsence absence = Assert.Single(PersistedAbsences(course, facts));
                    Assert.Equal(HeldFrameId, absence.FrameId);
                    Assert.Equal(job.JobId, absence.CompletedJobId);
                    Assert.Equal(Disposition.Absent, absence.Absence);
                    Assert.False(File.Exists(input));
                    Assert.Equal(0, verifier.Encodes);

                    //◆ Invariant:    A further pass appends nothing: the same accepted extent and chain stand.
                    SourceRead sealedPair = facts.Read.ReadSources(course.Root, course.Binding, course.Cut(),
                        CancellationToken.None);
                    Reconciled(fresh, course, ReconcileStatus.Settled);
                    SourceRead again = facts.Read.ReadSources(course.Root, course.Binding, course.Cut(),
                        CancellationToken.None);
                    Assert.Equal(sealedPair.Evidence.LastSequence, again.Evidence.LastSequence);
                    Assert.Equal(sealedPair.Evidence.ChainDigest, again.Evidence.ChainDigest);
                    Assert.Single(PersistedArtifacts(course, facts));
                    JobProgress[] progress = PersistedProgress(course, facts);
                    Assert.Equal(observeCpuHold ? 2 : 1, progress.Length);
                    Assert.Equal(JobStanding.Completed, progress[progress.Length - 1].Standing);
                    if (observeCpuHold)
                    {
                        Assert.Equal(JobStanding.Pending, progress[0].Standing);
                        ReviewAnswer review = course.Reviews(facts.Read).Review.OpenReview(
                            new OpenReviewRequest(course.Binding, course.Cut()), CancellationToken.None);
                        Assert.Equal(ReviewStatus.Found, review.Status);
                        Assert.Empty(review.Readiness.PendingJobs);
                    }
                }
                finally { retired = fresh.Retire(course.Cut(), CancellationToken.None); }
                Assert.Equal(ReconcileStatus.Settled, retired.Status);
                Assert.Empty(fresh.ReadRetainedBindings());
            });
        }

        //◆ Scope:
        //◆   Covers:     The negative twin of the case above. The bytes standing at the accepted artifact's own path
        //◆               are changed before the fresh composition runs, so its re-authentication must fail: no
        //◆               completion, no rebinding, no encode and the input retained. This establishes that the
        //◆               re-authentication is real and that the fresh pass does not trust the row it read.
        //◆   Excludes:   Judging why the bytes changed, which no observation here establishes.
        [Fact]
        public void Recovery_RecordsNoCompletionAndEncodesNothing_WhenTheRealStandingOutputsBytesChanged()
        {
            new ReadSelectionRecordCourse("RecoveryRefusesChangedRealArtifactBytes").Run(course =>
            {
                ExecutionFactsOffer facts = course.Records();
                QualifiedArtifact durable = ArtifactWithoutItsCompletion(course, facts, out _,
                    out string input);

                string published = Published(course, durable.RelativePath);
                File.WriteAllBytes(published, new byte[] { 1, 1, 1 });
                Assert.NotEqual(durable.Content.Sha256,
                    ControlledEncoder.Binding(File.ReadAllBytes(published)).Sha256);

                var verifier = new VerifiesPublishedBytes(course);
                IRecovery fresh = Spine(course, facts, verifier);
                ReconcileAnswer retired = null;
                try
                {
                    Reconciled(fresh, course, ReconcileStatus.Pending);

                    Assert.Equal(1, verifier.Verifications);
                    Assert.Equal(durable.RelativePath, verifier.VerifiedPath);
                    Assert.Equal(0, verifier.Encodes);
                    Assert.Empty(PersistedProgress(course, facts));
                    QualifiedArtifact kept = Assert.Single(PersistedArtifacts(course, facts));
                    Assert.Equal(durable.ArtifactId, kept.ArtifactId);
                    Assert.Equal(durable.Content.Sha256, kept.Content.Sha256);
                    Assert.True(File.Exists(input), "the input must be retained while no completion stands");
                    Assert.Empty(PersistedAbsences(course, facts));
                }
                finally { retired = fresh.Retire(course.Cut(), CancellationToken.None); }
                Assert.Equal(ReconcileStatus.Settled, retired.Status);
                Assert.Empty(fresh.ReadRetainedBindings());
            });
        }

        //◆ Scope:
        //◆   Covers:     The named compatibility limit at the real record. An older accepted nonterminal progress
        //◆               row that names no output keeps the ordinary encode arm, so reading artifacts for a job is
        //◆               confined to a prefix carrying no progress at all. The older row survives verbatim.
        //◆   Excludes:   The artifact-only prefix itself, which this file cannot construct through public surfaces;
        //◆               the attempt-03 freeze records that limit and its alternatives.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Append the older row through a second real producer course after the rebuild.
        //◇   Because:    A nonterminal progress row needs its own Job row, and Recovery is what derives Job rows, so
        //◇               the row cannot precede the rebuild. It names no output and no source digest, so it needs no
        //◇               derivation this assembly cannot reach.
        [Fact]
        public void Recovery_StillEncodesItsOwnJob_WhenAnOlderAcceptedProgressRowNamesNoOutput()
        {
            new ReadSelectionRecordCourse("RecoveryEncodesPastOutputlessProgress").Run(course =>
            {
                ExecutionFactsOffer facts = course.Records();
                WriteClosedCapture(course, facts, Overlapping(course, WindowId, 100L, 600L));

                IRecovery rebuild = Worker(course, facts);
                Owed(rebuild, course, facts);
                VideoJob job = Assert.Single(PersistedJobs(course, facts));
                Assert.Equal(ReconcileStatus.Settled,
                    rebuild.Retire(course.Cut(), CancellationToken.None).Status);
                Assert.Empty(rebuild.ReadRetainedBindings());

                ExecutionFactsOffer older = course.Records();
                RecordOpenAnswer reopened = course.Open(older);
                Assert.True(reopened.Status == RecordOpenStatus.Opened,
                    "the second real producer course answered " + reopened.Status + "/" + reopened.Fault);
                var outputless = new JobProgress(job.JobId, "attempt-of-an-older-writer",
                    JobStanding.Processing, null, null, "an older writer recorded progress without an output",
                    null, course.Observed(650L));
                Committed("outputless nonterminal progress",
                    older.Work.RecordProgress(outputless, course.Cut(), CancellationToken.None));
                Departed(course, older);

                JobProgress stale = Assert.Single(PersistedProgress(course, facts));
                Assert.Null(stale.Output);
                Assert.Equal(JobStanding.Processing, stale.Standing);
                Assert.Empty(PersistedArtifacts(course, facts));

                var encoder = new ControlledEncoder(new byte[] { 7, 7, 7, 7, 7, 7, 7, 7 });
                IRecovery later = Spine(course, facts, encoder);
                try
                {
                    JobProgress completion = null;
                    for (int pass = 0; pass < HeldPasses && completion == null; pass++)
                    {
                        Reconciled(later, course, ReconcileStatus.Pending);
                        foreach (JobProgress row in PersistedProgress(course, facts))
                            if (row.Standing == JobStanding.Completed) completion = row;
                    }
                    //◆ Invariant:    The ordinary encode arm actually ran: the controlled encoder wrote one output,
                    //◆               no existing output was verified, and the job reached its terminal on what it
                    //◆               encoded rather than on anything already standing.
                    Assert.NotNull(completion);
                    Assert.Single(encoder.Wrote);
                    Assert.Equal(0, encoder.Verifications);
                    QualifiedArtifact produced = Assert.Single(PersistedArtifacts(course, facts));
                    Assert.Equal(job.JobId, produced.JobId);
                    Assert.NotNull(completion.Output);
                    Assert.Equal(produced.ArtifactId, completion.Output.ArtifactId);
                    Assert.NotEqual(stale.AttemptId, completion.AttemptId);
                    Assert.True(File.Exists(Published(course, produced.RelativePath)),
                        "the encoded output must stand at its own published relative path");
                    //◆ Invariant:    The older accepted row is preserved, not rewritten or replaced.
                    JobProgress[] rows = PersistedProgress(course, facts);
                    Assert.Equal(2, rows.Length);
                    Assert.Contains(rows, row => row.Standing == JobStanding.Processing
                        && row.Output == null
                        && string.Equals(row.AttemptId, stale.AttemptId, StringComparison.Ordinal));
                }
                finally
                {
                    Assert.Equal(ReconcileStatus.Settled,
                        later.Retire(course.Cut(), CancellationToken.None).Status);
                }
            });
        }

        [Fact]
        public void Recovery_PreservesUnconfirmedScratchRemovalInTheRecordedFailureReview()
        {
            new ReadSelectionRecordCourse("RecoveryReportsScratchRemoval").Run(course =>
            {
                ExecutionFactsOffer facts = course.Records();
                WriteClosedCapture(course, facts, Overlapping(course, WindowId, 100L, 600L));
                var encoder = new ControlledEncoder(Array.Empty<byte>())
                {
                    Failure = new VideoProcessingAnswer(VideoProcessingStatus.Irrecoverable, null,
                        VideoPendingReason.None, "encoder rejected the source", CleanupOutcome.RemovalUnconfirmed)
                };

                IRecovery recovery = Spine(course, facts, encoder);
                try
                {
                    Reconciled(recovery, course, ReconcileStatus.Pending);
                    JobProgress[] beforeVideo = PersistedProgress(course, facts);
                    Assert.Empty(beforeVideo);
                    //◆ Precondition: Apply the encode answer on the pass after the one that asked for it once it had
                    //◆               given its course back.
                    Reconciled(recovery, course, ReconcileStatus.Pending);
                    ReconcileAnswer result = Reconciled(recovery, course, ReconcileStatus.Pending);
                    JobProgress[] rows = PersistedProgress(course, facts);
                    Assert.True(rows.Length == 1, "expected durable job progress: " + result.Reason + ", " + Pending(result));
                    JobProgress progress = rows[0];
                    Assert.Equal(JobStanding.Irrecoverable, progress.Standing);
                    Assert.Empty(PersistedArtifacts(course, facts));

                    Reconciled(recovery, course, ReconcileStatus.Settled);
                }
                finally
                {
                    Assert.Equal(ReconcileStatus.Settled, recovery.Retire(course.Cut(), CancellationToken.None).Status);
                }

                ReviewAnswer review = course.Reviews(facts.Read).Review.OpenReview(
                    new OpenReviewRequest(course.Binding, course.Cut()), CancellationToken.None);
                Assert.NotNull(review.FailureItems);
                Assert.Contains(review.FailureItems.Items, item => item.Kind == "job-irrecoverable");
                var failure = Assert.Single(review.FailureItems.Items, item => item.Kind == "job-irrecoverable");
                Assert.Equal("encoder rejected the source; scratch removal unconfirmed", failure.Reason);
            });
        }

        private static string[] Named(string[] directories)
        {
            var names = new string[directories.Length];
            for (int at = 0; at < directories.Length; at++)
                names[at] = new DirectoryInfo(directories[at]).Name;
            Array.Sort(names, StringComparer.OrdinalIgnoreCase);
            return names;
        }

        //◆ Invariant:    Published artifact paths are relative to the execution directory under the configured storage
        //◆               root.
        private static string Published(ReadSelectionRecordCourse course, string relativePath)
        {
            return Path.Combine(course.RootPath, course.Binding.ExecutionId.ToLowerInvariant(),
                relativePath.Replace('/', Path.DirectorySeparatorChar));
        }

        //◆ Precondition: Omitting the course factory composes over this offer's own real one. A case supplies it only
        //◆               to wrap that same real factory, so the record underneath is real either way.
        private static IRecovery Spine(ReadSelectionRecordCourse course, ExecutionFactsOffer facts,
            IVideoProcessing encoder, IVideoRetirement retirement = null, IRecordCourseFactory courses = null,
            IRepresentationQualification qualifier = null, IQualificationRetirement qualifierRetirement = null)
        {
            var options = new WorkerOptions(course.Root, course.RootPath, 16, course.PublicationRoot, course.Clock);
            WorkerObligationsOffer worker = ExecutionObligationsBox.CreateWorker(options, courses ?? facts.Courses,
                facts.Read, facts.Outcome, CaptureBox.CreateWindowUnion(),
                CaptureBox.CreateCleanup(new CaptureOptions(course.Root, course.Clock)), encoder,
                retirement ?? new ControlledVideoRetirement(), qualifier ?? new UnstartedQualification(),
                qualifierRetirement ?? new ControlledQualificationRetirement(),
                ReviewReadsBox.CreateCompleteness(), new ControlledProcessRead(),
                new ControlledHostClock(course.Activation().Host));
            Assert.NotNull(worker.Recovery);
            return worker.Recovery;
        }

        //◆ Scope:        The rebuild-only composition uses real frame cleanup and an unestablished encoder and
        //◆               qualifier. It returns the actual Pending arm.
        private static IRecovery Worker(ReadSelectionRecordCourse course, ExecutionFactsOffer facts)
        {
            var options = new WorkerOptions(course.Root, course.RootPath, 16, null, course.Clock);
            WorkerObligationsOffer worker = ExecutionObligationsBox.CreateWorker(options, facts.Courses,
                facts.Read, facts.Outcome, CaptureBox.CreateWindowUnion(),
                CaptureBox.CreateCleanup(new CaptureOptions(course.Root, course.Clock)), new UnstartedEncoder(),
                new ControlledVideoRetirement(), new UnstartedQualification(),
                new ControlledQualificationRetirement(), ReviewReadsBox.CreateCompleteness(),
                new ControlledProcessRead(), new ControlledHostClock(course.Activation().Host));
            Assert.NotNull(worker.Recovery);
            return worker.Recovery;
        }

        private static void Owed(IRecovery recovery, ReadSelectionRecordCourse course, ExecutionFactsOffer facts)
        {
            ReconcileAnswer owed = Reconciled(recovery, course, ReconcileStatus.Pending);
            Assert.False(owed.NativeCustodyOwed,
                "this pass gave its record course back, so it must disclose no remaining native custody");
            GivenBack(course, facts);
        }

        //◆ BoundInference:
        //◆   From:       Pending with NativeCustodyOwed from a pass that asked its job's media step after giving its
        //◆               course back, then the origin's own deny-writer read acquiring.
        //◆   Warrants:   The disclosed custody is that media attempt's, carried on an unopened course, not the record
        //◆               writer's.
        private static void OwedWithMedia(IRecovery recovery, ReadSelectionRecordCourse course,
            ExecutionFactsOffer facts)
        {
            ReconcileAnswer owed = Reconciled(recovery, course, ReconcileStatus.Pending);
            Assert.True(owed.NativeCustodyOwed,
                "this pass holds the media attempt it asked after giving its course back, so it must disclose it");
            GivenBack(course, facts);
        }

        private static void Relinquished(IRecovery recovery, ReadSelectionRecordCourse course,
            ExecutionFactsOffer facts)
        {
            ReconcileAnswer given = Reconciled(recovery, course, ReconcileStatus.Pending);
            Assert.False(given.NativeCustodyOwed,
                "this pass reached its releasable branch, so it must disclose no remaining native custody");
            Assert.NotNull(GivenBack(course, facts).Handoff);
        }

        //◆ Precondition: Requires this record's own origin exclusion query, which establishes actual live
        //◆               release and never infers it from readable files at a copied root.
        private static ReleaseRead GivenBack(ReadSelectionRecordCourse course, ExecutionFactsOffer facts)
        {
            SourceRead sources = facts.Read.ReadSources(course.Root, course.Binding, course.Cut(),
                CancellationToken.None);
            Assert.True(sources.Status == RecordReadStatus.Read,
                "the record's own source read answered " + sources.Status + "/" + sources.Fault);
            ReleaseRead exclusion = facts.Read.ReadReleasedHandoff(course.Binding, sources.Commands,
                course.Cut(), CancellationToken.None);
            Assert.Equal(ReleaseReadStatus.WriterExcluded, exclusion.Status);
            return exclusion;
        }

        private static ReconcileAnswer Reconciled(IRecovery recovery, ReadSelectionRecordCourse course,
            ReconcileStatus expected)
        {
            ReconcileAnswer answer = recovery.ReconcileExecution(
                new ReconcileRequest(course.Binding, null, course.Cut()), CancellationToken.None);
            Assert.True(answer.Status == expected,
                "this pass answered " + answer.Status + " where " + expected + " was expected; its own reason is "
                    + (answer.Reason == null ? "absent" : "\"" + answer.Reason + "\"")
                    + ", NativeCustodyOwed=" + answer.NativeCustodyOwed
                    + ", pending=" + Pending(answer)
                    + ", owned root " + course.OwnedRoot);
            return answer;
        }

        private static string Pending(ReconcileAnswer answer)
        {
            if (answer.Pending.IsDefault || answer.Pending.Length == 0) return "none";
            string named = string.Empty;
            for (int at = 0; at < answer.Pending.Length; at++)
                named = named.Length == 0 ? answer.Pending[at].ToString() : named + "+" + answer.Pending[at];
            return named;
        }

        private static string[] Names(ImmutableArray<string> names)
        {
            if (names.IsDefault) return new string[0];
            var copied = new string[names.Length];
            for (int at = 0; at < names.Length; at++) copied[at] = names[at];
            return copied;
        }

        private static string[] JobIds(VideoJob[] jobs)
        {
            var ids = new string[jobs.Length];
            for (int at = 0; at < jobs.Length; at++) ids[at] = jobs[at].JobId;
            return ids;
        }

        private static VideoJob[] PersistedJobs(ReadSelectionRecordCourse course, ExecutionFactsOffer facts)
        {
            SourceRead sources = facts.Read.ReadSources(course.Root, course.Binding, course.Cut(),
                CancellationToken.None);
            Assert.True(sources.Status == RecordReadStatus.Read,
                "the record's own source read answered " + sources.Status + "/" + sources.Fault);
            if (sources.Evidence == null) return new VideoJob[0];
            RecordReadStatus opened = facts.Read.OpenEvidence(course.Root, sources.Evidence,
                out IEvidenceFactReader reader, out _, out _, course.Cut(), CancellationToken.None);
            Assert.True(opened == RecordReadStatus.Read, "the record's evidence reader answered " + opened);
            var found = new VideoJob[sources.Evidence.LastSequence + 1];
            int held = 0;
            try
            {
                while (true)
                {
                    EvidencePage page = reader.ReadNext(1, sources.Evidence.End, course.Cut(),
                        CancellationToken.None);
                    if (page == null || page.Facts.IsDefault) break;
                    for (int at = 0; at < page.Facts.Length; at++)
                    {
                        RecordedEvidence row = page.Facts[at];
                        if (row == null || row.Kind != EvidenceFactKind.Job || row.Job == null) continue;
                        found[held] = row.Job;
                        held++;
                    }
                    if (page.Status != RecordReadStatus.Read) break;
                }
            }
            finally
            {
                ReaderCloseAnswer released = reader.Close(course.Cut(), CancellationToken.None);
                Assert.True(released.Status == ReaderCloseStatus.Retired,
                    "this case's own evidence reader was not released: " + released.Status + "/"
                        + released.Fault);
            }
            var exact = new VideoJob[held];
            for (int at = 0; at < held; at++) exact[at] = found[at];
            return exact;
        }

        private static QualifiedArtifact[] PersistedArtifacts(ReadSelectionRecordCourse course,
            ExecutionFactsOffer facts)
        {
            var found = new System.Collections.Generic.List<QualifiedArtifact>();
            foreach (RecordedEvidence row in PersistedRows(course, facts))
                if (row.Kind == EvidenceFactKind.QualifiedArtifact && row.Artifact != null)
                    found.Add(row.Artifact);
            return found.ToArray();
        }

        private static JobProgress[] PersistedProgress(ReadSelectionRecordCourse course,
            ExecutionFactsOffer facts)
        {
            var found = new System.Collections.Generic.List<JobProgress>();
            foreach (RecordedEvidence row in PersistedRows(course, facts))
                if (row.Kind == EvidenceFactKind.JobProgress && row.JobProgress != null)
                    found.Add(row.JobProgress);
            return found.ToArray();
        }

        private static RecordedCommand[] PersistedCommands(ReadSelectionRecordCourse course,
            ExecutionFactsOffer facts)
        {
            var rows = new System.Collections.Generic.List<RecordedCommand>();
            SourceRead sources = facts.Read.ReadSources(course.Root, course.Binding, course.Cut(),
                CancellationToken.None);
            Assert.True(sources.Status == RecordReadStatus.Read,
                "the record's own source read answered " + sources.Status + "/" + sources.Fault);
            RecordReadStatus opened = facts.Read.OpenCommands(course.Root, sources.Commands,
                out ICommandFactReader reader, course.Cut(), CancellationToken.None);
            Assert.True(opened == RecordReadStatus.Read, "the record's commands reader answered " + opened);
            try
            {
                while (true)
                {
                    CommandPage page = reader.ReadNext(1, sources.Commands.End, course.Cut(),
                        CancellationToken.None);
                    if (page == null || page.Facts.IsDefault) break;
                    for (int at = 0; at < page.Facts.Length; at++)
                        if (page.Facts[at] != null) rows.Add(page.Facts[at]);
                    if (page.Status != RecordReadStatus.Read) break;
                }
            }
            finally
            {
                ReaderCloseAnswer released = reader.Close(course.Cut(), CancellationToken.None);
                Assert.True(released.Status == ReaderCloseStatus.Retired,
                    "this case's own commands reader was not released: " + released.Status + "/"
                        + released.Fault);
            }
            return rows.ToArray();
        }

        private static System.Collections.Generic.List<RecordedEvidence> PersistedRows(
            ReadSelectionRecordCourse course, ExecutionFactsOffer facts)
        {
            var rows = new System.Collections.Generic.List<RecordedEvidence>();
            SourceRead sources = facts.Read.ReadSources(course.Root, course.Binding, course.Cut(),
                CancellationToken.None);
            Assert.True(sources.Status == RecordReadStatus.Read,
                "the record's own source read answered " + sources.Status + "/" + sources.Fault);
            if (sources.Evidence == null) return rows;
            RecordReadStatus opened = facts.Read.OpenEvidence(course.Root, sources.Evidence,
                out IEvidenceFactReader reader, out _, out _, course.Cut(), CancellationToken.None);
            Assert.True(opened == RecordReadStatus.Read, "the record's evidence reader answered " + opened);
            try
            {
                while (true)
                {
                    EvidencePage page = reader.ReadNext(1, sources.Evidence.End, course.Cut(),
                        CancellationToken.None);
                    if (page == null || page.Facts.IsDefault) break;
                    for (int at = 0; at < page.Facts.Length; at++)
                        if (page.Facts[at] != null) rows.Add(page.Facts[at]);
                    if (page.Status != RecordReadStatus.Read) break;
                }
            }
            finally
            {
                ReaderCloseAnswer released = reader.Close(course.Cut(), CancellationToken.None);
                Assert.True(released.Status == ReaderCloseStatus.Retired,
                    "this case's own evidence reader was not released: " + released.Status + "/"
                        + released.Fault);
            }
            return rows;
        }

        private static void Committed(string step, FactWriteAnswer answer)
        {
            Assert.True(answer.Status == FactWriteStatus.Committed,
                "the real record did not commit " + step + ": " + answer.Status + "/" + answer.Fault);
        }
    }
}
