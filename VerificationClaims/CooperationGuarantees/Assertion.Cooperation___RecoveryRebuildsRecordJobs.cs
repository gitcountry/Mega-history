//◆ Recovery rebuilds a real record's closed-capture jobs as persisted Job rows and releases its own courses.
//◆ Best-known arts: public-composition cooperation test; real append log; crash-consistent later-writer rebuild.
//◇ Minimal sufficiency: the existing owned record course plus the two public boxes; no substitute record.
using System;
using System.Collections.Immutable;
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
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.TestExecutionReview.Serves_ReviewReads;
using Xunit;
namespace Mega.Tests.CooperationGuarantees
{
    //◆ Proof scope: the real join from the background worker's recovery to the real execution record. A real live
    //◆ producer appends an accepted window and closes its capture through the public record box and departs; real
    //◆ recovery, composed through the public ExecutionObligationsBox.CreateWorker, then opens that same record as
    //◆ the later writer, discovers its accepted prefix pair, folds the real evidence and appends real Job rows
    //◆ that are read back from the record itself.
    //◆ The union is the real shared pure policy, obtained through CaptureBox.CreateWindowUnion, so the jobs the
    //◆ record persists here are the ones that policy actually derives. These cases state only what any correct
    //◆ union must give for their own windows — overlapping windows of one domain form one job covering both —
    //◆ and assert nothing about how it merges, splits or separates domains beyond that.
    //◆ The first three cases START no media work and configure no publication destination, so each pass folds
    //◆ and rebuilds truthfully and then answers Pending naming the arm it could not finish. None of them is a
    //◆ settled Reconcile, and none of them claims one.
    //◇ Their encoder and qualifier are present but answer their own UNESTABLISHED standing, because the
    //◇ composed recovery now requires every collaborator the shipping composition supplies. That is the same
    //◇ disclosure these cases always made, reached through a real unestablished answer instead of an absent
    //◇ surface; nothing is encoded, certified or published by them.
    //◆ The last case does supply them, and is the one full-spine claim here: real record, real shared assessor,
    //◆ real WorkFiles publication, real union — with the ENCODER controlled. It writes known bytes to the
    //◆ scratch the real WorkFiles itself named, instead of encoding frames. So the no-replace publication, the
    //◆ record writes and the assessment are real; the encode is not, and a real native encode is still due.
    public sealed class RecoveryRebuildsRecordJobsCooperationTest
    {
        private const string WindowId = "window-recovered-1";
        private const string OverlappedId = "window-recovered-2";
        private const string ProfileDigest = "profile-digest-coop";
        private const string Cause = "deadline-recovered-1";
        //◆ The one raw input the reclamation case holds, by its own recorded identity and contained path.
        private const string HeldFrameId = "frame-held-recovered-1";
        private const string HeldFramePath = "frames/held-recovered-1.jpg";
        //◆ Bounds, not expected pass counts: the terminal, the encode and the reclamation each need their own
        //◆ fold, and the extra held passes state that a refused removal stays owed rather than settling.
        private const int HeldPasses = 4;
        private const int ReleasedPasses = 3;

        //◆ The jobs a departed producer never defined become persisted Job rows of its own record, appended once,
        //◆ with the recovery courses released afterwards.
        [Fact]
        public void Recovery_RebuildsTheClosedCapturesJobsAsPersistedRecordRows_AndReleasesItsCourses()
        {
            new ReadSelectionRecordCourse("RecoveryRebuildsRecordJobs").Run(course =>
            {
                ExecutionFactsOffer facts = course.Records();
                WriteClosedCapture(course, facts, Overlapping(course, WindowId, 100L, 600L));

                IRecovery recovery = Worker(course, facts);
                //◆ The pass makes its real appends and then answers Pending, naming the arm it cannot reach.
                Owed(recovery, course);
                VideoJob[] persisted = PersistedJobs(course, facts);
                //◆ One closed window forms one job of the record's own rows, covering that window.
                Assert.Single(persisted);
                Assert.Equal(new[] { WindowId }, Names(persisted[0].WindowIds));

                //◆ An exact retry resumes the one accepted open and converges on the same persisted rows.
                Owed(recovery, course);
                Assert.Equal(JobIds(persisted), JobIds(PersistedJobs(course, facts)));

                //◆ Every course this recovery opened is actually released; nothing stays retained.
                Assert.Equal(ReconcileStatus.Settled,
                    recovery.Retire(course.Cut(), CancellationToken.None).Status);
                Assert.Empty(recovery.ReadRetainedBindings());
            });
        }

        //◆ Two accepted windows of one domain that overlap, 100..600 and 250..500, are one closed job of this
        //◆ record covering both: the shared pure union derives it and the record persists exactly that one row.
        //◇ This states only what any correct union must give for these two windows, not how it merges; the
        //◇ derived job identity and bounds are the policy's own and are not asserted here.
        [Fact]
        public void Recovery_PersistsOneClosedJobRow_ForTwoOverlappingAcceptedWindows()
        {
            new ReadSelectionRecordCourse("RecoveryUnionsOverlappingWindows").Run(course =>
            {
                ExecutionFactsOffer facts = course.Records();
                WriteClosedCapture(course, facts, Overlapping(course, WindowId, 100L, 600L),
                    Overlapping(course, OverlappedId, 250L, 500L));

                IRecovery recovery = Worker(course, facts);
                Owed(recovery, course);

                VideoJob[] persisted = PersistedJobs(course, facts);
                Assert.Single(persisted);
                //◆ Both accepted windows belong to that one job; neither is dropped and neither is split out.
                string[] covered = Names(persisted[0].WindowIds);
                Assert.Equal(2, covered.Length);
                Assert.Contains(WindowId, covered);
                Assert.Contains(OverlappedId, covered);

                Assert.Equal(ReconcileStatus.Settled,
                    recovery.Retire(course.Cut(), CancellationToken.None).Status);
            });
        }

        //◆ A real capture the producer never closed names no closed window set, so recovery persists no Job row
        //◆ at all. An unclosed capture is not an empty healthy completed set.
        [Fact]
        public void Recovery_PersistsNoJobRow_WhenTheRealCaptureWasNeverClosed()
        {
            new ReadSelectionRecordCourse("RecoveryLeavesUnclosedCapture").Run(course =>
            {
                ExecutionFactsOffer facts = course.Records();
                WriteWindowWithoutClosing(course, facts, Overlapping(course, WindowId, 100L, 600L));

                IRecovery recovery = Worker(course, facts);
                Owed(recovery, course);

                Assert.Empty(PersistedJobs(course, facts));
                Assert.Equal(ReconcileStatus.Settled,
                    recovery.Retire(course.Cut(), CancellationToken.None).Status);
            });
        }

        //◇ The host absence is a seeded observation; the record, takeover and job derivation are real.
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
                Owed(recovery, course);
                Owed(recovery, course);
                Owed(recovery, course);
                Owed(recovery, course);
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
                Owed(recovery, course);
                RecordedCommand terminal = Assert.Single(Array.FindAll(PersistedCommands(course, facts),
                    row => row.Terminal != null));
                Assert.Equal(TerminalOutcome.Interrupted, terminal.Terminal.Outcome);
                Assert.Equal(ReconcileStatus.Settled, recovery.Retire(course.Cut(), CancellationToken.None).Status);
            });
        }

        //◆ One real live producer: it activates, records its boundary cause and each window, closes its capture
        //◆ naming exactly those windows and departs by releasing both streams. It defines no job, so recovery is
        //◆ the first writer to form them.
        private static void WriteClosedCapture(ReadSelectionRecordCourse course, ExecutionFactsOffer facts,
            params WindowFact[] windows)
        {
            Windows(course, facts, windows);
            var named = new string[windows.Length];
            for (int at = 0; at < windows.Length; at++) named[at] = windows[at].WindowId;
            Committed("close capture", facts.Capture.CloseCapture(
                new CaptureClosure("cc-recovered-1", 1L, course.Observed(700L), CaptureClosureReason.Deadline,
                    ImmutableArray.Create(named), ImmutableArray<string>.Empty, ImmutableArray<string>.Empty),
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

        //◆ One accepted window of this execution's own domain and profile over an exact source interval, so the
        //◆ shared union sees two real overlapping windows rather than fixture defaults. It promises an
        //◆ established EMPTY frame set, so nothing of it is ever eligible for reclamation.
        private static WindowFact Overlapping(ReadSelectionRecordCourse course, string windowId, long from,
            long to)
        {
            return Overlapping(course, windowId, from, to, ImmutableArray<FrameReference>.Empty);
        }

        //◆ That same accepted window carrying exactly the raw input frames it promises, so one window shape has
        //◆ one owner here and a case that needs a real eligible input states it rather than defaulting to none.
        private static WindowFact Overlapping(ReadSelectionRecordCourse course, string windowId, long from,
            long to, ImmutableArray<FrameReference> frames)
        {
            return new WindowFact(windowId, null, TriggerClass.ExecutionTimeout,
                course.VideoObligation(TriggerClass.ExecutionTimeout), ProfileDigest, course.Observed(from),
                course.Observed(to), false, course.Observed(from), frames,
                ImmutableArray<MissingExtent>.Empty, Cause);
        }

        //◆ The producer's exclusion and handles are gone, as a departed process's would be, so recovery can
        //◆ actually become this record's later writer.
        private static void Departed(ReadSelectionRecordCourse course, ExecutionFactsOffer facts)
        {
            RecordCloseAnswer closed = facts.Control.Close(course.Cut(), CancellationToken.None);
            Assert.True(closed.CommandsClosed && closed.EvidenceClosed,
                "the live producer did not release both streams, so recovery could not become the later writer: "
                    + closed.Fault);
        }

        //◆ Real recovery through the public worker composition only, over this same root, record course factory
        //◆ The real producer recorded its own cause and NO terminal, then departed. Real recovery, as the
        //◆ positively exclusive later writer, records ONE genuinely new observation that the live ownership
        //◆ ended, carrying the terminal the REAL shared policy elected from that original cause.
        //◆ Everything here is the real record: the original row's own bytes stay exactly as its producer wrote
        //◆ them, the new row is a different identity naming it, the latched terminal's basis still points at
        //◆ the original cause, and a second pass appends nothing because that terminal is the fence.
        [Fact]
        public void Recovery_RecordsItsOwnOwnershipEnd_WithoutRewritingTheRealOriginalCause()
        {
            new ReadSelectionRecordCourse("RecoveryTakesOverOwnership").Run(course =>
            {
                ExecutionFactsOffer facts = course.Records();
                WriteClosedCapture(course, facts, Overlapping(course, WindowId, 100L, 600L));
                IRecovery recovery = Worker(course, facts);
                Owed(recovery, course);

                RecordedCommand[] rows = PersistedCommands(course, facts);
                RecordedCommand original = null;
                RecordedCommand ended = null;
                for (int at = 0; at < rows.Length; at++)
                {
                    if (rows[at].Lifecycle == null) continue;
                    if (string.Equals(rows[at].Lifecycle.Identity, Cause)) original = rows[at];
                    else if (rows[at].Lifecycle.Kind == LifecycleFactKind.LiveOwnershipEnded) ended = rows[at];
                }
                //◆ The original cause is untouched: its own kind stands and it still carries no terminal.
                Assert.NotNull(original);
                Assert.Equal(LifecycleFactKind.Deadline, original.Lifecycle.Kind);
                Assert.Null(original.Terminal);
                //◆ One new ownership-end row, a different identity that names the original cause, claiming no
                //◆ boundary, observation or effect of its own.
                Assert.NotNull(ended);
                Assert.NotEqual(Cause, ended.Lifecycle.Identity);
                Assert.Contains(Cause, ended.Lifecycle.Identity);
                Assert.Equal(BoundaryKind.None, ended.Lifecycle.Boundary);
                Assert.Equal(BoundaryObservationKind.None, ended.Lifecycle.Observation);
                Assert.Equal(ObservedEffect.None, ended.Lifecycle.Effect);
                //◆ The terminal the REAL policy elected, latched by that row, still names the ORIGINAL cause.
                Assert.NotNull(ended.Terminal);
                Assert.Equal(Cause, ended.Terminal.Basis.FactId);

                //◆ Healthy retry: the fence owns only the outcome, so pass 2's own new rows are inert
                //◆  Participant observations; a third pass then converges and appends nothing further.
                Owed(recovery, course);
                RecordedCommand[] retried = PersistedCommands(course, facts);
                RecordedCommand latched = Assert.Single(Array.FindAll(retried, row => row.Terminal != null));
                Assert.Equal(ended.Lifecycle.Identity, latched.Lifecycle.Identity);
                Assert.Equal(Cause, latched.Terminal.Basis.FactId);
                Assert.Equal(LifecycleFactKind.Deadline, Assert.Single(Array.FindAll(retried,
                    row => row.Lifecycle != null && string.Equals(row.Lifecycle.Identity, Cause))).Lifecycle.Kind);
                for (int at = rows.Length; at < retried.Length; at++)
                {
                    Assert.Equal(LifecycleFactKind.Participant, retried[at].Lifecycle.Kind);
                    Assert.Null(retried[at].Terminal);
                }
                Owed(recovery, course);
                Assert.Equal(retried.Length, PersistedCommands(course, facts).Length);

                Assert.Equal(ReconcileStatus.Settled,
                    recovery.Retire(course.Cut(), CancellationToken.None).Status);
            });
        }

        //◆ A job this record never produced an output for is actually encoded and published, over the real
        //◆ record, the real WorkFiles and the real shared union, with only the encoder controlled.
        //◆ What this states: recovery asks the production WorkFiles for this attempt's own scratch, hands that
        //◆ exact locator to the producer, publishes the file that appears there by the real no-replace
        //◆ publication, and records a real QualifiedArtifact naming exactly those bytes before the real
        //◆ Completed observation that stands on it. A second pass then starts no second attempt.
        //◇ The encode is controlled, so this is no claim about media timelines, encoder capacity or native
        //◇ tails. It is a claim about the ownership and order of everything above the encoder.
        [Fact]
        public void Recovery_EncodesAndPublishesItsOwnJob_ThroughTheRealRecordAndFiles()
        {
            new ReadSelectionRecordCourse("RecoveryPublishesEncodedJob").Run(course =>
            {
                ExecutionFactsOffer facts = course.Records();
                WriteClosedCapture(course, facts, Overlapping(course, WindowId, 100L, 600L));
                var encoder = new ControlledEncoder(new byte[] { 7, 7, 7, 7, 7, 7, 7, 7 });
                IRecovery recovery = Spine(course, facts, encoder);

                //◆ The terminal write requires a fresh fold before media work can proceed.
                Reconciled(recovery, course, ReconcileStatus.Pending);
                Assert.Empty(encoder.Wrote);
                RecordedCommand accepted = Assert.Single(Array.FindAll(PersistedCommands(course, facts),
                    row => row.Terminal != null));
                Assert.Equal(Cause, accepted.Terminal.Basis.FactId);
                Reconciled(recovery, course, ReconcileStatus.Pending);
                string scratch = Assert.Single(encoder.Wrote);
                //◆ The scratch was the production file surface's own contained name under this execution's own
                //◆ root, not a path this test or recovery invented.
                Assert.StartsWith(course.OwnedRoot, scratch, StringComparison.OrdinalIgnoreCase);
                Assert.False(File.Exists(scratch), "the no-replace publication must have moved the scratch");

                //◆ The record itself now holds a qualified artifact of exactly the published bytes and a
                //◆ Completed observation naming that same artifact.
                ContentBinding produced = ControlledEncoder.Binding(new byte[] { 7, 7, 7, 7, 7, 7, 7, 7 });
                QualifiedArtifact artifact = Assert.Single(PersistedArtifacts(course, facts));
                Assert.Equal(produced.Length, artifact.Content.Length);
                Assert.Equal(produced.Sha256, artifact.Content.Sha256);
                Assert.NotNull(artifact.SourceDigest);
                JobProgress completed = Assert.Single(PersistedProgress(course, facts));
                Assert.Equal(JobStanding.Completed, completed.Standing);
                Assert.Equal(artifact.ArtifactId, completed.Output.ArtifactId);
                //◆ The published file stands where the record says it does. The recorded path is relative to
                //◆ this EXECUTION's own folder under the storage root the activation named — not to the case's
                //◆ owned temporary directory, which is the root's own parent and names nothing in the record.
                Assert.True(File.Exists(Published(course, artifact.RelativePath)),
                    "the artifact's own relative path must name the published file");

                //◆ After media settles, the shared assessor decides. The record is finalized on
                //◆ its own verdict and the finalized pair is published. This is the whole spine settling.
                Reconciled(recovery, course, ReconcileStatus.Settled);
                //◆ No second attempt of a job whose completion already stands, and NO verification of it
                //◆ either: this job's own window promises an established empty frame set, so no raw input is
                //◆ eligible for reclamation and nothing gives recovery an obligation to confirm that output.
                //◆ Verification happens only where a deletion would otherwise stand on it.
                Assert.Single(encoder.Wrote);
                Assert.Equal(0, encoder.Verifications);
                Assert.Single(PersistedProgress(course, facts));

                //◆ The record's own finalization, read back from the record. Its completeness is the REAL
                //◆ assessor's verdict over this execution's actual evidence — Owed or Degraded here, never a
                //◆ Complete nothing established — and it binds the exact Evidence prefix that was assessed.
                SourceRead settled = facts.Read.ReadSources(course.Root, course.Binding, course.Cut(),
                    CancellationToken.None);
                Assert.NotNull(settled.Finalized);
                Assert.NotEqual(EvidenceCompleteness.Complete, settled.Finalized.Completeness);
                Assert.Equal(settled.Evidence.End, settled.Finalized.Evidence.End);
                Assert.Equal(settled.Evidence.ChainDigest, settled.Finalized.Evidence.ChainDigest);
                //◆ And the configured namespace this execution was published into actually stands, holding the
                //◆ copied pair rather than an empty name.
                //◆ The published namespace is read back through the PUBLIC read, binding the configured
                //◆ DESTINATION as the physical root and this execution's own original binding — which is the
                //◆ one meaning of a sealed namespace. No directory is listed and no stream location is guessed.
                SourceRead received = facts.Read.ReadSources(new StorageRoot(course.PublicationRoot),
                    course.Binding, course.Cut(), CancellationToken.None);
                Assert.NotNull(received.Finalized);
                Assert.Equal(settled.Evidence.ChainDigest, received.Evidence.ChainDigest);
                Assert.Equal(settled.Finalized.Terminal.FactId, received.Finalized.Terminal.FactId);
                //◆ The real record COMMITTED this recording's logical closure, carrying the accepted terminal's
                //◆ own basis, and the finalization stands on it rather than beside it.
                ReviewReadsOffer local = ReviewReadsBox.Create(course.Root, facts.Read,
                    new ReviewReadLimits(2, 256, 64, 8 * 1024 * 1024, 16, 1024 * 1024), TimeProvider.System);
                try
                {
                    ReviewAnswer review = local.Review.OpenReview(new OpenReviewRequest(course.Binding, course.Cut()),
                        CancellationToken.None);
                    Assert.Equal(ReviewStatus.Found, review.Status);
                    Assert.True(review.Final);
                    Assert.Contains(PendingWorkReason.HandoffOwed, review.Readiness.Pending);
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
                //◆ And the sealed namespace carries the PAYLOAD, not only the pair that names it: the exact
                //◆ bytes, at the one path the artifact's own recorded relative path names beneath the
                //◆ destination and this execution — with NO second execution segment inside the namespace.
                //◇ These are the controlled encoder's eight bytes, not a native MP4. This states that the copy
                //◇ carried the exact accepted content, never that those bytes decode as video.
                //◇ One known path is read; nothing is enumerated, so a missing payload fails here rather than
                //◇ being hidden by some other file happening to be present.
                string carried = Path.Combine(course.PublicationRoot,
                    course.Binding.ExecutionId.ToLowerInvariant(),
                    artifact.RelativePath.Replace('/', Path.DirectorySeparatorChar));
                Assert.True(File.Exists(carried),
                    "the sealed namespace must carry the payload its own pair names: " + carried);
                Assert.Equal(produced.Sha256, ControlledEncoder.Binding(File.ReadAllBytes(carried)).Sha256);
                //◆ The emptied stage shell was released by the caller that owns it, so this execution's own
                //◆ namespace is the ONLY thing standing under the configured parent. No private stage name is
                //◆ spelled out here: what is claimed is that nothing was left behind beside the namespace.
                Assert.Equal(new[] { course.Binding.ExecutionId.ToLowerInvariant() },
                    Named(Directory.GetDirectories(course.PublicationRoot)));

                Assert.Equal(ReconcileStatus.Settled,
                    recovery.Retire(course.Cut(), CancellationToken.None).Status);
            });
        }

        //◆ A removal this platform DENIED is not an established absence. While one real input of a completed job
        //◆ cannot be deleted, this record holds no absence row for it and nothing is sealed over it; once the
        //◆ holder lets go, an ordinary later pass establishes exactly ONE Absent row over the same output.
        //◇ Scope: one denied removal of one frame, with only the encode controlled as in the publishing case
        //◇ above. No media, cut-between-steps, shared-frame, second-execution or shipping claim is made.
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

                //◆ Opened BEFORE the first pass, so no pass of this worker ever sees an unheld input: read
                //◆ access and no FileShare.Delete, which this case owns and releases itself.
                FileStream holder = new FileStream(locator, FileMode.Open, FileAccess.Read, FileShare.Read);
                ReconcileAnswer retired = null;
                try
                {
                    JobProgress completion = null;
                    QualifiedArtifact output = null;
                    for (int pass = 1; pass <= HeldPasses; pass++)
                    {
                        ReconcileAnswer answer = recovery.ReconcileExecution(
                            new ReconcileRequest(course.Binding, course.Cut()), CancellationToken.None);
                        //◆ Each pass names runnable or blocked work by its own typed status. Settled would seal
                        //◆ this execution over an input whose reclamation nothing established.
                        Assert.True(answer.Status == ReconcileStatus.Pending
                                || answer.Status == ReconcileStatus.Unavailable,
                            "held pass " + pass + " answered " + answer.Status + "/" + Pending(answer)
                                + " while this execution's own input reclamation was owed; its reason is "
                                + (answer.Reason == null ? "absent" : "\"" + answer.Reason + "\""));
                        //◆ Reclamation is reached only once the completion is folded, which is a later pass's
                        //◆ own fold, so the claims below are made at the pass that actually attempted it.
                        if (encoder.Verifications == 0) continue;
                        //◆ Established first: the completion and its qualified output stand, the published
                        //◆ output is there, and the input this pass could not remove is still present.
                        completion = Assert.Single(PersistedProgress(course, facts));
                        Assert.Equal(JobStanding.Completed, completion.Standing);
                        Assert.NotNull(completion.Output);
                        output = Assert.Single(PersistedArtifacts(course, facts));
                        Assert.Equal(completion.Output.ArtifactId, output.ArtifactId);
                        Assert.True(File.Exists(Published(course, output.RelativePath)),
                            "the completed output's own relative path must name the published file");
                        Assert.True(File.Exists(locator),
                            "the refused input must still stand after held pass " + pass + ": " + locator);
                        //◆ Decisive: a removal the filesystem refused leaves the reclamation OWED, so NO
                        //◆ absence row of that frame stands. A red here names the Disposition persisted.
                        InputAbsence[] attempted = PersistedAbsences(course, facts);
                        Assert.True(attempted.Length == 0, "held pass " + pass + " left "
                            + Dispositions(attempted)
                            + " for an input it did not remove, which still stands at " + locator);
                        //◆ And nothing is sealed over it: a finalized prefix refuses every later Evidence row,
                        //◆ so this execution's owed reclamation could then never be recorded at all.
                        Assert.True(facts.Read.ReadSources(course.Root, course.Binding, course.Cut(),
                                CancellationToken.None).Finalized == null,
                            "held pass " + pass + " sealed this execution's prefix while its own input"
                                + " reclamation was owed");
                    }
                    Assert.True(encoder.Verifications > 0,
                        "no held pass reached reclamation, so nothing was refused: the completed output was"
                            + " never confirmed and the eligible input was never attempted");
                    Assert.Single(encoder.Wrote);

                    //◆ Ordinary release by this case, the owner of the handle: no wait, no sleep, no kill.
                    holder.Dispose();

                    //◆ A later eligible pass now removes it and the stable prefix settles, within a bound.
                    ReconcileStatus reached = ReconcileStatus.Pending;
                    for (int pass = 1; pass <= ReleasedPasses && reached != ReconcileStatus.Settled; pass++)
                    {
                        ReconcileAnswer answer = recovery.ReconcileExecution(
                            new ReconcileRequest(course.Binding, course.Cut()), CancellationToken.None);
                        reached = answer.Status;
                        Assert.True(reached == ReconcileStatus.Pending || reached == ReconcileStatus.Settled,
                            "the released pass " + pass + " answered " + reached + "/" + Pending(answer)
                                + ", reason " + (answer.Reason == null ? "absent" : "\"" + answer.Reason + "\""));
                    }
                    Assert.Equal(ReconcileStatus.Settled, reached);

                    //◆ Exactly ONE established absence, of this frame, naming the completion it stands on — and
                    //◆ the file is actually gone from the one path this case held, which is what establishes
                    //◆ that the hold and the production removal named the same input.
                    InputAbsence established = Assert.Single(PersistedAbsences(course, facts));
                    Assert.Equal(Disposition.Absent, established.Absence);
                    Assert.Equal(HeldFrameId, established.FrameId);
                    Assert.Equal(HeldFramePath, established.RelativePath);
                    Assert.Equal(completion.JobId, established.CompletedJobId);
                    Assert.False(File.Exists(locator),
                        "an established absence must name a file that is actually gone: " + locator);

                    //◆ The same qualified output, unchanged and still standing: no second encode and no
                    //◆ re-derived artifact came out of the refusal or the retry.
                    QualifiedArtifact after = Assert.Single(PersistedArtifacts(course, facts));
                    Assert.Equal(output.ArtifactId, after.ArtifactId);
                    Assert.Equal(output.Content.Sha256, after.Content.Sha256);
                    Assert.True(File.Exists(Published(course, after.RelativePath)),
                        "the reused artifact's own relative path must still name the published file");
                    JobProgress kept = Assert.Single(PersistedProgress(course, facts));
                    Assert.Equal(JobStanding.Completed, kept.Standing);
                    Assert.Equal(completion.AttemptId, kept.AttemptId);
                    Assert.Single(encoder.Wrote);

                    //◆ And the seal binds exactly the prefix that now holds the established absence.
                    SourceRead settled = facts.Read.ReadSources(course.Root, course.Binding, course.Cut(),
                        CancellationToken.None);
                    Assert.NotNull(settled.Finalized);
                    Assert.Equal(settled.Evidence.End, settled.Finalized.Evidence.End);
                    Assert.Equal(settled.Evidence.ChainDigest, settled.Finalized.Evidence.ChainDigest);
                }
                finally
                {
                    //◇ Disposal is idempotent, so the ordinary release above stands and a failed assertion still
                    //◇ gives up this case's own handle; the worker is retired here rather than asserted on, so
                    //◇ cleanup never replaces the original failure. Its answer is judged below.
                    holder.Dispose();
                    retired = recovery.Retire(course.Cut(), CancellationToken.None);
                }
                //◆ Every course this recovery opened is released, so the course's own confirmed cleanup — which
                //◆ removes this root and fails loudly if anything still holds it — is the ordinary later cleanup.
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
                            new ReconcileRequest(course.Binding, course.Cut()), CancellationToken.None);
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
                            new ReconcileRequest(course.Binding, course.Cut()), CancellationToken.None);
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

        //◆ One real raw input of this execution: the exact bytes this case writes, at the location this case's
        //◆ own contained resolver names — the storage ROOT the activation named, this execution's own folder,
        //◆ then the frame's relative path — bound to the actual SHA-256 of those bytes.
        //◇ The production file surface's own locator is internal to its assembly and not visible from this test
        //◇ home, so that path identity is not assumed: the refused pass leaves THIS file standing and the later
        //◇ eligible pass removes THIS file, which is what establishes that both name one input.
        private static FrameReference Eligible(ReadSelectionRecordCourse course, out string locator)
        {
            locator = Published(course, HeldFramePath);
            Directory.CreateDirectory(Path.GetDirectoryName(locator));
            byte[] bytes = new byte[] { 3, 1, 4, 1, 5, 9, 2, 6 };
            File.WriteAllBytes(locator, bytes);
            return new FrameReference(HeldFrameId, HeldFramePath, ControlledEncoder.Binding(bytes), null,
                course.Observed(200L), course.Observed(200L), FrameRepresentation.Observed, 1L);
        }

        //◆ The absence rows that actually stand, each with its own persisted Disposition, so a failure states
        //◆ WHICH durable row the record holds rather than how many.
        private static string Dispositions(InputAbsence[] rows)
        {
            if (rows.Length == 0) return "no absence row";
            string named = string.Empty;
            for (int at = 0; at < rows.Length; at++)
                named = (at == 0 ? "" : named + " + ") + rows[at].FrameId + " persisted as " + rows[at].Absence;
            return named;
        }

        //◆ Every InputAbsence row this execution's real evidence stream now holds, in appended order.
        private static InputAbsence[] PersistedAbsences(ReadSelectionRecordCourse course,
            ExecutionFactsOffer facts)
        {
            var found = new System.Collections.Generic.List<InputAbsence>();
            foreach (RecordedEvidence row in PersistedRows(course, facts))
                if (row.Kind == EvidenceFactKind.InputAbsence && row.InputAbsence != null)
                    found.Add(row.InputAbsence);
            return found.ToArray();
        }

        //◆ A FRESH recovery composition — new custody, a new attempt slot and an encoder that has never acted —
        //◆ takes over the same real record and course after the first composition RETIRED and released its own.
        //◆ What this states: the durable artifact that record already holds is REUSED exactly as it stands. Its
        //◆ own identity and its own observation are not re-derived from the new composition's clock, no second
        //◆ encode of a job whose output is already published is started, and no deferral is forged for the
        //◆ attempt the retired composition owned.
        //◇ This is a NEW COMPOSITION over a released course, and that is all it claims. It is NOT an operating
        //◇ system worker loss: no process died, nothing was killed, and no OS death is simulated here. A
        //◇ genuinely interrupted worker is a different obligation and stays owed in its own ProductGoals case
        //◇ (AcceptedVideoWorkerLoss), which this case does not discharge or weaken.
        //◇ The old course is released by the first composition's OWN retirement, positively observed below. A
        //◇ fresh object alone would simply be refused Busy by the real writer exclusion the first one still
        //◇ held — which is correct, and is why that handover is made here rather than assumed.
        //◇ The replacement encoder is controlled and must do nothing at all, so this is a claim about what
        //◇ survives in the record, not about encoder behaviour.
        [Fact]
        public void Recovery_ReusesTheDurableArtifact_WhenAFreshCompositionTakesOverAReleasedCourse()
        {
            new ReadSelectionRecordCourse("RecoveryReusesArtifact").Run(course =>
            {
                ExecutionFactsOffer facts = course.Records();
                WriteClosedCapture(course, facts, Overlapping(course, WindowId, 100L, 600L));
                var first = new ControlledEncoder(new byte[] { 9, 9, 9, 9, 9, 9, 9, 9 });
                //◆ The first composition encodes, publishes and records this job's artifact and completion.
                IRecovery original = Spine(course, facts, first);
                Reconciled(original, course, ReconcileStatus.Pending);
                Assert.Empty(first.Wrote);
                RecordedCommand accepted = Assert.Single(Array.FindAll(PersistedCommands(course, facts),
                    row => row.Terminal != null));
                Assert.Equal(Cause, accepted.Terminal.Basis.FactId);
                Reconciled(original, course, ReconcileStatus.Pending);
                QualifiedArtifact durable = Assert.Single(PersistedArtifacts(course, facts));
                JobProgress standing = Assert.Single(PersistedProgress(course, facts));
                Assert.Equal(JobStanding.Completed, standing.Standing);
                Assert.Single(first.Wrote);

                //◆ That composition now retires and gives up its OWN resources. This is the real handover: the
                //◆ writer exclusion and the record course it held are released by its own retirement, and it is
                //◆ positively observed holding nothing afterwards rather than being assumed gone.
                Assert.Equal(ReconcileStatus.Settled,
                    original.Retire(course.Cut(), CancellationToken.None).Status);
                Assert.Empty(original.ReadRetainedBindings());

                //◆ Only now can a fresh composition open that course at all. Nothing of the first one's memory
                //◆ crosses over, and this encoder has never been asked for anything.
                var replacement = new ControlledEncoder(new byte[] { 1, 1, 1, 1, 1, 1, 1, 1 });
                IRecovery reborn = Spine(course, facts, replacement);
                Reconciled(reborn, course, ReconcileStatus.Settled);

                //◆ No second native course for a job whose output already stands, and the replacement's own
                //◆ different bytes were never written anywhere.
                Assert.Empty(replacement.Wrote);
                //◆ The recorded identity and the recorded observation are REUSED UNCHANGED. A fresh clock
                //◆ reading here would be the same identity with a different payload, which this record refuses
                //◆ for ever, and a re-derived identity would orphan the already published file.
                QualifiedArtifact after = Assert.Single(PersistedArtifacts(course, facts));
                Assert.Equal(durable.ArtifactId, after.ArtifactId);
                Assert.Equal(durable.Content.Sha256, after.Content.Sha256);
                Assert.Equal(durable.RelativePath, after.RelativePath);
                Assert.NotNull(after.Observed);
                Assert.Equal(durable.Observed.ReceiptTick, after.Observed.ReceiptTick);
                Assert.Equal(durable.Observed.UtcBefore, after.Observed.UtcBefore);
                //◆ One progress row still, with its own terminal observation and attempt: no deferral was
                //◆ forged for the retired composition's attempt, and the completion was not re-stamped.
                JobProgress kept = Assert.Single(PersistedProgress(course, facts));
                Assert.Equal(JobStanding.Completed, kept.Standing);
                Assert.Equal(standing.AttemptId, kept.AttemptId);
                Assert.Equal(standing.Observed.ReceiptTick, kept.Observed.ReceiptTick);
                //◆ Explicitly NOT the first-encode expectation: a verification would be owed only where a raw
                //◆ input deletion would stand on it. This job's window promises an established empty frame set,
                //◆ so nothing is reclaimable and the replacement is asked to confirm nothing.
                Assert.Equal(0, replacement.Verifications);
                //◆ The published file the FIRST composition produced still stands at the path the record names,
                //◆ under this execution's own folder beneath the storage root the activation named.
                Assert.True(File.Exists(Published(course, after.RelativePath)),
                    "the reused artifact's own relative path must still name the published file");

                Assert.Equal(ReconcileStatus.Settled,
                    reborn.Retire(course.Cut(), CancellationToken.None).Status);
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

        //◆ The leaf names of a set of directories, so a case states WHICH entries stand somewhere rather than
        //◆  how many, without spelling out any private path of another owner.
        private static string[] Named(string[] directories)
        {
            var names = new string[directories.Length];
            for (int at = 0; at < directories.Length; at++)
                names[at] = new DirectoryInfo(directories[at]).Name;
            Array.Sort(names, StringComparer.OrdinalIgnoreCase);
            return names;
        }

        //◆ The physical file a recorded execution-relative path actually names, traced from the production file
        //◆ surface's own composition: the storage ROOT the activation named, then this execution's own folder,
        //◆ then the recorded relative path.
        //◇ The case's owned temporary directory is that root's PARENT and names nothing in the record, so
        //◇ combining a recorded path with it skips the execution folder and finds no file. That is what the
        //◇ earlier form of these two assertions did, and it only surfaced once the encode arm began publishing.
        private static string Published(ReadSelectionRecordCourse course, string relativePath)
        {
            return Path.Combine(course.RootPath, course.Binding.ExecutionId.ToLowerInvariant(),
                relativePath.Replace('/', Path.DirectorySeparatorChar));
        }

        //◆ The whole spine's own composition: the real record courses/reader, outcome policy, union, shared
        //◆ completeness assessor and the real WorkFiles the production factory builds. Controlled seams: the
        //◆ encoder, both native retirements, qualification, and this host's process/clock identity.
        private static IRecovery Spine(ReadSelectionRecordCourse course, ExecutionFactsOffer facts,
            IVideoProcessing encoder)
        {
            //◆ The configured destination is this case's own short publication root (ReadSelectionRecordCourse's
            //◆  own field, not a directory beside the record bytes); see its own declaration for why it must be
            //◆  short and separate.
            var options = new WorkerOptions(course.Root, course.RootPath, TimeSpan.FromSeconds(30), 16,
                TimeSpan.FromSeconds(1), course.PublicationRoot, course.Clock);
            //◆ Every collaborator the shipping composition supplies is now required at construction, so this
            //◆  spine states each one as what it actually is HERE: the real frame cleanup over this case's own
            //◆  root, which sweeps only frames no accepted window or retained still promises; the two global
            //◆  native retirements, which own nothing in this claim and so truthfully answer Retired; and a
            //◆  qualification surface whose own standing stays unestablished, so no still of this claim is
            //◆  ever certified by it.
            WorkerObligationsOffer worker = ExecutionObligationsBox.CreateWorker(options, facts.Courses,
                facts.Read, facts.Outcome, CaptureBox.CreateWindowUnion(),
                CaptureBox.CreateCleanup(new CaptureOptions(course.Root, course.Clock)), encoder,
                new ControlledVideoRetirement(), new UnstartedQualification(),
                new ControlledQualificationRetirement(),
                ReviewReadsBox.CreateCompleteness(), new ControlledProcessRead(),
                new ControlledHostClock(course.Activation().Host));
            Assert.NotNull(worker.Recovery);
            return worker.Recovery;
        }

        //◆ and reader, with the real shared pure window union. The media this composition never starts is still
        //◆ not its subject: construction now requires every collaborator the shipping composition supplies, so
        //◆ each is stated as what it actually is here — the real cleanup over this case's own root, the two
        //◆ global retirements that own nothing and truthfully answer Retired, the real shared assessor, this
        //◆ host's own identity and clock, and an encoder and qualifier whose own standings stay UNESTABLISHED,
        //◆ so this pass still folds and rebuilds truthfully and then answers Pending naming the arm it could
        //◆ not finish. Nothing here is encoded, certified, published or swept into a success.
        private static IRecovery Worker(ReadSelectionRecordCourse course, ExecutionFactsOffer facts)
        {
            var options = new WorkerOptions(course.Root, course.RootPath, TimeSpan.FromSeconds(30), 16,
                TimeSpan.FromSeconds(1), null, course.Clock);
            WorkerObligationsOffer worker = ExecutionObligationsBox.CreateWorker(options, facts.Courses,
                facts.Read, facts.Outcome, CaptureBox.CreateWindowUnion(),
                CaptureBox.CreateCleanup(new CaptureOptions(course.Root, course.Clock)), new UnstartedEncoder(),
                new ControlledVideoRetirement(), new UnstartedQualification(),
                new ControlledQualificationRetirement(), ReviewReadsBox.CreateCompleteness(),
                new ControlledProcessRead(), new ControlledHostClock(course.Activation().Host));
            Assert.NotNull(worker.Recovery);
            return worker.Recovery;
        }

        //◆ Reaches recovery over the real record and asserts the ONE outcome this pass must answer: Pending,
        //◆  because unresolved work and retained native custody remain, not because any port was omitted.
        //◆  The claim here is the rows the pass left in the real record; it never reports Settled.
        private static void Owed(IRecovery recovery, ReadSelectionRecordCourse course)
        {
            ReconcileAnswer owed = Reconciled(recovery, course, ReconcileStatus.Pending);
            Assert.True(owed.NativeCustodyOwed, "the real record course this pass opened must stay disclosed");
        }

        //◆ One reconcile pass of the real record, asserted on its own standing and WITNESSED by it: this
        //◆ operation answers exactly four distinct refusals and names each in its own reason, so a failure here
        //◆ must carry that reason rather than only the status it was not.
        //◇ The predicate is the status alone, unchanged. The message exists so a red names its own branch
        //◇ instead of costing another run to find.
        private static ReconcileAnswer Reconciled(IRecovery recovery, ReadSelectionRecordCourse course,
            ReconcileStatus expected)
        {
            ReconcileAnswer answer = recovery.ReconcileExecution(
                new ReconcileRequest(course.Binding, course.Cut()), CancellationToken.None);
            Assert.True(answer.Status == expected,
                "this pass answered " + answer.Status + " where " + expected + " was expected; its own reason is "
                    + (answer.Reason == null ? "absent" : "\"" + answer.Reason + "\"")
                    + ", NativeCustodyOwed=" + answer.NativeCustodyOwed
                    + ", pending=" + Pending(answer)
                    + ", owned root " + course.OwnedRoot);
            return answer;
        }

        //◆ The pending obligations an answer actually names, so a witness states them rather than the count.
        private static string Pending(ReconcileAnswer answer)
        {
            if (answer.Pending.IsDefault || answer.Pending.Length == 0) return "none";
            string named = string.Empty;
            for (int at = 0; at < answer.Pending.Length; at++)
                named = named.Length == 0 ? answer.Pending[at].ToString() : named + "+" + answer.Pending[at];
            return named;
        }

        //◇ The pinned immutable reference offers no instance ToArray, so a named set is copied by hand.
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

        //◆ Every Job row this execution's real evidence stream now holds, read back through the record's own
        //◆ source read and evidence reader, in appended order.
        private static VideoJob[] PersistedJobs(ReadSelectionRecordCourse course, ExecutionFactsOffer facts)
        {
            SourceRead sources = facts.Read.ReadSources(course.Root, course.Binding, course.Cut(),
                CancellationToken.None);
            Assert.True(sources.Status == RecordReadStatus.Read,
                "the record's own source read answered " + sources.Status + "/" + sources.Fault);
            if (sources.Evidence == null) return new VideoJob[0];
            IEvidenceFactReader reader;
            RecordReadStatus opened = facts.Read.OpenEvidence(course.Root, sources.Evidence, out reader, out _, out _,
                course.Cut(), CancellationToken.None);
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

        //◆ Every QualifiedArtifact row this execution's real evidence stream now holds, and every JobProgress
        //◆ row, each read back through the record's own source read and evidence reader in appended order.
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

        //◆ Every row this execution's real COMMANDS prefix now holds, read back through the record's own
        //◆ source read and commands reader in appended order, and released on its own terms.
        private static RecordedCommand[] PersistedCommands(ReadSelectionRecordCourse course,
            ExecutionFactsOffer facts)
        {
            var rows = new System.Collections.Generic.List<RecordedCommand>();
            SourceRead sources = facts.Read.ReadSources(course.Root, course.Binding, course.Cut(),
                CancellationToken.None);
            Assert.True(sources.Status == RecordReadStatus.Read,
                "the record's own source read answered " + sources.Status + "/" + sources.Fault);
            ICommandFactReader reader;
            RecordReadStatus opened = facts.Read.OpenCommands(course.Root, sources.Commands, out reader,
                course.Cut(), CancellationToken.None);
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

        //◆ One forward walk of this execution's real evidence prefix, released on its own terms.
        private static System.Collections.Generic.List<RecordedEvidence> PersistedRows(
            ReadSelectionRecordCourse course, ExecutionFactsOffer facts)
        {
            var rows = new System.Collections.Generic.List<RecordedEvidence>();
            SourceRead sources = facts.Read.ReadSources(course.Root, course.Binding, course.Cut(),
                CancellationToken.None);
            Assert.True(sources.Status == RecordReadStatus.Read,
                "the record's own source read answered " + sources.Status + "/" + sources.Fault);
            if (sources.Evidence == null) return rows;
            IEvidenceFactReader reader;
            RecordReadStatus opened = facts.Read.OpenEvidence(course.Root, sources.Evidence, out reader, out _, out _,
                course.Cut(), CancellationToken.None);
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
