//◆ Scope: Verifies encoding, existing outputs, native retirement and the host's class while encoding via public offers.
using System;
using System.Collections.Generic;
using System.Diagnostics;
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
        //◆ BoundInference:
        //◆   From:       Public construction succeeds with received ports that throw on any call.
        //◆   Warrants:   Both offers reference the same attempt owner. Construction calls neither port.
        //◆   LeavesOpen: Behavior when either offered operation is invoked.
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

        //◆ BoundInference:
        //◆   From:       Public processing with real JPEG files, native encoding, exclusion and an independent read of
        //◆               the output.
        //◆   Warrants:   The returned binding describes the produced file for the named input tuple, and the accepted
        //◆               sources remain.
        //◆   LeavesOpen: Durable completion, OS resource measurement, framing-rule correctness, decoded pixels and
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
                answer = EncodesEvidenceVideosSetup.Asked(
                    () => job.Offer.Processing.ProcessVideo(job.Request, CancellationToken.None));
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

        //◆ BoundInference:
        //◆   From:       Unavailable then healthy controlled observations through ProcessVideo.
        //◆   Warrants:   The real admission unit first defers before native work and later admits a fresh course to
        //◆               Verified.
        //◇ JustifyNonobviousChoice:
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
                progressed = EncodesEvidenceVideosSetup.Asked(
                    () => job.Offer.Processing.ProcessVideo(job.Request, CancellationToken.None));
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

        //◆ BoundInference:
        //◆   From:       A changed accepted input binding or a cap below the real output and free-disk observation.
        //◆   Warrants:   The real native path names the input contradiction or the decoded output bound, removes
        //◆               its scratch and leaves the source files.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Assert Removed and check physical absence before retirement.
        //◇   Because:    Remaining also supplies a nonnull cleanup answer, and retirement would erase the separate
        //◇               scratch witness.
        [Fact]
        public void ProcessVideo_InputOrOutputContradictionKeepsItsActualCauseWithoutDeletingInputs()
        {
            foreach (bool changedInput in new[] { false, true })
            {
                EncodesEvidenceVideosSetup.NativeJob job = changedInput
                    ? EncodesEvidenceVideosSetup.StartNativeJob(TimeProvider.System)
                    : EncodesEvidenceVideosSetup.StartNativeJob(TimeProvider.System, maxVideoBytes: 32);
                VideoProcessingAnswer answer = null;
                VideoRetirementStatus retirement;
                bool scratchAbsent = false, firstFrameRemains = false, secondFrameRemains = false;
                try
                {
                    if (changedInput)
                    {
                        byte[] bytes = File.ReadAllBytes(job.FirstFramePath);
                        bytes[0] ^= 1;
                        File.WriteAllBytes(job.FirstFramePath, bytes);
                    }
                    answer = EncodesEvidenceVideosSetup.Asked(
                        () => job.Offer.Processing.ProcessVideo(job.Request, CancellationToken.None));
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
                Assert.Equal(changedInput
                    ? "the encoder rejected this attempt's accepted frames: "
                        + "the frame file's own bytes are not its accepted content binding"
                    : "the output exceeds the frozen maximum output bytes", answer.IrrecoverableReason);
                Assert.Null(answer.VerifiedOutput);
                Assert.Equal(VideoPendingReason.None, answer.Pending);
                Assert.Equal(CleanupOutcome.Removed, answer.Scratch);
                Assert.True(scratchAbsent, "the refused attempt's own scratch output is still on disk");
                Assert.True(firstFrameRemains, "the first accepted source frame was deleted");
                Assert.True(secondFrameRemains, "the second accepted source frame was deleted");
                Assert.Equal(VideoRetirementStatus.Retired, retirement);
                Assert.True(job.TemporaryFilesRemoved);
            }
        }

        //◆ BoundInference:
        //◆   From:       An existing scratch file followed by Busy for a distinct request after the controlled pause
        //◆               observation.
        //◆   Warrants:   A real session still holds the attempt and excludes the other execution, activation and job.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Arrange a one-tick slice and require both live scratch and a foreign Busy answer.
        //◇   Because:    The short slice exposes the between-slice resource check. Pending with Cpu alone also
        //◇               occurs when admission defers before opening.
        [Fact]
        public void ProcessVideo_PendingNativeAttemptDoesNotBecomeAnotherExecutionsWork()
        {
            var pause = new EncodesEvidenceVideosSetup.SlicePause();
            EncodesEvidenceVideosSetup.NativeJob job = EncodesEvidenceVideosSetup.StartNativeJob(
                TimeProvider.System, pause, TimeSpan.FromTicks(1));
            VideoProcessingAnswer paused = null;
            VideoProcessingAnswer foreignAnswer = null;
            VideoRetirementStatus retirement;
            bool ownScratchHeld = false;
            try
            {
                paused = EncodesEvidenceVideosSetup.Asked(() =>
                {
                    pause.Calling();
                    return job.Offer.Processing.ProcessVideo(job.Request, CancellationToken.None);
                });
                ownScratchHeld = File.Exists(job.Request.ScratchLocator);
                ProcessVideoRequest foreign = EncodesEvidenceVideosSetup.ForeignRequest(job, TimeProvider.System,
                    "exec-foreign-pending", "job-foreign-pending", "attempt-foreign");
                pause.Calling();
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

        //◆ BoundInference:
        //◆   From:       Verification succeeds after the fixture copies verified scratch to the published path and
        //◆               deletes scratch and raw inputs.
        //◆   Warrants:   Existing-output verification needs only the named published candidate.
        //◆   LeavesOpen: Actual no-replace publication by its owning course.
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
                encoded = EncodesEvidenceVideosSetup.Asked(
                    () => job.Offer.Processing.ProcessVideo(job.Request, CancellationToken.None));
                Assert.Equal(VideoProcessingStatus.Verified, encoded.Status);
                string published = EncodesEvidenceVideosSetup.PublishCopy(job, relative,
                    encoded.VerifiedOutput.Locator);
                Assert.True(File.Exists(published));

                File.Delete(encoded.VerifiedOutput.Locator);
                File.Delete(job.FirstFramePath);
                File.Delete(job.SecondFramePath);

                VideoVerificationRequest request = EncodesEvidenceVideosSetup.Verification(job, TimeProvider.System,
                    relative);
                verified = EncodesEvidenceVideosSetup.Asked(
                    () => job.Offer.Processing.VerifyExisting(request, CancellationToken.None));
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

        //◆ BoundInference:
        //◆   From:       The malformed traversal locator, half-truncated file and restored file in this case.
        //◆   Warrants:   The locator is refused, the truncation never verifies, and the restored file verifies. The
        //◆               truncation may answer Irrecoverable, Pending or Uncertain.
        //◆   LeavesOpen: Historical producer attribution or rejection of every possible changed file.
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
                VideoProcessingAnswer encoded = EncodesEvidenceVideosSetup.Asked(
                    () => job.Offer.Processing.ProcessVideo(job.Request, CancellationToken.None));
                Assert.Equal(VideoProcessingStatus.Verified, encoded.Status);
                string published = EncodesEvidenceVideosSetup.PublishCopy(job, relative,
                    encoded.VerifiedOutput.Locator);

                //◇ JustifyNonobviousChoice:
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
                corrupted = EncodesEvidenceVideosSetup.Asked(
                    () => job.Offer.Processing.VerifyExisting(firstRequest, CancellationToken.None));

                File.WriteAllBytes(published, original);
                VideoVerificationRequest secondRequest = EncodesEvidenceVideosSetup.Verification(job,
                    TimeProvider.System, relative);
                healthy = EncodesEvidenceVideosSetup.Asked(
                    () => job.Offer.Processing.VerifyExisting(secondRequest, CancellationToken.None));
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

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Observe the OS oplock break before asking the public offer to retire.
        //◇   Because:    The notification witnesses the actual native frame open while the call is held.
        //◆ BoundInference:
        //◆   From:       Retirement while the file open is held, followed by release and another retirement.
        //◆   Warrants:   The first call reports Expired with the exact attempt still owed and the file present. The
        //◆               caller's ask after retirement began is refused, or answered busy where retirement met it
        //◆               inside the attempt, without certifying output. A later actual join establishes retirement
        //◆               and allows cleanup.
        //◇ CiteReliedOnFact:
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
                try
                {
                    heldAnswer = EncodesEvidenceVideosSetup.Asked(
                        () => job.Offer.Processing.ProcessVideo(job.Request, CancellationToken.None));
                }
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
            Assert.True((heldAnswer.Status == VideoProcessingStatus.Refused
                    && heldAnswer.Pending == VideoPendingReason.None)
                || (heldAnswer.Status == VideoProcessingStatus.Busy
                    && heldAnswer.Pending == VideoPendingReason.EncoderBusy),
                "the ask after retirement began answered " + heldAnswer.Status + "/" + heldAnswer.Pending);
            Assert.Null(heldAnswer.VerifiedOutput);

            Assert.Equal(VideoRetirementStatus.Retired, finalRetirement);
            Assert.True(job.TemporaryFilesRemoved);
        }

        //◆ BoundInference:
        //◆   From:       An exact, bound opaque frame rejected by the real image provider through the public offer.
        //◆   Warrants:   Its own attempt ends while the job remains Pending. The case observes no candidate or
        //◆               irrecoverable reason, and both accepted source frames remain.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Pair Removed and an independent scratch-absence check with verification of a distinct job on
        //◇               the same owner.
        //◇   Because:    The first attempt actually opened and was cleaned up, and the neighbor's verification observes
        //◇               the freed native slot.
        //◇ JustifyNonobviousChoice:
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
                ended = EncodesEvidenceVideosSetup.Asked(
                    () => job.Offer.Processing.ProcessVideo(job.Request, CancellationToken.None));
                scratchAbsent = !File.Exists(job.Request.ScratchLocator);
                firstFrameRemains = File.Exists(job.FirstFramePath);
                secondFrameRemains = File.Exists(job.SecondFramePath);
                ProcessVideoRequest sibling = EncodesEvidenceVideosSetup.NeighbourRequest(job,
                    TimeProvider.System, "job-neighbour-nativebox06", "attempt-neighbour");
                neighbour = EncodesEvidenceVideosSetup.Asked(
                    () => job.Offer.Processing.ProcessVideo(sibling, CancellationToken.None));
                ReadProduced(neighbour, out producedLength, out producedDigest);
            }
            finally
            {
                retirement = job.RetireAndRelease();
            }

            Assert.NotNull(ended);
            Assert.Equal(VideoProcessingStatus.Pending, ended.Status);
            //◆ BoundInference:
            //◆   From:       Pending with AttemptEnded in this public provider case.
            //◆   Warrants:   The provider issues the attempt-custody reason consumed by recovery. The job remains
            //◆               pending.
            //◆   LeavesOpen: A dispatch run.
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

        //◆ BoundInference:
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

    //◆ Invariant:    Process-class cases run alone in their test host, after its parallel cases.
    [CollectionDefinition(Name, DisableParallelization = true)]
    public sealed class EncoderPriorityCollection
    {
        internal const string Name = "encoder process priority";
    }

    //◆ Precondition: A quiet machine. The sampler runs at the class it observes, so under load it can miss a body
    //◆               window.
    //◆ Precondition: Each case runs by exact selection in its own test host. Any other case's native work lowers a
    //◆               shared host, so a case observed beside others establishes nothing about its own call.
    [Collection(EncoderPriorityCollection.Name)]
    public sealed class VideoProcessingPriorityBoxTest
    {
        //◆ BoundInference:
        //◆   From:       An Above-Normal test host, a paused course that keeps its session, then a course that verifies
        //◆               on it, each asked again while its native step still acts.
        //◆   Warrants:   No sample during either course saw any class but Above-Normal, and the host was Above-Normal
        //◆               between the two courses on the kept session: the bracket lowers only from exactly Normal.
        //◆   LeavesOpen: The class inside a real worker process under load.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Set the host's class through the managed process object and put it back in a finally.
        //◇   Because:    The class the calls start from is the condition under test, and no launcher option sets it.
        [Fact]
        public void ProcessVideo_RunsAnAboveNormalHostUnlowered_AroundAKeptSession()
        {
            ProcessPriorityClass original = CurrentClass();
            var pause = new EncodesEvidenceVideosSetup.SlicePause();
            EncodesEvidenceVideosSetup.NativeJob job = EncodesEvidenceVideosSetup.StartNativeJob(
                TimeProvider.System, pause, TimeSpan.FromTicks(1));
            VideoProcessingAnswer paused = null;
            VideoProcessingAnswer finished = null;
            Samples first = null;
            Samples second = null;
            ProcessPriorityClass between = 0;
            ProcessPriorityClass after = 0;
            bool sessionKept = false;
            VideoRetirementStatus retirement;
            try
            {
                SetClass(ProcessPriorityClass.AboveNormal);
                first = Sampled(() => paused = EncodesEvidenceVideosSetup.Asked(() =>
                {
                    pause.Calling();
                    return job.Offer.Processing.ProcessVideo(job.Request, CancellationToken.None);
                }));
                between = CurrentClass();
                sessionKept = File.Exists(job.Request.ScratchLocator);
                pause.Resume();
                second = Sampled(() => finished = EncodesEvidenceVideosSetup.Asked(
                    () => job.Offer.Processing.ProcessVideo(job.Request, CancellationToken.None)));
                after = CurrentClass();
            }
            finally
            {
                try { SetClass(original); }
                finally { retirement = job.RetireAndRelease(); }
            }

            Assert.NotNull(paused);
            Assert.Equal(VideoProcessingStatus.Pending, paused.Status);
            Assert.Equal(VideoPendingReason.Cpu, paused.Pending);
            Assert.True(sessionKept, "the paused call kept no native session");
            Assert.NotNull(finished);
            Assert.Equal(VideoProcessingStatus.Verified, finished.Status);
            AssertOnly(first, ProcessPriorityClass.AboveNormal);
            AssertOnly(second, ProcessPriorityClass.AboveNormal);
            Assert.Equal(ProcessPriorityClass.AboveNormal, between);
            Assert.Equal(ProcessPriorityClass.AboveNormal, after);
            Assert.Equal(VideoRetirementStatus.Retired, retirement);
            Assert.True(job.TemporaryFilesRemoved);
            Assert.Equal(original, CurrentClass());
        }

        //◆ BoundInference:
        //◆   From:       The case sets its own host to Below-Normal before asking one verifying course to its end.
        //◆   Warrants:   The host stayed at its captured class: no sample during or after the asks saw any class but
        //◆               Below-Normal.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Set the host's class through the managed process object and put it back in a finally.
        //◇   Because:    The class the asks start from is the condition under test, and no launcher option sets it.
        [Fact]
        public void ProcessVideo_KeepsABelowNormalHostAtItsCapturedClass()
        {
            ProcessPriorityClass original = CurrentClass();
            EncodesEvidenceVideosSetup.NativeJob job =
                EncodesEvidenceVideosSetup.StartNativeJob(TimeProvider.System);
            VideoProcessingAnswer answer = null;
            Samples samples = null;
            ProcessPriorityClass after = 0;
            VideoRetirementStatus retirement;
            try
            {
                SetClass(ProcessPriorityClass.BelowNormal);
                samples = Sampled(() => answer = EncodesEvidenceVideosSetup.Asked(
                    () => job.Offer.Processing.ProcessVideo(job.Request, CancellationToken.None)));
                after = CurrentClass();
            }
            finally
            {
                try { SetClass(original); }
                finally { retirement = job.RetireAndRelease(); }
            }

            Assert.NotNull(answer);
            Assert.Equal(VideoProcessingStatus.Verified, answer.Status);
            Assert.True(samples.Joined, "the class sampler did not stop");
            Assert.True(samples.Count > 0, "the class sampler took no sample");
            Assert.Equal(new[] { ProcessPriorityClass.BelowNormal }, samples.Seen);
            Assert.Equal(ProcessPriorityClass.BelowNormal, after);
            Assert.Equal(VideoRetirementStatus.Retired, retirement);
            Assert.Equal(original, CurrentClass());
        }

        //◆ BoundInference:
        //◆   From:       A Normal test host and one course asked to its end from a thread the case started, with that
        //◆               thread's level read before and after each read of the host's class.
        //◆   Warrants:   While a body held the host at Below-Normal, the submitting thread was at Highest on both sides
        //◆               of a class read, and never at Normal on both sides of one. After the course the host is
        //◆               Normal and the thread is at Normal again.
        //◆   LeavesOpen: The levels inside a real worker process under load.
        [Fact]
        public void ProcessVideo_RaisesItsSubmittingThreadToHighest_WhileItHoldsANormalHostLowered()
        {
            Levels levels = SubmittedFrom(false);
            Assert.True(levels.Lowered > 0, "no sample saw the host Below-Normal: " + levels);
            Assert.True(levels.LoweredAtHighest > 0, "the submitting thread was never at Highest while the host was"
                + " lowered: " + levels);
            Assert.True(levels.LoweredAtNormal == 0, "the submitting thread stayed at Normal while the host was"
                + " lowered: " + levels);
            Assert.Equal(EncodesEvidenceVideosSetup.ThreadLevel.Normal, levels.ThreadAfter);
        }

        //◆ BoundInference:
        //◆   From:       The same course asked to its end from a pool thread.
        //◆   Warrants:   A pool thread is never raised, so the bodies it submits run without lowering the host: no
        //◆               sample saw the host Below-Normal or the pool thread at any level but Normal.
        [Fact]
        public void ProcessVideo_NeitherRaisesAPoolThreadNorLowersTheHost_ForTheBodiesItSubmits()
        {
            Levels levels = SubmittedFrom(true);
            Assert.True(levels.Count > 0, "the sampler took no sample: " + levels);
            Assert.True(levels.Lowered == 0, "a sample saw the host Below-Normal: " + levels);
            Assert.Equal(new[] { EncodesEvidenceVideosSetup.ThreadLevel.Normal }, levels.ThreadSeen);
            Assert.Equal(EncodesEvidenceVideosSetup.ThreadLevel.Normal, levels.ThreadAfter);
        }

        private sealed class Levels
        {
            internal VideoProcessingAnswer Answer;
            internal Exception Failure;
            internal int Count;
            internal int Lowered;
            internal int LoweredAtHighest;
            internal int LoweredAtNormal;
            internal int[] ThreadSeen = new int[0];
            internal int ThreadAfter = -1;
            internal ProcessPriorityClass ClassAfter;

            public override string ToString()
            {
                return Count + " samples, " + Lowered + " lowered, " + LoweredAtHighest + " lowered at Highest, "
                    + LoweredAtNormal + " lowered at Normal, levels seen " + string.Join(",", ThreadSeen);
            }
        }

        //◆ Duty:
        //◆   Actor:      The case.
        //◆   Do:         Set the host to Normal and ask one course to its end from a thread the case starts, or from a
        //◆               pool thread. Until the course ends, read that thread's level on both sides of each read of
        //◆               the host's class. Put the class back and retire the job before answering what was seen.
        private static Levels SubmittedFrom(bool pool)
        {
            ProcessPriorityClass original = CurrentClass();
            EncodesEvidenceVideosSetup.NativeJob job =
                EncodesEvidenceVideosSetup.StartNativeJob(TimeProvider.System);
            var levels = new Levels();
            var seen = new List<int>();
            EncodesEvidenceVideosSetup.ThreadLevel level = null;
            VideoRetirementStatus retirement;
            try
            {
                SetClass(ProcessPriorityClass.Normal);
                using (var opened = new ManualResetEventSlim(false))
                using (var finished = new ManualResetEventSlim(false))
                {
                    Action submit = () =>
                    {
                        try
                        {
                            level = EncodesEvidenceVideosSetup.ThreadLevel.OfCurrentThread();
                            opened.Set();
                            levels.Answer = EncodesEvidenceVideosSetup.Asked(
                                () => job.Offer.Processing.ProcessVideo(job.Request, CancellationToken.None));
                            levels.ThreadAfter = level.Read();
                            levels.ClassAfter = CurrentClass();
                        }
                        catch (Exception failure) { levels.Failure = failure; }
                        finally { opened.Set(); finished.Set(); }
                    };
                    if (pool) ThreadPool.QueueUserWorkItem(_ => submit());
                    else new Thread(() => submit()) { IsBackground = true }.Start();
                    Assert.True(opened.Wait(TimeSpan.FromSeconds(30)), "the submitting thread never started");
                    using (Process self = Process.GetCurrentProcess())
                    {
                        while (level != null && !finished.IsSet)
                        {
                            int before = level.Read();
                            self.Refresh();
                            ProcessPriorityClass now = self.PriorityClass;
                            int after = level.Read();
                            levels.Count++;
                            if (!seen.Contains(before)) seen.Add(before);
                            if (now != ProcessPriorityClass.BelowNormal) continue;
                            levels.Lowered++;
                            if (before == EncodesEvidenceVideosSetup.ThreadLevel.Highest
                                && after == EncodesEvidenceVideosSetup.ThreadLevel.Highest) levels.LoweredAtHighest++;
                            if (before == EncodesEvidenceVideosSetup.ThreadLevel.Normal
                                && after == EncodesEvidenceVideosSetup.ThreadLevel.Normal) levels.LoweredAtNormal++;
                        }
                    }
                    Assert.True(finished.Wait(TimeSpan.FromMinutes(5)), "the submitting thread did not finish");
                }
            }
            finally
            {
                try { SetClass(original); }
                finally
                {
                    try { retirement = job.RetireAndRelease(); }
                    finally { if (level != null) level.Dispose(); }
                }
            }
            levels.ThreadSeen = seen.ToArray();
            Assert.Null(levels.Failure);
            Assert.NotNull(levels.Answer);
            Assert.Equal(VideoProcessingStatus.Verified, levels.Answer.Status);
            Assert.Equal(ProcessPriorityClass.Normal, levels.ClassAfter);
            Assert.Equal(VideoRetirementStatus.Retired, retirement);
            Assert.Equal(original, CurrentClass());
            return levels;
        }

        private sealed class Samples
        {
            internal ProcessPriorityClass[] Seen;
            internal int Count;
            internal bool Joined;
        }

        //◆ Duty:
        //◆   Actor:      The case.
        //◆   Do:         Sample the host's class from a separate thread for the whole call, and stop the sampler
        //◆               before reading what it saw.
        private static Samples Sampled(Action call)
        {
            var result = new Samples();
            var seen = new List<ProcessPriorityClass>();
            using (var done = new ManualResetEventSlim(false))
            {
                var sampler = new Thread(() =>
                {
                    using (Process self = Process.GetCurrentProcess())
                    {
                        while (!done.IsSet)
                        {
                            self.Refresh();
                            ProcessPriorityClass now = self.PriorityClass;
                            result.Count++;
                            if (!seen.Contains(now)) seen.Add(now);
                        }
                    }
                });
                sampler.IsBackground = true;
                sampler.Start();
                try { call(); }
                finally
                {
                    done.Set();
                    result.Joined = sampler.Join(TimeSpan.FromSeconds(30));
                }
            }
            result.Seen = seen.ToArray();
            return result;
        }

        private static void AssertOnly(Samples samples, ProcessPriorityClass held)
        {
            Assert.NotNull(samples);
            Assert.True(samples.Joined, "the class sampler did not stop");
            Assert.True(samples.Count > 0, "the class sampler took no sample");
            Assert.Equal(new[] { held }, samples.Seen);
        }

        private static ProcessPriorityClass CurrentClass()
        {
            using (Process self = Process.GetCurrentProcess()) return self.PriorityClass;
        }

        private static void SetClass(ProcessPriorityClass value)
        {
            using (Process self = Process.GetCurrentProcess()) self.PriorityClass = value;
        }
    }
}
