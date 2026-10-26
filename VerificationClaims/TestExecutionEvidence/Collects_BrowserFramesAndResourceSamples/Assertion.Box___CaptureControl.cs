// ◆ Box cases for CaptureControl through the public offer over the real units: inert composition, a window under an
//   established terminal, physical retirement with no terminal (no success, no invented trigger, an owed obligation
//   kept unresolved) and the join of an admitted boundary call.
using System;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Mega.SharedPrimitives.Computes_ValueDigests;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Xunit;
using static Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.CaptureValues;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples
{
    // [Constraint] Still owed here: StopCaptureSources then RetireCapture over real units, the cutoff held from the
    //   first, sources joined once, a late admitted ending boundary kept. The frame stream and inventory are
    //   controlled: the real Capture/EI Pair and the real stream join are separate owed proofs.
    public sealed class CaptureControlBoxTest
    {
        // [Constraint] composition is inert: every unit's construction (buffer, submission, sampling loop, capture
        //   lifecycle) stores what it receives and calls none of it, so the box composes with no neighbour reachable
        //   and the temporary root is not created.
        [Fact]
        public void Create_ComposesTheCaptureControl_WithoutTouchingAnyNeighbourOrTheTemporaryRoot()
        {
            string root = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "mega-capture-" + Guid.NewGuid().ToString("N"));
            var options = new BrowserFramesAndResourceSamplesOptions(root, TimeProvider.System);

            ICaptureControl control = BrowserFramesAndResourceSamplesBox.Create(options, null, null, null, null, null, null, null, null);

            Assert.NotNull(control);
            Assert.False(System.IO.Directory.Exists(root));
        }

        // [Constraint] frames sampled at 1, 3, 5, 8 and 13 s, then a line started at 12 s (protected from 2 s, its
        //   lead-in) and one more frame at 15 s, after the 14 s cutoff.
        private static void OpenLine(CaptureRig rig, CommandReference command)
        {
            Assert.Equal(CaptureStatus.Started, rig.Start().Status);
            foreach (double at in new[] { 1.0, 3.0, 5.0, 8.0 }) rig.Stream.Offer(At(at));
            Assert.Equal(BoundaryStatus.Protected, rig.Boundary(command, BoundaryPhase.Start, null, 12).Status);
            rig.Stream.Offer(At(13));
            rig.Stream.Offer(At(15));
        }

        // [Constraint] an established terminal (the deadline, class ExecutionTimeout, basis its lifecycle fact) closes
        //   the still-open protection at the cutoff: one job under the basis's trigger with exactly the frames sampled
        //   from the protection's start through the cutoff, both producers fenced and the temporary root emptied.
        [Fact]
        public void RetireCapture_WindowsAnOpenProtectionUnderTheTerminalBasis_WhenATerminalIsEstablished()
        {
            using (var rig = new CaptureRig())
            {
                OpenLine(rig, Command("cmd-a", 1));

                RetireCaptureAnswer answer = rig.Retire(Terminal(TerminalOutcome.Failed, BasisKind.Lifecycle, "deadline-1", 14), TriggerClass.ExecutionTimeout, 14);

                Assert.Equal(RetireCaptureStatus.Retired, answer.Status);
                Assert.True(answer.CutoffLatched);
                Assert.Equal(1, answer.WindowsTransferred);
                Assert.Equal(0, answer.WindowsUnresolved);
                JobRequest job = Assert.Single(rig.Inventory.JobsSnapshot());
                Assert.Equal(TriggerId("Lifecycle", "deadline-1"), job.TriggerId);
                Assert.Equal(TriggerClass.ExecutionTimeout, job.TriggerClass);
                JobWindow window = Assert.Single(job.Windows);
                Assert.Equal(At(2).SourceTick, window.From.SourceTick);
                Assert.Equal(At(14).SourceTick, window.To.SourceTick);
                Assert.Equal(new[] { At(3).SourceTick, At(5).SourceTick, At(8).SourceTick, At(13).SourceTick }, window.Frames.Select(f => f.Occurrence.Captured.SourceTick).ToArray());
                Assert.Equal(new[] { EvidenceSourceKind.BrowserFrames, EvidenceSourceKind.ResourceSeries }, rig.Inventory.RetirementsSnapshot().Select(r => r.Producer.Source).OrderBy(s => s.ToString()).ToArray());
                Assert.Equal(At(14).SourceTick, Assert.Single(rig.Stream.RetireCutoffs).SourceTick);
                Assert.False(rig.TemporaryFilesRemain());
            }
        }

        // [Constraint] after a definitive Refused no terminal is established: retirement still stops the sources,
        //   fences both producers and finishes the buffer, while the open protection ends Unresolved with no window,
        //   job, candidate, trigger or gap.
        [Fact]
        public void RetireCapture_EndsAnOpenProtectionUnresolved_WhenNoTerminalIsEstablished()
        {
            using (var rig = new CaptureRig())
            {
                OpenLine(rig, Command("cmd-a", 1));

                RetireCaptureAnswer answer = rig.Retire(null, null, 14);

                Assert.Equal(RetireCaptureStatus.Retired, answer.Status);
                Assert.True(answer.CutoffLatched);
                Assert.Equal(1, answer.WindowsUnresolved);
                Assert.Equal(0, answer.WindowsTransferred);
                Assert.Equal(0, answer.WindowsAbandoned);
                Assert.Empty(rig.Inventory.JobsSnapshot());
                Assert.Empty(rig.Inventory.CandidatesSnapshot());
                Assert.Empty(rig.Inventory.GapsSnapshot());
                Assert.Equal(2, rig.Inventory.RetirementsSnapshot().Length);
                Assert.Equal(At(14).SourceTick, Assert.Single(rig.Stream.RetireCutoffs).SourceTick);
                Assert.False(rig.TemporaryFilesRemain());
            }
        }

        // [Constraint] a null Terminal is not success: the Succeeded twin releases the open protection under its
        //   established terminal (nothing unresolved), while the null retirement leaves the same protection
        //   Unresolved; neither invents a job.
        [Fact]
        public void RetireCapture_KeepsTheProtectionUnresolved_WhenTheTerminalIsNullUnlikeSucceeded()
        {
            using (var succeeded = new CaptureRig())
            using (var absent = new CaptureRig())
            {
                OpenLine(succeeded, Command("cmd-a", 1));
                OpenLine(absent, Command("cmd-a", 1));

                RetireCaptureAnswer released = succeeded.Retire(Terminal(TerminalOutcome.Succeeded, BasisKind.Lifecycle, "normal-end-1", 14), null, 14);
                RetireCaptureAnswer unresolved = absent.Retire(null, null, 14);

                Assert.Equal(RetireCaptureStatus.Retired, released.Status);
                Assert.Equal(RetireCaptureStatus.Retired, unresolved.Status);
                Assert.Equal(0, released.WindowsUnresolved);
                Assert.Equal(1, unresolved.WindowsUnresolved);
                Assert.Empty(succeeded.Inventory.JobsSnapshot());
                Assert.Empty(absent.Inventory.JobsSnapshot());
            }
        }

        // [Constraint] a failed line's window whose delivery stayed unknown (the job reply lost) before a no-terminal
        //   retirement keeps its obligation: retirement gives it one last exact attempt (same job id and trigger), and
        //   once the media fence is established ends it Unresolved, never abandoned, refused or released, with no gap
        //   claiming its absence.
        [Fact]
        public void RetireCapture_KeepsAnOwedWindowUnresolved_WhenNoTerminalIsEstablished()
        {
            using (var rig = new CaptureRig())
            {
                rig.Inventory.Jobs = JobScript.LoseReply;
                CommandReference failed = Command("cmd-b", 2);
                OpenLine(rig, failed);
                Assert.Equal(BoundaryStatus.WindowOwed, rig.Boundary(failed, BoundaryPhase.EndFailed, TriggerClass.BlockingFailure, 13.5).Status);
                Assert.Single(rig.Inventory.JobsSnapshot());

                RetireCaptureAnswer answer = rig.Retire(null, null, 14);

                Assert.Equal(RetireCaptureStatus.Retired, answer.Status);
                Assert.Equal(1, answer.WindowsUnresolved);
                Assert.Equal(0, answer.WindowsAbandoned);
                Assert.Equal(0, answer.WindowsTransferred);
                JobRequest[] jobs = rig.Inventory.JobsSnapshot();
                Assert.Equal(2, jobs.Length);
                Assert.All(jobs, j => Assert.Equal(TriggerId("Command", "cmd-b"), j.TriggerId));
                Assert.Equal(jobs[0].JobId, jobs[1].JobId);
                Assert.Empty(rig.Inventory.GapsSnapshot());
                Assert.False(rig.TemporaryFilesRemain());
            }
        }

        // [Constraint] a verification line that succeeds submits the one frame sampled at or nearest before its end as
        //   its per-run still (the frame at 13 s for an end at 13.5 s, never the later 15 s one) and then releases its
        //   protection; no window or job follows a success.
        [Fact]
        public void RecordCommandBoundary_SubmitsTheNearestEarlierStillThenReleases_WhenAVerificationLineSucceeds()
        {
            using (var rig = new CaptureRig())
            {
                CommandReference verified = Command("cmd-s", 5);
                Assert.Equal(CaptureStatus.Started, rig.Start().Status);
                foreach (double at in new[] { 3.0, 8.0 }) rig.Stream.Offer(At(at));
                Assert.Equal(BoundaryStatus.Protected, rig.Boundary(verified, BoundaryPhase.Start, null, 12, true).Status);
                rig.Stream.Offer(At(13));
                rig.Stream.Offer(At(15));

                BoundaryAnswer answer = rig.Boundary(verified, BoundaryPhase.EndSucceeded, null, 13.5, true);

                Assert.Equal(BoundaryStatus.Released, answer.Status);
                CandidateRequest still = Assert.Single(rig.Inventory.CandidatesSnapshot());
                Assert.Equal(ItemRole.AdmittedStill, still.Use.Role);
                Assert.Equal(At(13).SourceTick, still.Occurrence.Captured.SourceTick);
                Assert.Equal("cmd-s", still.Use.Command.AdmissionId);
                Assert.Null(still.Use.TriggerClass);
                Assert.Empty(rig.Inventory.JobsSnapshot());
            }
        }

        // [Constraint] a selected still whose delivery stays unknown is owned by submission, not dropped: Flush gives
        //   it one more exact attempt and, still unknown at FrameProducer's retirement, it travels as that producer's
        //   final DeliveryUnconfirmed gap (StillReplyUnknown) of its own obligation, at the frame's time, while the
        //   no-terminal retirement completes.
        [Fact]
        public void RetireCapture_CarriesAnUnconfirmedStillAsAFinalGap_WhenNoTerminalIsEstablished()
        {
            using (var rig = new CaptureRig())
            {
                rig.Inventory.LoseStillReplies = true;
                CommandReference verified = Command("cmd-s", 5);
                Assert.Equal(CaptureStatus.Started, rig.Start().Status);
                rig.Stream.Offer(At(3));
                Assert.Equal(BoundaryStatus.Protected, rig.Boundary(verified, BoundaryPhase.Start, null, 12, true).Status);
                rig.Stream.Offer(At(13));
                Assert.Equal(BoundaryStatus.Released, rig.Boundary(verified, BoundaryPhase.EndSucceeded, null, 13.5, true).Status);

                RetireCaptureAnswer answer = rig.Retire(null, null, 14);

                Assert.Equal(RetireCaptureStatus.Retired, answer.Status);
                CandidateRequest[] attempts = rig.Inventory.CandidatesSnapshot();
                Assert.Equal(2, attempts.Length);
                Assert.Equal(attempts[0].Occurrence.OccurrenceId, attempts[1].Occurrence.OccurrenceId);
                RetireProducerRequest frames = Assert.Single(rig.Inventory.RetirementsSnapshot(), r => r.Producer.Source == EvidenceSourceKind.BrowserFrames);
                EvidenceGap gap = Assert.Single(frames.FinalGaps);
                string expected = ValueDigest.Of(ImmutableArray.Create(ExecutionId, "capture", "BrowserFrames", "3", "still-undelivered", "cmd-s", "run"));
                Assert.Equal(expected, gap.GapId);
                Assert.Equal(GapKind.DeliveryUnconfirmed, gap.Kind);
                Assert.Equal(EvidenceSourceKind.VerificationStills, gap.Obligation.Source);
                Assert.Equal(At(13).SourceTick, gap.From.SourceTick);
            }
        }

        // [Constraint] while an admitted ending boundary is still inside its window delivery, retirement latches the
        //   cutoff, closes admission (a later Start is Released with no effect) and answers Owed(CaptureCalls) without
        //   fencing any producer; once that call actually returns, the next attempt retires with its delivered window.
        [Fact]
        public void RetireCapture_AnswersOwedCaptureCallsWithoutAFence_WhileAnAdmittedBoundaryActs()
        {
            using (var rig = new CaptureRig())
            using (var release = new ManualResetEventSlim(false))
            {
                CommandReference failed = Command("cmd-c", 3);
                OpenLine(rig, failed);
                rig.Inventory.HoldJobs(release);
                Task<BoundaryAnswer> acting = Task.Run(() => rig.Boundary(failed, BoundaryPhase.EndFailed, TriggerClass.BlockingFailure, 13.5));
                try
                {
                    Assert.True(rig.Inventory.JobEntered.Wait(TimeSpan.FromSeconds(10)), "the boundary never reached its window delivery");

                    RetireCaptureAnswer first = rig.Retire(null, null, 14);

                    Assert.Equal(RetireCaptureStatus.Owed, first.Status);
                    Assert.Equal(CaptureOwedStage.CaptureCalls, first.Owed);
                    Assert.True(first.CutoffLatched);
                    Assert.Empty(rig.Inventory.RetirementsSnapshot());
                    Assert.Equal(BoundaryStatus.Released, rig.Boundary(Command("cmd-d", 4), BoundaryPhase.Start, null, 13.8).Status);
                }
                finally
                {
                    release.Set();
                }
                Assert.True(acting.Wait(TimeSpan.FromSeconds(10)), "the held boundary never returned");
                Assert.Equal(BoundaryStatus.WindowDelivered, acting.Result.Status);

                RetireCaptureAnswer second = rig.Retire(null, null, 14);

                Assert.Equal(RetireCaptureStatus.Retired, second.Status);
                Assert.Equal(1, second.WindowsTransferred);
                Assert.Equal(0, second.WindowsUnresolved);
                Assert.Equal(2, rig.Inventory.RetirementsSnapshot().Length);
            }
        }
    }
}
