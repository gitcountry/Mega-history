//◆ Scope:        Verifies encoding, existing outputs and native retirement through public offers.
//◆ Best-known arts: owner-local contract cases; independent observations; healthy progression.
//◇ Minimal sufficiency: public-offer-only cases; local fail-loud stand-ins replace obsolete private ones.
using System;
using System.IO;
using System.Security.Cryptography;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos;
using Mega.Tests.TestFacilities.Controls_FileOplocks;
using Xunit;

namespace Mega.Tests.TestExecutionEvidence.Encodes_EvidenceVideos
{
    public sealed class VideoProcessingBoxTest
    {
        //◆ Meaning:
        //◆   From:       Public construction returns processing and retirement.
        //◆   Warrants:   Both offers reference the same attempt owner.
        //◆   Excludes:   A native execution or calls to the received ports.

        //◇ Reason:
        //◇   Choice:     Use fail-loud received ports for the construction case.
        //◇   Because:    Any call during construction falsifies the claimed inert wiring.
        [Fact]
        public void Create_OneAttemptOwnerServesBothOfferedOperations()
        {
            var sourceRoot = new StorageRoot("C:\\mega-root");
            EvidenceVideosOffer offer = EncodesEvidenceVideosSetup.Compose(sourceRoot,
                "C:\\mega-scratch\\box04", "C:\\mega-exclusion\\box04", TimeProvider.System);

            Assert.NotNull(offer);
            Assert.NotNull(offer.Processing);
            Assert.NotNull(offer.Retirement);
            Assert.Same((object)offer.Processing, (object)offer.Retirement);
        }

        //◆ Meaning:
        //◆   From:       Public processing with real JPEG files, native encoding, exclusion and an independent read of
        //◆               the output.
        //◆   Warrants:   The returned binding describes the produced file for the named input tuple, and the accepted
        //◆               sources remain.
        //◆   Excludes:   Durable completion, OS resource measurement, framing-rule correctness, decoded pixels and
        //◆               sample count.
        [Fact]
        public void ProcessVideo_ExactOrdinaryFramesProduceVerifiedCandidateNotDurableCompletion()
        {
            EncodesEvidenceVideosSetup.NativeJob job =
                EncodesEvidenceVideosSetup.StartNativeJob(TimeProvider.System);
            VideoProcessingAnswer answer = null;
            long producedLength = -1;
            string producedDigest = null;
            bool framesRemain = false;
            VideoRetirementStatus retirement;
            try
            {
                answer = job.Offer.Processing.ProcessVideo(job.Request, CancellationToken.None);
                ReadProduced(answer, out producedLength, out producedDigest);
                framesRemain = File.Exists(job.FirstFramePath) && File.Exists(job.SecondFramePath);
            }
            finally
            {
                retirement = job.RetireAndRelease();
            }

            AssertVerifiedCandidate(answer, job.Request.Specification.MaxVideoBytes,
                producedLength, producedDigest);
            Assert.Equal(job.Request.ScratchLocator, answer.VerifiedOutput.Locator);
            Assert.StartsWith(job.ScratchRoot, answer.VerifiedOutput.Locator, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(job.SourceRoot, answer.VerifiedOutput.Locator, StringComparison.OrdinalIgnoreCase);
            Assert.True(framesRemain);
            Assert.Equal(VideoRetirementStatus.Retired, retirement);
            Assert.True(job.TemporaryFilesRemoved);
        }

        //◆ Meaning:
        //◆   From:       Unavailable then healthy controlled observations through ProcessVideo.
        //◆   Warrants:   The real admission unit first defers before native work and later admits a fresh course to
        //◆               Verified.

        //◇ Reason:
        //◇   Choice:     Read the output before retiring the owner.
        //◇   Because:    Retirement releases the scenario's directory.
        [Fact]
        public void ProcessVideo_UnavailableMachineReadDefersThenIndependentHealthyWorkProgresses()
        {
            EncodesEvidenceVideosSetup.NativeJob job = EncodesEvidenceVideosSetup.StartNativeJob(
                TimeProvider.System,
                EncodesEvidenceVideosSetup.Sequenced(EncodesEvidenceVideosSetup.UnavailableReading(),
                    EncodesEvidenceVideosSetup.ReadingAt(7.0)));
            VideoRetirementStatus retirement;
            VideoProcessingAnswer deferred = null;
            VideoProcessingAnswer progressed = null;
            bool deferredLeftNoScratch = false;
            long producedLength = -1;
            string producedDigest = null;
            try
            {
                deferred = job.Offer.Processing.ProcessVideo(job.Request, CancellationToken.None);
                deferredLeftNoScratch = !File.Exists(job.Request.ScratchLocator);
                progressed = job.Offer.Processing.ProcessVideo(job.Request, CancellationToken.None);
                ReadProduced(progressed, out producedLength, out producedDigest);
            }
            finally
            {
                retirement = job.RetireAndRelease();
            }

            Assert.NotNull(deferred);
            Assert.Equal(VideoProcessingStatus.Pending, deferred.Status);
            Assert.Equal(VideoPendingReason.Unknown, deferred.Pending);
            Assert.Null(deferred.VerifiedOutput);
            Assert.Null(deferred.IrrecoverableReason);
            Assert.True(deferredLeftNoScratch, "the unavailable-read deferral left a scratch output behind");

            AssertVerifiedCandidate(progressed, job.Request.Specification.MaxVideoBytes,
                producedLength, producedDigest);
            Assert.Equal(VideoRetirementStatus.Retired, retirement);
            Assert.True(job.TemporaryFilesRemoved);
        }

        //◆ Meaning:
        //◆   From:       The frozen cap is below the real output size and below the free-disk observation.
        //◆   Warrants:   The cap admits the start on disk and refuses the oversize output after decode. The owner
        //◆               removes its scratch and leaves accepted inputs.

        //◇ Reason:
        //◇   Choice:     Assert Removed and check physical absence before retirement.
        //◇   Because:    Remaining also supplies a nonnull cleanup answer, and retirement would erase the separate
        //◇               scratch witness.
        [Fact]
        public void ProcessVideo_FrozenOutputByteLimitRefusesOversizeWithoutDeletingInputs()
        {
            EncodesEvidenceVideosSetup.NativeJob job = EncodesEvidenceVideosSetup.StartNativeJob(
                TimeProvider.System, maxVideoBytes: 32);
            VideoProcessingAnswer answer = null;
            VideoRetirementStatus retirement;
            bool scratchAbsent = false;
            bool firstFrameRemains = false;
            bool secondFrameRemains = false;
            try
            {
                answer = job.Offer.Processing.ProcessVideo(job.Request, CancellationToken.None);
                scratchAbsent = !File.Exists(job.Request.ScratchLocator);
                firstFrameRemains = File.Exists(job.FirstFramePath);
                secondFrameRemains = File.Exists(job.SecondFramePath);
            }
            finally
            {
                retirement = job.RetireAndRelease();
            }

            Assert.NotNull(answer);
            Assert.Equal(VideoProcessingStatus.Irrecoverable, answer.Status);
            Assert.NotNull(answer.IrrecoverableReason);
            Assert.Null(answer.VerifiedOutput);
            Assert.Equal(VideoPendingReason.None, answer.Pending);
            Assert.Equal(CleanupOutcome.Removed, answer.Scratch);
            Assert.True(scratchAbsent, "the refused attempt's own scratch output is still on disk");
            Assert.True(firstFrameRemains, "the first accepted source frame was deleted");
            Assert.True(secondFrameRemains, "the second accepted source frame was deleted");
            Assert.Equal(VideoRetirementStatus.Retired, retirement);
            Assert.True(job.TemporaryFilesRemoved);
        }

        //◆ Meaning:
        //◆   From:       An existing scratch file followed by Busy for a distinct request after the controlled pause
        //◆               observation.
        //◆   Warrants:   A real session still holds the attempt and excludes the other execution, activation and job.

        //◇ Reason:
        //◇   Choice:     Combine the live scratch witness with the later Busy response.
        //◇   Because:    Pending with Cpu is also reachable when the encoder deferred before opening.

        //◇ Assumption:
        //◇   Source:     The real encoder's one-tick slice guard and its two-frame native work.
        //◇   Fact:       Two compose, convert and write-sample cycles cannot complete inside the arranged 100 ns slice,
        //◇               so between-slice admission is exercised.
        [Fact]
        public void ProcessVideo_PendingNativeAttemptDoesNotBecomeAnotherExecutionsWork()
        {
            EncodesEvidenceVideosSetup.NativeJob job = EncodesEvidenceVideosSetup.StartNativeJob(
                TimeProvider.System,
                EncodesEvidenceVideosSetup.Sequenced(EncodesEvidenceVideosSetup.ReadingAt(7.0),
                    EncodesEvidenceVideosSetup.ReadingAt(96.0)),
                TimeSpan.FromTicks(1));
            VideoProcessingAnswer paused = null;
            VideoProcessingAnswer foreignAnswer = null;
            VideoRetirementStatus retirement;
            bool ownScratchHeld = false;
            try
            {
                paused = job.Offer.Processing.ProcessVideo(job.Request, CancellationToken.None);
                ownScratchHeld = File.Exists(job.Request.ScratchLocator);
                ProcessVideoRequest foreign = EncodesEvidenceVideosSetup.ForeignRequest(job, TimeProvider.System,
                    "exec-foreign-pending", "job-foreign-pending", "attempt-foreign");
                foreignAnswer = job.Offer.Processing.ProcessVideo(foreign, CancellationToken.None);
            }
            finally
            {
                retirement = job.RetireAndRelease();
            }

            Assert.NotNull(paused);
            Assert.Equal(VideoProcessingStatus.Pending, paused.Status);
            Assert.Equal(VideoPendingReason.Cpu, paused.Pending);
            Assert.Null(paused.VerifiedOutput);
            Assert.True(ownScratchHeld, "the paused attempt holds no native output of its own");

            Assert.NotNull(foreignAnswer);
            Assert.Equal(VideoProcessingStatus.Busy, foreignAnswer.Status);
            Assert.Equal(VideoPendingReason.EncoderBusy, foreignAnswer.Pending);
            Assert.Null(foreignAnswer.VerifiedOutput);
            Assert.Null(foreignAnswer.Scratch);

            Assert.Equal(VideoRetirementStatus.Retired, retirement);
            Assert.True(job.TemporaryFilesRemoved);
        }

        //◆ Meaning:
        //◆   From:       VerifyExisting succeeds after copying the already verified scratch into its published location
        //◆               and deleting scratch and raw inputs.
        //◆   Warrants:   The existing-output route verifies the named published file without the original files.
        //◆   Excludes:   Actual no-replace publication by its owning course.
        [Fact]
        public void VerifyExisting_ExactFinalOutputIsVerifiedWithoutRawFramesOrNewEncode()
        {
            EncodesEvidenceVideosSetup.NativeJob job = EncodesEvidenceVideosSetup.StartNativeJob(TimeProvider.System);
            const string relative = "published/output.mp4";
            VideoProcessingAnswer encoded;
            VideoProcessingAnswer verified = null;
            VideoRetirementStatus retirement;
            try
            {
                encoded = job.Offer.Processing.ProcessVideo(job.Request, CancellationToken.None);
                Assert.Equal(VideoProcessingStatus.Verified, encoded.Status);
                string published = EncodesEvidenceVideosSetup.PublishCopy(job, relative,
                    encoded.VerifiedOutput.Locator);
                Assert.True(File.Exists(published));

                File.Delete(encoded.VerifiedOutput.Locator);
                File.Delete(job.FirstFramePath);
                File.Delete(job.SecondFramePath);

                VideoVerificationRequest request = EncodesEvidenceVideosSetup.Verification(job, TimeProvider.System,
                    relative);
                verified = job.Offer.Processing.VerifyExisting(request, CancellationToken.None);
            }
            finally
            {
                retirement = job.RetireAndRelease();
            }

            Assert.NotNull(verified);
            Assert.Equal(VideoProcessingStatus.Verified, verified.Status);
            Assert.Equal(VideoPendingReason.None, verified.Pending);
            Assert.Null(verified.IrrecoverableReason);
            Assert.Null(verified.Scratch);
            Assert.NotNull(verified.VerifiedOutput);
            Assert.Equal(relative, verified.VerifiedOutput.Locator);
            Assert.NotNull(verified.VerifiedOutput.Content);
            Assert.True(verified.VerifiedOutput.Content.Length > 0);
            Assert.Equal(VideoRetirementStatus.Retired, retirement);
        }

        //◆ Meaning:
        //◆   From:       The malformed traversal locator, half-truncated file and restored file in this case.
        //◆   Warrants:   The locator is refused, the truncation never verifies, and the restored file verifies. The
        //◆               truncation may answer Irrecoverable, Pending or Uncertain.
        //◆   Excludes:   Historical producer attribution or rejection of every possible changed file.
        [Fact]
        public void VerifyExisting_ChangedBytesOrForeignOutputNeverReturnVerified()
        {
            EncodesEvidenceVideosSetup.NativeJob job = EncodesEvidenceVideosSetup.StartNativeJob(TimeProvider.System);
            const string relative = "published/output.mp4";
            const string escapingRelative = "../exec-foreign-output/published/output.mp4";
            VideoProcessingAnswer corrupted = null;
            VideoProcessingAnswer escapingPath = null;
            VideoProcessingAnswer healthy = null;
            VideoRetirementStatus retirement;
            try
            {
                VideoProcessingAnswer encoded = job.Offer.Processing.ProcessVideo(job.Request, CancellationToken.None);
                Assert.Equal(VideoProcessingStatus.Verified, encoded.Status);
                string published = EncodesEvidenceVideosSetup.PublishCopy(job, relative,
                    encoded.VerifiedOutput.Locator);

                //◇ Reason:
                //◇   Choice:     Supply a malformed traversal string with an otherwise admissible identity.
                //◇   Because:    The locator shape is rejected before native work, so the test needs no foreign file.
                escapingPath = job.Offer.Processing.VerifyExisting(
                    EncodesEvidenceVideosSetup.Verification(job, TimeProvider.System, escapingRelative),
                    CancellationToken.None);

                byte[] original = File.ReadAllBytes(published);
                byte[] truncated = new byte[original.Length / 2];
                Array.Copy(original, truncated, truncated.Length);
                File.WriteAllBytes(published, truncated);

                VideoVerificationRequest firstRequest = EncodesEvidenceVideosSetup.Verification(job,
                    TimeProvider.System, relative);
                corrupted = job.Offer.Processing.VerifyExisting(firstRequest, CancellationToken.None);

                File.WriteAllBytes(published, original);
                VideoVerificationRequest secondRequest = EncodesEvidenceVideosSetup.Verification(job,
                    TimeProvider.System, relative);
                healthy = job.Offer.Processing.VerifyExisting(secondRequest, CancellationToken.None);
            }
            finally
            {
                retirement = job.RetireAndRelease();
            }

            Assert.NotNull(escapingPath);
            Assert.Equal(VideoProcessingStatus.Refused, escapingPath.Status);
            Assert.Equal(VideoPendingReason.None, escapingPath.Pending);
            Assert.Null(escapingPath.VerifiedOutput);

            Assert.NotNull(corrupted);
            Assert.NotEqual(VideoProcessingStatus.Verified, corrupted.Status);
            Assert.NotEqual(VideoProcessingStatus.Refused, corrupted.Status);
            Assert.True(corrupted.Status == VideoProcessingStatus.Irrecoverable
                || corrupted.Status == VideoProcessingStatus.Uncertain
                || corrupted.Status == VideoProcessingStatus.Pending,
                "unexpected status for a changed published file: " + corrupted.Status);
            Assert.Null(corrupted.VerifiedOutput);
            if (corrupted.Status == VideoProcessingStatus.Irrecoverable)
                Assert.NotNull(corrupted.IrrecoverableReason);

            Assert.NotNull(healthy);
            Assert.Equal(VideoProcessingStatus.Verified, healthy.Status);
            Assert.NotNull(healthy.VerifiedOutput);
            Assert.True(healthy.VerifiedOutput.Content.Length > 0);
            Assert.Equal(relative, healthy.VerifiedOutput.Locator);
            Assert.Equal(VideoRetirementStatus.Retired, retirement);
        }

        //◇ Reason:
        //◇   Choice:     Observe the OS oplock break before asking the public offer to retire.
        //◇   Because:    The notification witnesses the actual native frame open while the call is held.

        //◆ Meaning:
        //◆   From:       Retirement while the file open is held, followed by release and another retirement.
        //◆   Warrants:   The first call reports Expired with the exact attempt still owed and the file present.
        //◆               Releasing the hold lets the pending call return without certifying output. A later actual join
        //◆               establishes retirement and allows cleanup.

        //◇ Assumption:
        //◇   Source:     The real OS hold and this case's 2 s retirement cut.
        //◇   Fact:       The held native open stays blocked until the test closes the oplock. The elapsed cut explains
        //◇               the public Expired answer over an owed native owner.
        [Fact]
        public void Retire_OwedNativeWorkIsDisclosedUntilActualPhysicalCompletion()
        {
            EncodesEvidenceVideosSetup.NativeJob job =
                EncodesEvidenceVideosSetup.StartNativeJob(TimeProvider.System);
            VideoProcessingAnswer heldAnswer = null;
            Exception heldFailure = null;
            VideoRetirement duringHold = null;
            VideoRetirementStatus finalRetirement;
            bool nativeReadHeld = false;
            bool joined = false;
            bool scratchKept = false;
            bool framesKept = false;
            var worker = new Thread(() =>
            {
                try { heldAnswer = job.Offer.Processing.ProcessVideo(job.Request, CancellationToken.None); }
                catch (Exception failure) { heldFailure = failure; }
            });
            worker.IsBackground = true;
            try
            {
                using (FileOpenOplock hold = FileOpenOplock.Open(job.FirstFramePath))
                {
                    try
                    {
                        worker.Start();
                        nativeReadHeld = hold.WaitBreak(TimeSpan.FromSeconds(30));
                        if (nativeReadHeld)
                            duringHold = job.Offer.Retirement.Retire(
                                new MonotonicCut(TimeProvider.System.GetTimestamp(), TimeSpan.FromSeconds(2)),
                                CancellationToken.None);
                        scratchKept = File.Exists(job.Request.ScratchLocator);
                        framesKept = File.Exists(job.FirstFramePath) && File.Exists(job.SecondFramePath);
                    }
                    finally
                    {
                        hold.Close();
                    }
                }
                joined = worker.Join(TimeSpan.FromSeconds(60));
            }
            finally
            {
                finalRetirement = job.RetireAndRelease();
            }

            Assert.True(nativeReadHeld, "the real encoder never reached its own frame read under the oplock");
            Assert.True(joined, "the held call did not return after the oplock was released");
            Assert.Null(heldFailure);

            Assert.NotNull(duringHold);
            Assert.NotEqual(VideoRetirementStatus.Retired, duringHold.Status);
            Assert.Equal(VideoRetirementStatus.Expired, duringHold.Status);
            Assert.NotNull(duringHold.Binding);
            Assert.Equal(job.Request.Binding.ExecutionId, duringHold.Binding.ExecutionId);
            Assert.Equal(job.Request.Binding.ActivationId, duringHold.Binding.ActivationId);
            Assert.Equal(job.Request.Job.JobId, duringHold.JobId);
            Assert.Equal(job.Request.AttemptId, duringHold.AttemptId);
            Assert.True(scratchKept, "the unjoined retirement removed this attempt's own output");
            Assert.True(framesKept, "the unjoined retirement removed an accepted source frame");

            Assert.NotNull(heldAnswer);
            Assert.NotEqual(VideoProcessingStatus.Verified, heldAnswer.Status);
            Assert.Equal(VideoProcessingStatus.Busy, heldAnswer.Status);
            Assert.Equal(VideoPendingReason.EncoderBusy, heldAnswer.Pending);
            Assert.Null(heldAnswer.VerifiedOutput);

            Assert.Equal(VideoRetirementStatus.Retired, finalRetirement);
            Assert.True(job.TemporaryFilesRemoved);
        }

        //◆ Meaning:
        //◆   From:       An exact, bound opaque frame rejected by the real image provider through the public offer.
        //◆   Warrants:   Its own attempt ends while the job remains Pending. The case observes no candidate or
        //◆               irrecoverable reason, and both accepted source frames remain.

        //◇ Reason:
        //◇   Choice:     Pair Removed and an independent scratch-absence check with verification of a distinct job on
        //◇               the same owner.
        //◇   Because:    The first attempt actually opened and was cleaned up, and the neighbor's verification observes
        //◇               the freed native slot.

        //◇ Reason:
        //◇   Choice:     Supply this case's exact opaque bytes through its controlled framing port.
        //◇   Because:    The admitted bounds, digest and framing isolate the actual image-provider refusal. A real
        //◇               capture's provider behavior is outside the case.
        [Fact]
        public void ProcessVideo_AnOpaqueFrameEndsItsOwnSessionThenADifferentJobOnTheSameOfferVerifies()
        {
            EncodesEvidenceVideosSetup.NativeJob job = EncodesEvidenceVideosSetup.StartNativeJob(
                TimeProvider.System, opaqueFirstFrame: true);
            VideoProcessingAnswer ended = null;
            VideoProcessingAnswer neighbour = null;
            VideoRetirementStatus retirement;
            bool scratchAbsent = false;
            bool firstFrameRemains = false;
            bool secondFrameRemains = false;
            long producedLength = -1;
            string producedDigest = null;
            try
            {
                ended = job.Offer.Processing.ProcessVideo(job.Request, CancellationToken.None);
                scratchAbsent = !File.Exists(job.Request.ScratchLocator);
                firstFrameRemains = File.Exists(job.FirstFramePath);
                secondFrameRemains = File.Exists(job.SecondFramePath);
                ProcessVideoRequest sibling = EncodesEvidenceVideosSetup.NeighbourRequest(job,
                    TimeProvider.System, "job-neighbour-nativebox06", "attempt-neighbour");
                neighbour = job.Offer.Processing.ProcessVideo(sibling, CancellationToken.None);
                ReadProduced(neighbour, out producedLength, out producedDigest);
            }
            finally
            {
                retirement = job.RetireAndRelease();
            }

            Assert.NotNull(ended);
            Assert.Equal(VideoProcessingStatus.Pending, ended.Status);
            //◆ Meaning:
            //◆   From:       Pending with AttemptEnded in this public provider case.
            //◆   Warrants:   The real producer issued the exact attempt-custody reason consumed by recovery.
            //◆   Excludes:   A dispatch run or a terminal standing for the job.
            Assert.Equal(VideoPendingReason.AttemptEnded, ended.Pending);
            Assert.Null(ended.VerifiedOutput);
            Assert.Null(ended.IrrecoverableReason);
            Assert.Equal(CleanupOutcome.Removed, ended.Scratch);
            Assert.True(scratchAbsent, "the ended attempt's own scratch output is still on disk");
            Assert.True(firstFrameRemains, "the refused frame was deleted");
            Assert.True(secondFrameRemains, "the second accepted source frame was deleted");

            AssertVerifiedCandidate(neighbour, job.Request.Specification.MaxVideoBytes, producedLength,
                producedDigest);
            Assert.Equal(VideoRetirementStatus.Retired, retirement);
            Assert.True(job.TemporaryFilesRemoved);
        }

        //◆ Duty:
        //◆   Actor:      The case.
        //◆   Do:         Read the produced candidate while the scenario still owns the files, before retirement
        //◆               releases the tree.
        private static void ReadProduced(VideoProcessingAnswer answer, out long length, out string digest)
        {
            length = -1;
            digest = null;
            if (answer == null || answer.VerifiedOutput == null) return;
            byte[] produced = File.ReadAllBytes(answer.VerifiedOutput.Locator);
            length = produced.Length;
            using (var hash = new SHA256Managed())
                digest = BitConverter.ToString(hash.ComputeHash(produced)).Replace("-", string.Empty)
                    .ToLowerInvariant();
        }

        //◆ Meaning:
        //◆   From:       The returned binding matches the case's own read of the produced file.
        //◆   Warrants:   An independently checked Verified candidate.
        private static void AssertVerifiedCandidate(VideoProcessingAnswer answer, long maxVideoBytes,
            long length, string digest)
        {
            Assert.NotNull(answer);
            Assert.Equal(VideoProcessingStatus.Verified, answer.Status);
            Assert.Equal(VideoPendingReason.None, answer.Pending);
            Assert.Null(answer.IrrecoverableReason);
            Assert.Null(answer.Scratch);
            Assert.NotNull(answer.VerifiedOutput);
            Assert.NotNull(answer.VerifiedOutput.Content);
            Assert.True(length > 0, "no produced candidate file was read before the retirement");
            Assert.Equal(length, answer.VerifiedOutput.Content.Length);
            Assert.Equal(digest, answer.VerifiedOutput.Content.Sha256.ToLowerInvariant());
            Assert.True(length <= maxVideoBytes);
        }
    }
}
