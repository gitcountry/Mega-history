// ◆ Box cases for CaptureControl through the public offer over the real units: composition, the early stop,
//   retirement with and without a terminal, displacement, still and window outcomes, the owed-record bound and the
//   join of an admitted boundary call.
using System;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.SharedPrimitives.Computes_ValueDigests;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Xunit;
using static Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.CaptureValues;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples
{
    // [Constraint] The frame stream and inventory are controlled; these media cases deliberately close resource
    //   admission with a lapsed cut and assert series-closed degradation. Real ticking Capture/EI and browser-stream
    //   joins have their own proofs; no running resource-series join is claimed by these frame cases.
    public sealed class CaptureControlBoxTest
    {
        [Fact]
        public void StartCapture_ForwardsEachFrozenJpegQualityToTheFrameStream()
        {
            foreach (int quality in new[] { 17, 93 })
            {
                PolicyTerms defaults = Terms();
                CaptureTerms c = defaults.Capture;
                var capture = new CaptureTerms(c.FrameCadence, c.FrameWidth, c.FrameHeight, quality, c.MaxJpegBytes,
                    c.LeadIn, c.ActiveProtectionMaximum, c.MaxFramesPerWindow, c.MaxWindows, c.MaxExecutionFrames,
                    c.EvidenceByteBound, c.RequiredReserveBytes, c.SampleCadence, c.MaxOwedRecords);
                var frozen = new PolicyTerms(defaults.SchemaVersion, defaults.Obligations, capture, defaults.Video, defaults.Admission);
                new CaptureRig(frozen).Run(rig =>
                {
                    AssertMediaStartup(rig);
                    Assert.Equal(1, rig.Stream.Starts);
                    Assert.NotNull(rig.Stream.LastStart);
                    FrameBounds bounds = rig.Stream.LastStart.Bounds;
                    Assert.Equal(quality, bounds.JpegQuality);
                    Assert.Equal(c.FrameWidth, bounds.MaxWidth);
                    Assert.Equal(c.FrameHeight, bounds.MaxHeight);
                    Assert.Equal(c.MaxJpegBytes, bounds.MaxBytes);
                    Assert.Equal(c.FrameCadence, bounds.Cadence);
                });
            }
        }

        private static void AssertMediaStartup(CaptureRig rig)
        {
            CaptureAnswer answer = rig.Start();
            Assert.Equal(CaptureStatus.Degraded, answer.Status);
            Assert.Equal("series-closed", answer.DegradedStage);
        }

        // [Constraint] the early stop latches the 14 s cutoff; frames stop and the never-started series is quiescent.
        //   A new Start
        //   after it is Released with no protection, while the late EndFailed (observed 16 s) of the protection opened
        //   before it is still admitted with its endpoint clamped to the cutoff, so its window ends at 14 s and holds
        //   no frame sampled after it. The later RetireCapture with a 20 s cutoff keeps the first cutoff for its own
        //   source stop and retires.
        [Fact]
        public void StopCaptureSources_HoldsItsCutoffThroughRetirement_AndClampsALateAdmittedEnding()
        {
            new CaptureRig().Run(rig =>
            {
                CommandReference failed = Command("cmd-e", 6);
                OpenLine(rig, failed);

                CaptureStopAnswer stopped = rig.Stop(14);

                Assert.Equal(CaptureStopStatus.Stopped, stopped.Status);
                Assert.True(stopped.CutoffLatched);
                Assert.Equal(BoundaryStatus.Released, rig.Boundary(Command("cmd-f", 7), BoundaryPhase.Start, null, 14.5).Status);
                Assert.Equal(BoundaryStatus.WindowDelivered, rig.Boundary(failed, BoundaryPhase.EndFailed, TriggerClass.BlockingFailure, 16).Status);

                RetireCaptureAnswer retired = rig.Retire(Terminal(TerminalOutcome.Failed, BasisKind.Command, "cmd-e", 16), TriggerClass.BlockingFailure, 20);

                Assert.Equal(RetireCaptureStatus.Retired, retired.Status);
                Assert.Equal(1, retired.WindowsTransferred);
                Assert.Equal(new[] { At(14).SourceTick, At(14).SourceTick }, rig.Stream.RetireCutoffs.Select(c => c.SourceTick).ToArray());
                JobWindow window = Assert.Single(Assert.Single(rig.Inventory.JobsSnapshot()).Windows);
                Assert.Equal(At(14).SourceTick, window.To.SourceTick);
                Assert.Equal(new[] { At(3).SourceTick, At(5).SourceTick, At(8).SourceTick, At(13).SourceTick }, window.Frames.Select(f => f.Occurrence.Captured.SourceTick).ToArray());
                Assert.False(rig.TemporaryFilesRemain());
            });
        }

        // [Constraint] media twin without the early stop: the same late EndFailed is not clamped (its window ends at
        //   16 s and holds the 15 s frame), and RetireCapture latches its own 20 s cutoff for the one source stop.
        [Fact]
        public void RetireCapture_LatchesItsOwnCutoff_WhenNoEarlyStopPreceded()
        {
            new CaptureRig().Run(rig =>
            {
                CommandReference failed = Command("cmd-e", 6);
                OpenLine(rig, failed);
                Assert.Equal(BoundaryStatus.WindowDelivered, rig.Boundary(failed, BoundaryPhase.EndFailed, TriggerClass.BlockingFailure, 16).Status);

                RetireCaptureAnswer retired = rig.Retire(Terminal(TerminalOutcome.Failed, BasisKind.Command, "cmd-e", 16), TriggerClass.BlockingFailure, 20);

                Assert.Equal(RetireCaptureStatus.Retired, retired.Status);
                Assert.Equal(At(20).SourceTick, Assert.Single(rig.Stream.RetireCutoffs).SourceTick);
                JobWindow window = Assert.Single(Assert.Single(rig.Inventory.JobsSnapshot()).Windows);
                Assert.Equal(At(16).SourceTick, window.To.SourceTick);
                Assert.Equal(new[] { At(3).SourceTick, At(5).SourceTick, At(8).SourceTick, At(13).SourceTick, At(15).SourceTick }, window.Frames.Select(f => f.Occurrence.Captured.SourceTick).ToArray());
            });
        }

        // [Constraint] the frames of OpenLine, with the line's Start (12 s) and EndFailed (16 s) given as receipt-only
        //   host readings in the frames' clock domain, as the real line path passes them: the failed line's window is
        //   narrowed and delivered as one job from 2 s through 16 s holding the frames sampled inside it, with no gap.
        [Fact]
        public void RecordCommandBoundary_DeliversTheFailedWindow_WhenItsBoundariesAreReceiptOnlyHostReadings()
        {
            new CaptureRig().Run(rig =>
            {
                CommandReference failed = Command("cmd-h", 11);
                AssertMediaStartup(rig);
                foreach (double at in new[] { 1.0, 3.0, 5.0, 8.0 }) rig.Stream.Offer(At(at));
                Assert.Equal(BoundaryStatus.Protected, rig.Boundary(failed, BoundaryPhase.Start, null, Received(12), false).Status);
                rig.Stream.Offer(At(13));
                rig.Stream.Offer(At(15));

                BoundaryAnswer ended = rig.Boundary(failed, BoundaryPhase.EndFailed, TriggerClass.BlockingFailure, Received(16), false);

                Assert.Equal(BoundaryStatus.WindowDelivered, ended.Status);
                Assert.Empty(rig.Inventory.GapsSnapshot());
                JobWindow window = Assert.Single(Assert.Single(rig.Inventory.JobsSnapshot()).Windows);
                Assert.Equal(At(2).ReceiptTick, window.From.ReceiptTick);
                Assert.Equal(At(16).ReceiptTick, window.To.ReceiptTick);
                Assert.Equal(Domain, window.To.ClockDomain);
                Assert.Equal(new[] { At(3).SourceTick, At(5).SourceTick, At(8).SourceTick, At(13).SourceTick, At(15).SourceTick }, window.Frames.Select(f => f.Occurrence.Captured.SourceTick).ToArray());
            });
        }

        // [Constraint] the same open line with the Start and the retirement's source cutoff (14 s) as receipt-only host
        //   readings: an established failure terminal windows the open protection at the cutoff into one job from 2 s
        //   through 14 s under the terminal's trigger, while the frame source still receives the original cutoff
        //   reading unchanged (receipt-only).
        [Fact]
        public void RetireCapture_WindowsTheOpenProtectionAtTheCutoff_WhenTheStartAndCutoffAreReceiptOnlyHostReadings()
        {
            new CaptureRig().Run(rig =>
            {
                AssertMediaStartup(rig);
                foreach (double at in new[] { 1.0, 3.0, 5.0, 8.0 }) rig.Stream.Offer(At(at));
                Assert.Equal(BoundaryStatus.Protected, rig.Boundary(Command("cmd-i", 12), BoundaryPhase.Start, null, Received(12), false).Status);
                rig.Stream.Offer(At(13));
                rig.Stream.Offer(At(15));

                RetireCaptureAnswer answer = rig.Retire(Terminal(TerminalOutcome.Failed, BasisKind.Lifecycle, "deadline-1", 14), TriggerClass.ExecutionTimeout, Received(14));

                Assert.Equal(RetireCaptureStatus.Retired, answer.Status);
                Assert.Equal(1, answer.WindowsTransferred);
                Assert.Empty(rig.Inventory.GapsSnapshot());
                JobRequest job = Assert.Single(rig.Inventory.JobsSnapshot());
                Assert.Equal(TriggerId("Lifecycle", "deadline-1"), job.TriggerId);
                JobWindow window = Assert.Single(job.Windows);
                Assert.Equal(At(2).ReceiptTick, window.From.ReceiptTick);
                Assert.Equal(At(14).ReceiptTick, window.To.ReceiptTick);
                Assert.Equal(new[] { At(3).SourceTick, At(5).SourceTick, At(8).SourceTick, At(13).SourceTick }, window.Frames.Select(f => f.Occurrence.Captured.SourceTick).ToArray());
                ObservationTime handed = Assert.Single(rig.Stream.RetireCutoffs);
                Assert.False(handed.SourceKnown);
                Assert.Equal(Received(14).ReceiptTick, handed.ReceiptTick);
                Assert.False(rig.TemporaryFilesRemain());
            });
        }

        // [Constraint] the unknown-domain control: the same failed line with receipt-only readings that carry no clock
        //   domain gets no invented coordinate: its window stays unestablished, recorded as the footage use's Degraded
        //   window-unestablished gap, with no job.
        [Fact]
        public void RecordCommandBoundary_RecordsAnUnestablishedWindow_WhenItsReceiptOnlyReadingsHaveNoClockDomain()
        {
            new CaptureRig().Run(rig =>
            {
                CommandReference failed = Command("cmd-j", 13);
                AssertMediaStartup(rig);
                foreach (double at in new[] { 1.0, 3.0, 5.0, 8.0 }) rig.Stream.Offer(At(at));
                rig.Boundary(failed, BoundaryPhase.Start, null, Received(12, ""), false);
                rig.Stream.Offer(At(13));

                BoundaryAnswer ended = rig.Boundary(failed, BoundaryPhase.EndFailed, TriggerClass.BlockingFailure, Received(16, ""), false);

                Assert.Equal(BoundaryStatus.WindowAbandoned, ended.Status);
                Assert.Empty(rig.Inventory.JobsSnapshot());
                EvidenceGap gap = Assert.Single(rig.Inventory.GapsSnapshot()).Gap;
                Assert.Equal(GapKind.Degraded, gap.Kind);
                Assert.Equal("window-unestablished", gap.Stage);
                Assert.Equal(EvidenceSourceKind.FailureVideo, gap.Obligation.Source);
                Assert.False(gap.To.SourceKnown);
            });
        }

        // [Constraint] a verification line whose Start (12 s) and EndSucceeded (13.5 s) are receipt-only host readings
        //   reads its still at the represented ending: the nearest earlier frame (13 s) is submitted as its admitted
        //   still and the protection is released, with no job.
        [Fact]
        public void RecordCommandBoundary_SubmitsTheNearestEarlierStill_WhenAVerificationLinesBoundariesAreReceiptOnlyHostReadings()
        {
            new CaptureRig().Run(rig =>
            {
                CommandReference verified = Command("cmd-k", 14);
                AssertMediaStartup(rig);
                foreach (double at in new[] { 3.0, 8.0 }) rig.Stream.Offer(At(at));
                Assert.Equal(BoundaryStatus.Protected, rig.Boundary(verified, BoundaryPhase.Start, null, Received(12), true).Status);
                rig.Stream.Offer(At(13));
                rig.Stream.Offer(At(15));

                BoundaryAnswer answer = rig.Boundary(verified, BoundaryPhase.EndSucceeded, null, Received(13.5), true);

                Assert.Equal(BoundaryStatus.Released, answer.Status);
                CandidateRequest still = Assert.Single(rig.Inventory.CandidatesSnapshot());
                Assert.Equal(ItemRole.AdmittedStill, still.Use.Role);
                Assert.Equal(At(13).SourceTick, still.Occurrence.Captured.SourceTick);
                Assert.Empty(rig.Inventory.GapsSnapshot());
                Assert.Empty(rig.Inventory.JobsSnapshot());
            });
        }

        // [Constraint] the different-domain neighbour: a failed line whose receipt-only readings belong to another
        //   known clock domain than the frames' gets no frame of the test clock attributed to its window (the domains
        //   are never related), whatever its window then answers.
        [Fact]
        public void RecordCommandBoundary_AttributesNoFrameOfAnotherDomain_WhenItsReceiptOnlyReadingsAreInAnotherClockDomain()
        {
            new CaptureRig().Run(rig =>
            {
                CommandReference failed = Command("cmd-l", 15);
                AssertMediaStartup(rig);
                foreach (double at in new[] { 1.0, 3.0, 5.0, 8.0 }) rig.Stream.Offer(At(at));
                rig.Boundary(failed, BoundaryPhase.Start, null, Received(12, "other-clock"), false);
                rig.Stream.Offer(At(13));
                rig.Stream.Offer(At(15));

                rig.Boundary(failed, BoundaryPhase.EndFailed, TriggerClass.BlockingFailure, Received(16, "other-clock"), false);

                foreach (JobRequest job in rig.Inventory.JobsSnapshot())
                    foreach (JobWindow window in job.Windows) Assert.Empty(window.Frames);
                Assert.Empty(rig.Inventory.CandidatesSnapshot());
            });
        }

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

        // [Constraint] footage for BlockingFailure is Optional and the per-run verification still Required, so a plain
        //   line is protected Optional and a verification line Required, in a 16-byte pool (four 4-byte frames).
        private static PolicyTerms DisplacementTerms()
        {
            var optionalVideo = new EvidenceObligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Optional, TriggerClass.BlockingFailure);
            var requiredStill = new EvidenceObligation(EvidenceSourceKind.VerificationStills, EvidenceRequirement.Required, null);
            return Terms(16, 16, optionalVideo, requiredStill, Series);
        }

        // [Constraint] the plain line (protected from 2 s) holds the frames at 3, 5 and 6 s alone; the verification
        //   line starts after them (protected from 8 s); the 9 s frame fills the pool and the 10 s frame, which the
        //   Required protection covers, is admitted only by the buffer displacing the plain line's Open Optional
        //   protection at that arrival, after both Starts.
        private static void DisplaceAtArrival(CaptureRig rig, CommandReference plain, CommandReference verified)
        {
            AssertMediaStartup(rig);
            rig.Stream.Offer(At(3));
            Assert.Equal(BoundaryStatus.Protected, rig.Boundary(plain, BoundaryPhase.Start, null, 12).Status);
            rig.Stream.Offer(At(5));
            rig.Stream.Offer(At(6));
            Assert.Equal(BoundaryStatus.Protected, rig.Boundary(verified, BoundaryPhase.Start, null, 18, true).Status);
            Assert.Equal(SinkAnswer.Accepted, rig.Stream.Offer(At(9)));
            Assert.Equal(SinkAnswer.Accepted, rig.Stream.Offer(At(10)));
        }

        // [Constraint] a protection the buffer displaced after its Start is taken at the line's ending boundary: the
        //   failed line records its footage use as CaptureMissing (stage displaced) and answers Degraded, with no
        //   window, job or abandoned-window count.
        [Fact]
        public void RecordCommandBoundary_RecordsTheDisplacedUseAsCaptureMissing_WhenItsProtectionWasDisplacedAfterStart()
        {
            new CaptureRig(DisplacementTerms()).Run(rig =>
            {
                CommandReference plain = Command("cmd-p", 8);
                DisplaceAtArrival(rig, plain, Command("cmd-v", 9));

                BoundaryAnswer ended = rig.Boundary(plain, BoundaryPhase.EndFailed, TriggerClass.BlockingFailure, 21);

                Assert.Equal(BoundaryStatus.Degraded, ended.Status);
                Assert.Equal("displaced", ended.DegradedStage);
                EvidenceGap gap = Assert.Single(rig.Inventory.GapsSnapshot()).Gap;
                Assert.Equal(GapKind.CaptureMissing, gap.Kind);
                Assert.Equal("displaced", gap.Stage);
                Assert.Equal(EvidenceSourceKind.FailureVideo, gap.Obligation.Source);
                Assert.Empty(rig.Inventory.JobsSnapshot());
            });
        }

        // [Constraint] retirement takes the displaced handle before deciding open protections: with no terminal only
        //   the still-open verification protection ends Unresolved; the displaced one, already ended by the buffer, is
        //   neither ended again nor counted, and no use of it was established, so no gap is recorded.
        [Fact]
        public void RetireCapture_NeitherCountsNorDecidesADisplacedProtection_WhenNoTerminalIsEstablished()
        {
            new CaptureRig(DisplacementTerms()).Run(rig =>
            {
                DisplaceAtArrival(rig, Command("cmd-p", 8), Command("cmd-v", 9));

                RetireCaptureAnswer answer = rig.Retire(null, null, 22);

                Assert.Equal(RetireCaptureStatus.Retired, answer.Status);
                Assert.Equal(1, answer.WindowsUnresolved);
                Assert.Empty(rig.Inventory.GapsSnapshot());
                Assert.False(rig.TemporaryFilesRemain());
            });
        }

        // [Constraint] one protection window (MaxWindows 1) and the same Optional footage and Required still uses.
        private static PolicyTerms OneWindowTerms()
        {
            var optionalVideo = new EvidenceObligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Optional, TriggerClass.BlockingFailure);
            var requiredStill = new EvidenceObligation(EvidenceSourceKind.VerificationStills, EvidenceRequirement.Required, null);
            return Terms(1000000, 16, 4, 1, optionalVideo, requiredStill, Series);
        }

        // [Constraint] the plain line's Optional protection opens and holds the only window; the verification line's
        //   Required Start is admitted only by the buffer displacing it, handed back in that Protect's own answer
        //   (never repeated by TakeDisplaced). Both Starts run in sequence, so the plain protection was published
        //   before its displacement; a displacement before publication is the unit case.
        private static void DisplaceAtProtect(CaptureRig rig, CommandReference plain, CommandReference verified)
        {
            AssertMediaStartup(rig);
            Assert.Equal(BoundaryStatus.Protected, rig.Boundary(plain, BoundaryPhase.Start, null, 12).Status);
            Assert.Equal(BoundaryStatus.Protected, rig.Boundary(verified, BoundaryPhase.Start, null, 18, true).Status);
        }

        // [Constraint] with no terminal only the Required protection still open ends Unresolved; the plain protection
        //   the Required Start displaced is neither decided, counted nor given a gap.
        [Fact]
        public void RetireCapture_CountsOnlyTheRequiredProtectionUnresolved_WhenItsStartDisplacedTheOnlyWindow()
        {
            new CaptureRig(OneWindowTerms()).Run(rig =>
            {
                DisplaceAtProtect(rig, Command("cmd-p", 8), Command("cmd-v", 9));

                RetireCaptureAnswer answer = rig.Retire(null, null, 22);

                Assert.Equal(RetireCaptureStatus.Retired, answer.Status);
                Assert.Equal(1, answer.WindowsUnresolved);
                Assert.Equal(0, answer.WindowsAbandoned);
                Assert.Equal(0, answer.WindowsTransferred);
                Assert.Empty(rig.Inventory.GapsSnapshot());
                Assert.Empty(rig.Inventory.JobsSnapshot());
                Assert.False(rig.TemporaryFilesRemain());
            });
        }

        // [Constraint] the plain line's failed ending records its footage use as CaptureMissing (stage displaced) and
        //   answers Degraded, with no window, job or abandoned-window count; retirement then counts only the Required
        //   protection Unresolved.
        [Fact]
        public void RecordCommandBoundary_RecordsTheDisplacedUseAsCaptureMissing_WhenARequiredStartDisplacedItsOnlyWindow()
        {
            new CaptureRig(OneWindowTerms()).Run(rig =>
            {
                CommandReference plain = Command("cmd-p", 8);
                DisplaceAtProtect(rig, plain, Command("cmd-v", 9));

                BoundaryAnswer ended = rig.Boundary(plain, BoundaryPhase.EndFailed, TriggerClass.BlockingFailure, 21);

                Assert.Equal(BoundaryStatus.Degraded, ended.Status);
                Assert.Equal("displaced", ended.DegradedStage);
                EvidenceGap gap = Assert.Single(rig.Inventory.GapsSnapshot()).Gap;
                Assert.Equal(GapKind.CaptureMissing, gap.Kind);
                Assert.Equal("displaced", gap.Stage);
                Assert.Equal(EvidenceSourceKind.FailureVideo, gap.Obligation.Source);
                Assert.Empty(rig.Inventory.JobsSnapshot());
                RetireCaptureAnswer retired = rig.Retire(null, null, 22);
                Assert.Equal(RetireCaptureStatus.Retired, retired.Status);
                Assert.Equal(0, retired.WindowsAbandoned);
                Assert.Equal(1, retired.WindowsUnresolved);
                Assert.False(rig.TemporaryFilesRemain());
            });
        }

        // [Constraint] owed stills share MaxOwedRecords (2 here) while FrameProducer's registration stays unknown: the
        //   Required still of the third line evicts the oldest Optional one (never-attempted), and retirement carries
        //   the two kept stills as their final StillNotSubmitted gaps (Required first) and the drop as one Optional
        //   OwedRecordsDropped disclosure of the per-run still obligation; the evicted still has no gap of its own.
        [Fact]
        public void RetireCapture_DisclosesTheEvictedOptionalStill_WhenARequiredStillNeedsItsOwedRecord()
        {
            var runStill = new EvidenceObligation(EvidenceSourceKind.VerificationStills, EvidenceRequirement.Optional, null);
            var blockingStill = new EvidenceObligation(EvidenceSourceKind.VerificationStills, EvidenceRequirement.Required, TriggerClass.BlockingFailure);
            new CaptureRig(Terms(1000000, 2, runStill, blockingStill, Series)).Run(rig =>
            {
                rig.Inventory.UncertainFrameRegistration = true;
                rig.Start();
                rig.Stream.Offer(At(3));
                rig.Stream.Offer(At(5));
                foreach (string line in new[] { "cmd-1", "cmd-2", "cmd-3" })
                {
                    CommandReference command = Command(line, line[4] - '0');
                    Assert.Equal(BoundaryStatus.Protected, rig.Boundary(command, BoundaryPhase.Start, null, 12, true).Status);
                    BoundaryPhase phase = line == "cmd-3" ? BoundaryPhase.EndFailed : BoundaryPhase.EndSucceeded;
                    rig.Boundary(command, phase, line == "cmd-3" ? (TriggerClass?)TriggerClass.BlockingFailure : null, 13, true);
                }

                Assert.Equal(RetireCaptureStatus.Retired, rig.Retire(null, null, 14).Status);

                Assert.Empty(rig.Inventory.CandidatesSnapshot());
                RetireProducerRequest frames = Assert.Single(rig.Inventory.RetirementsSnapshot(), r => r.Producer.Source == EvidenceSourceKind.BrowserFrames);
                Func<string, string, string> still = (admission, scope) => ValueDigest.Of(ImmutableArray.Create(ExecutionId, "capture", "BrowserFrames", "3", "still-undelivered", admission, scope));
                Assert.Equal(3, frames.FinalGaps.Length);
                Assert.Equal(still("cmd-3", "BlockingFailure"), frames.FinalGaps[0].GapId);
                Assert.Equal("StillNotSubmitted", frames.FinalGaps[0].Stage);
                Assert.Equal(still("cmd-2", "run"), frames.FinalGaps[1].GapId);
                EvidenceGap dropped = frames.FinalGaps[2];
                Assert.Equal("OwedRecordsDropped", dropped.Stage);
                Assert.Equal(EvidenceSourceKind.VerificationStills, dropped.Obligation.Source);
                Assert.Null(dropped.Obligation.TriggerClass);
                Assert.Equal(EvidenceRequirement.Optional, dropped.Requirement);
                Assert.Equal("records 1", dropped.Diagnostics);
            });
        }

        // [Constraint] a still the inventory definitively refuses is not retained: capture records its stable
        //   CandidateRefused use gap and the succeeded line still releases its protection.
        [Fact]
        public void RecordCommandBoundary_RecordsCandidateRefused_WhenTheStillIsRefused()
        {
            new CaptureRig().Run(rig =>
            {
                rig.Inventory.Stills = StillScript.Refuse;
                CommandReference verified = Command("cmd-s", 5);
                AssertMediaStartup(rig);
                rig.Stream.Offer(At(3));
                Assert.Equal(BoundaryStatus.Protected, rig.Boundary(verified, BoundaryPhase.Start, null, 12, true).Status);
                rig.Stream.Offer(At(13));

                Assert.Equal(BoundaryStatus.Released, rig.Boundary(verified, BoundaryPhase.EndSucceeded, null, 13.5, true).Status);

                EvidenceGap gap = Assert.Single(rig.Inventory.GapsSnapshot()).Gap;
                Assert.Equal(GapKind.CandidateRefused, gap.Kind);
                Assert.Equal("still-refused", gap.Stage);
                Assert.Equal(EvidenceSourceKind.VerificationStills, gap.Obligation.Source);
                Assert.Equal(RetireCaptureStatus.Retired, rig.Retire(null, null, 14).Status);
                Assert.Empty(Assert.Single(rig.Inventory.RetirementsSnapshot(), r => r.Producer.Source == EvidenceSourceKind.BrowserFrames).FinalGaps);
            });
        }

        // [Constraint] a window whose stored frames can no longer be read as stored (their bytes changed on disk)
        //   reaches no intake: the window is NotSubmitted, abandoned with its Degraded window-not-submitted footage gap
        //   (not a CandidateRefused one), with no candidate or job sent, and counted as an abandoned window.
        [Fact]
        public void RecordCommandBoundary_AbandonsTheWindowWithDegraded_WhenItsStoredFramesAreUnreadable()
        {
            new CaptureRig().Run(rig =>
            {
                CommandReference failed = Command("cmd-u", 12);
                OpenLine(rig, failed);
                Assert.True(rig.CorruptStoredFrames() > 0, "no stored frame to corrupt");

                Assert.Equal(BoundaryStatus.WindowAbandoned, rig.Boundary(failed, BoundaryPhase.EndFailed, TriggerClass.BlockingFailure, 13.5).Status);

                EvidenceGap gap = Assert.Single(rig.Inventory.GapsSnapshot()).Gap;
                Assert.Equal(GapKind.Degraded, gap.Kind);
                Assert.Equal("window-not-submitted", gap.Stage);
                Assert.Equal(EvidenceSourceKind.FailureVideo, gap.Obligation.Source);
                Assert.Empty(rig.Inventory.CandidatesSnapshot());
                Assert.Empty(rig.Inventory.JobsSnapshot());
                RetireCaptureAnswer answer = rig.Retire(null, null, 14);
                Assert.Equal(RetireCaptureStatus.Retired, answer.Status);
                Assert.Equal(1, answer.WindowsAbandoned);
            });
        }

        // [Constraint] a window whose job the inventory definitively refuses is abandoned with its CandidateRefused
        //   footage gap, counted as an abandoned window, never left unresolved.
        [Fact]
        public void RecordCommandBoundary_AbandonsTheWindowWithCandidateRefused_WhenItsJobIsRefused()
        {
            new CaptureRig().Run(rig =>
            {
                rig.Inventory.Jobs = JobScript.Refuse;
                CommandReference failed = Command("cmd-r", 10);
                OpenLine(rig, failed);

                Assert.Equal(BoundaryStatus.WindowAbandoned, rig.Boundary(failed, BoundaryPhase.EndFailed, TriggerClass.BlockingFailure, 13.5).Status);

                EvidenceGap gap = Assert.Single(rig.Inventory.GapsSnapshot()).Gap;
                Assert.Equal(GapKind.CandidateRefused, gap.Kind);
                Assert.Equal("window-refused", gap.Stage);
                Assert.Equal(EvidenceSourceKind.FailureVideo, gap.Obligation.Source);
                RetireCaptureAnswer answer = rig.Retire(null, null, 14);
                Assert.Equal(RetireCaptureStatus.Retired, answer.Status);
                Assert.Equal(1, answer.WindowsAbandoned);
                Assert.Equal(0, answer.WindowsUnresolved);
            });
        }

        // [Constraint] a StaleAuthority answer to the window's job is the authority exit: the boundary answers
        //   Degraded(authority) with no gap, and retirement, re-driving that course, answers StaleAuthority without
        //   fencing any producer.
        [Fact]
        public void RetireCapture_AnswersStaleAuthorityWithoutAFence_WhenTheWindowJobIsStale()
        {
            new CaptureRig().Run(rig =>
            {
                rig.Inventory.Jobs = JobScript.Stale;
                CommandReference failed = Command("cmd-t", 11);
                OpenLine(rig, failed);

                BoundaryAnswer ended = rig.Boundary(failed, BoundaryPhase.EndFailed, TriggerClass.BlockingFailure, 13.5);

                Assert.Equal(BoundaryStatus.Degraded, ended.Status);
                Assert.Equal("authority", ended.DegradedStage);
                Assert.Empty(rig.Inventory.GapsSnapshot());
                RetireCaptureAnswer answer = rig.Retire(null, null, 14);
                Assert.Equal(RetireCaptureStatus.StaleAuthority, answer.Status);
                Assert.True(answer.CutoffLatched);
                Assert.Empty(rig.Inventory.RetirementsSnapshot());
            });
        }

        // [Constraint] a still whose first send threw stays owned by submission with its identity: retirement's last
        //   drive selects the same frame, its admission converges on that owed record (an exact retry, not a second
        //   record), the send is accepted and nothing remains for a final gap.
        [Fact]
        public void RetireCapture_ConvergesOnTheOwedStill_WhenItsFirstSendThrew()
        {
            new CaptureRig().Run(rig =>
            {
                rig.Inventory.Stills = StillScript.ThrowOnce;
                CommandReference verified = Command("cmd-s", 5);
                AssertMediaStartup(rig);
                rig.Stream.Offer(At(3));
                Assert.Equal(BoundaryStatus.Protected, rig.Boundary(verified, BoundaryPhase.Start, null, 12, true).Status);
                rig.Stream.Offer(At(13));
                Assert.Throws<InvalidOperationException>(() => rig.Boundary(verified, BoundaryPhase.EndSucceeded, null, 13.5, true));

                Assert.Equal(RetireCaptureStatus.Retired, rig.Retire(null, null, 14).Status);

                CandidateRequest[] attempts = rig.Inventory.CandidatesSnapshot();
                Assert.Equal(2, attempts.Length);
                Assert.Equal(attempts[0].Occurrence.OccurrenceId, attempts[1].Occurrence.OccurrenceId);
                Assert.Empty(Assert.Single(rig.Inventory.RetirementsSnapshot(), r => r.Producer.Source == EvidenceSourceKind.BrowserFrames).FinalGaps);
                Assert.Empty(rig.Inventory.GapsSnapshot());
            });
        }

        // [Constraint] frames sampled at 1, 3, 5, 8 and 13 s, then a line started at 12 s (protected from 2 s, its
        //   lead-in) and one more frame at 15 s, after the 14 s cutoff.
        private static void OpenLine(CaptureRig rig, CommandReference command)
        {
            AssertMediaStartup(rig);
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
            new CaptureRig().Run(rig =>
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
                for (int n = 0; n < window.Missing.Length; n++)
                {
                    string ordinal = (n + 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
                    Assert.Equal(ValueDigest.Of(ImmutableArray.Create(job.Producer.ExecutionId, "window-missing", window.WindowId, ordinal)), window.Missing[n].GapId);
                }
                Assert.Equal(new[] { EvidenceSourceKind.BrowserFrames, EvidenceSourceKind.ResourceSeries }, rig.Inventory.RetirementsSnapshot().Select(r => r.Producer.Source).OrderBy(s => s.ToString()).ToArray());
                Assert.Equal(At(14).SourceTick, Assert.Single(rig.Stream.RetireCutoffs).SourceTick);
                Assert.False(rig.TemporaryFilesRemain());
            });
        }

        // [Constraint] after a definitive Refused no terminal is established: retirement still stops the sources,
        //   fences both producers and finishes the buffer, while the open protection ends Unresolved with no window,
        //   job, candidate, trigger or gap.
        [Fact]
        public void RetireCapture_EndsAnOpenProtectionUnresolved_WhenNoTerminalIsEstablished()
        {
            new CaptureRig().Run(rig =>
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
            });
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
            new CaptureRig().Run(rig =>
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
            });
        }

        // [Constraint] a verification line that succeeds submits the one frame sampled at or nearest before its end as
        //   its per-run still (the frame at 13 s for an end at 13.5 s, never the later 15 s one) and then releases its
        //   protection; no window or job follows a success.
        [Fact]
        public void RecordCommandBoundary_SubmitsTheNearestEarlierStillThenReleases_WhenAVerificationLineSucceeds()
        {
            new CaptureRig().Run(rig =>
            {
                CommandReference verified = Command("cmd-s", 5);
                AssertMediaStartup(rig);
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
            });
        }

        // [Constraint] a selected still whose delivery stays unknown is owned by submission, not dropped: Flush gives
        //   it one more exact attempt and, still unknown at FrameProducer's retirement, it travels as that producer's
        //   final DeliveryUnconfirmed gap (StillReplyUnknown) of its own obligation, at the frame's time, while the
        //   no-terminal retirement completes.
        [Fact]
        public void RetireCapture_CarriesAnUnconfirmedStillAsAFinalGap_WhenNoTerminalIsEstablished()
        {
            new CaptureRig().Run(rig =>
            {
                rig.Inventory.Stills = StillScript.LoseReply;
                CommandReference verified = Command("cmd-s", 5);
                AssertMediaStartup(rig);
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
            });
        }

        // [Constraint] while an admitted ending boundary is still inside its window delivery, retirement latches the
        //   cutoff, closes admission (a later Start is Released with no effect) and answers Owed(CaptureCalls) without
        //   fencing any producer; once that call actually returns, the next attempt retires with its delivered window.
        [Fact]
        public void RetireCapture_AnswersOwedCaptureCallsWithoutAFence_WhileAnAdmittedBoundaryActs()
        {
            using (var release = new ManualResetEventSlim(false))
            new CaptureRig().Run(rig =>
            {
                CommandReference failed = Command("cmd-c", 3);
                OpenLine(rig, failed);
                rig.Inventory.HoldJobs(release);
                Task<BoundaryAnswer> acting = Task.Run(() => rig.Boundary(failed, BoundaryPhase.EndFailed, TriggerClass.BlockingFailure, 13.5));
                rig.OwnBoundary(acting);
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
            });
        }
    }
}
