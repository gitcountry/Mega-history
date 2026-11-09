//◆ Verifies encoding, existing outputs and native retirement through public offers.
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
        //◆ Real public construction over this box's own public factory, proving what UnitFactory's own
        //◆  comment promises: one attempt owner serves both offers, so Retirement always retires the exact
        //◆  native owner Processing would act on (no internal encoder substitute).
        //◇ Construction alone never reaches the owed native Mechanism and never calls the two received
        //◇  ports; Compose's own fail-loud stand-ins for them make that a case-killing fact instead of an
        //◇  assumption, without composing two neighbor boxes just to prove this box's own same-owner wiring.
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

        //◆ Real assembled box returns the candidate binding; source bytes remain and no published Completed is implied.
        //◆ The whole course is actual: the public Create, real admission over a real exclusion folder, the
        //◆  real native encoder over two real JPEG files, and an actual owner retirement afterwards. The
        //◆  candidate's returned binding is checked against this case's own independent read of the produced
        //◆  file, and against the exact job and source tuple the request named.
        //◇ Claims nothing about OS capacity, framing qualification or job issuance: those ports carry this
        //◇  case's own declared controlled answers. Decoded pixels and sample counts stay the native unit's.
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
                //◆ The owner is retired and its files released whatever the assertions above did.
                retirement = job.RetireAndRelease();
            }

            AssertVerifiedCandidate(answer, job.Request.Specification.MaxVideoBytes,
                producedLength, producedDigest);
            Assert.Equal(job.Request.ScratchLocator, answer.VerifiedOutput.Locator);
            Assert.StartsWith(job.ScratchRoot, answer.VerifiedOutput.Locator, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(job.SourceRoot, answer.VerifiedOutput.Locator, StringComparison.OrdinalIgnoreCase);
            //◇ The accepted source frames are still there: a verified candidate deletes no input.
            Assert.True(framesRemain);
            //◆ Only an actual join retires, and only then are this scenario's own files releasable.
            Assert.Equal(VideoRetirementStatus.Retired, retirement);
            Assert.True(job.TemporaryFilesRemoved);
        }

        //◆ Use public observation inputs and actual box behavior, with no private admission/slot calls.
        //◆ The first reading is declared Unavailable, so the real admission unit defers with Unknown
        //◆  before any native call; a second, independent call on the same offer then observes a healthy
        //◆  declared reading and runs the real course to Verified.
        //◇ Both calls use the public ProcessVideo operation only; the deferral holds no session or
        //◇  exclusion, so the second call is a fresh admission, not a resumption.
        //◇ The produced candidate is read here, before the retirement: an actual retirement releases this
        //◇  scenario's own tree, so a later read would find no file at all rather than a wrong one.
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
                //◇ A deferral that started nothing leaves no scratch output of its own behind.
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

        //◆ Known free-disk admission and final output bound both use the same frozen MaxVideoBytes.
        //◆ A tiny frozen MaxVideoBytes admits on disk (free space trivially exceeds it) but the real
        //◆  produced output exceeds it after decode, so the candidate is refused Irrecoverable; its own
        //◆  scratch is removed, never an accepted source frame.
        //◇ The cleanup oracle is the established outcome AND the file: Removed is asserted by name and the
        //◇  scratch is observed actually absent, because NotNull alone also admits Remaining - a real
        //◇  failed-cleanup regression that leaves the attempt owed with its output still on disk.
        //◇ Every disk observation is taken before the retirement, which releases this scenario's tree.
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
            //◇ The attempt's own scratch output is established removed, and actually gone from disk.
            Assert.Equal(CleanupOutcome.Removed, answer.Scratch);
            Assert.True(scratchAbsent, "the refused attempt's own scratch output is still on disk");
            //◇ Neither accepted source frame is touched: an oversize refusal deletes no input.
            Assert.True(firstFrameRemains, "the first accepted source frame was deleted");
            Assert.True(secondFrameRemains, "the second accepted source frame was deleted");
            Assert.Equal(VideoRetirementStatus.Retired, retirement);
            Assert.True(job.TemporaryFilesRemoved);
        }

        //◆ Distinct execution/activation and actual attempt inputs cannot borrow or replace held native custody.
        //◆ A real course is paused between slices by a declared CPU reading at the frozen pause threshold,
        //◆  which keeps the native session and the exclusion held; a distinct job's request on the same offer
        //◆  is then refused Busy rather than admitted or run as its own work.
        //◇ Pending plus Cpu is NOT by itself a custody witness: the same pair is answered for a first
        //◇  admission deferred on CPU, which starts nothing at all. What carries this case is the conjunction
        //◇  of two positives - this attempt's own scratch output exists, so a real Begin opened a real native
        //◇  session on its own file, and the foreign request is refused Busy, which is reachable only while
        //◇  the slot is still held. A nothing-started deferral frees the slot, and the foreign request would
        //◇  then be admitted and run its own course instead.
        //◇ Timing premise, not a structure: the slice cadence is one 100 ns tick, and the real encoder's own
        //◇  guard is re-read before each frame, so the slice returns with zero or one of the two frames
        //◇  written depending on which tick the two adjacent clock reads land in. Either way the course is
        //◇  not complete - two real compose, convert and write-sample cycles cannot finish inside 100 ns -
        //◇  so the between-slice admission re-check always runs. The bound is physical work, not a guarantee.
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
                //◇ The positive phase witness: the real native session's own output file, observed while
                //◇  the attempt is still held, before any foreign request is offered.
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
            //◇ The foreign request was refused, not served: it produced no candidate of its own.
            Assert.Null(foreignAnswer.Scratch);

            //◇ A full owner Retire tears down the held owner without needing the paused job to finish.
            Assert.Equal(VideoRetirementStatus.Retired, retirement);
            Assert.True(job.TemporaryFilesRemoved);
        }

        //◆ Use the public existing-output route after a simulated no-replace move, not a private native call.
        //◆ The already-verified scratch is copied to its execution-relative published location, then the
        //◆  original scratch AND both raw source frames are deleted before VerifyExisting runs, proving the
        //◆  existing-output route needs neither: it reads only the named published file.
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

        //◆ Corrupt bytes never verify; an escaping path is refused before reading; restored bytes verify.
        //◇ Truncation may yield Irrecoverable, Pending or Uncertain under the native contract;
        //◇ qualification establishes media validity, not forensic origin.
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

                //◆ No foreign file is written: with this request's own binding otherwise valid, Contained
                //◆  refuses the `..` segment on the path string alone before any native call, so this leg
                //◆  needs nothing on disk to reach it.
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

            //◇ An escaping relative path is refused by shape, with no candidate and no decode attempted.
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

        //◆ The public retirement observation cannot green a timed-out but still-active native owner.
        //◆ The hold is an actual one. A neutral OS oplock on this scenario's own raw JPEG stalls the real
        //◆  encoder's own worker thread inside its real frame open, and the oplock's own break notification
        //◆  is the positive proof that the native read actually arrived and is being held - observed BEFORE
        //◆  the concurrent retirement is asked for, never inferred from an answer object afterwards.
        //◆ With that native step genuinely in flight, a retirement on its own bounded budget cannot join the
        //◆  owner: it waits for the acting step, lapses, and answers a NOT-Retired verdict naming the exact
        //◆  attempt the native owner itself reports as acting, having released no exclusion, cleared no slot
        //◆  and removed no file. Releasing the oplock lets the stalled step finish; the course itself is then
        //◆  refused, because a requested retirement admits no further native step, and the attempt keeps its
        //◆  custody rather than certifying anything. Only the following retirement, with the owner actually
        //◆  idle, joins its thread for real and releases this scenario's files.
        //◇ The verdict asserted while the work is held is Expired, not Owed, and that is the contract, not a
        //◇  weakening: the native owner does report Owed with its acting attempt, but every path that
        //◇  establishes a non-Retired native answer is reached only once this caller's own cut has ended, and
        //◇  the unit then classifies its own lapsed budget first. Owed as a returned status is reachable only
        //◇  while an admitted call waits in a managed port with nothing native acting.
        //◇ Timing premise, stated: the hold itself is deterministic (the OS blocks the open until Close),
        //◇  and the retirement budget is a real 2 s wall-clock bound chosen to lapse while the open is held.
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
                        //◆ The positive native witness: the real encoder's own worker has opened this frame
                        //◆  and Windows is holding that open inside CreateFile until this oplock closes.
                        nativeReadHeld = hold.WaitBreak(TimeSpan.FromSeconds(30));
                        if (nativeReadHeld)
                            duringHold = job.Offer.Retirement.Retire(
                                new MonotonicCut(TimeProvider.System.GetTimestamp(), TimeSpan.FromSeconds(2)),
                                CancellationToken.None);
                        //◇ Nothing of this attempt was cleaned up by a retirement that could not join.
                        scratchKept = File.Exists(job.Request.ScratchLocator);
                        framesKept = File.Exists(job.FirstFramePath) && File.Exists(job.SecondFramePath);
                    }
                    finally
                    {
                        //◆ The held native read is released whatever the observations above did.
                        hold.Close();
                    }
                }
                joined = worker.Join(TimeSpan.FromSeconds(60));
            }
            finally
            {
                //◆ Only an actually idle owner can be joined, and only a real join releases these files.
                finalRetirement = job.RetireAndRelease();
            }

            Assert.True(nativeReadHeld, "the real encoder never reached its own frame read under the oplock");
            Assert.True(joined, "the held call did not return after the oplock was released");
            Assert.Null(heldFailure);

            //◆ A retirement asked for while native work was actually held retired nothing.
            Assert.NotNull(duringHold);
            Assert.NotEqual(VideoRetirementStatus.Retired, duringHold.Status);
            Assert.Equal(VideoRetirementStatus.Expired, duringHold.Status);
            //◇ The exact attempt stays owed, named by the acting job the native owner itself reported.
            Assert.NotNull(duringHold.Binding);
            Assert.Equal(job.Request.Binding.ExecutionId, duringHold.Binding.ExecutionId);
            Assert.Equal(job.Request.Binding.ActivationId, duringHold.Binding.ActivationId);
            Assert.Equal(job.Request.Job.JobId, duringHold.JobId);
            Assert.Equal(job.Request.AttemptId, duringHold.AttemptId);
            Assert.True(scratchKept, "the unjoined retirement removed this attempt's own output");
            Assert.True(framesKept, "the unjoined retirement removed an accepted source frame");

            //◇ Nothing was certified across a requested retirement: custody is kept, not converted.
            Assert.NotNull(heldAnswer);
            Assert.NotEqual(VideoProcessingStatus.Verified, heldAnswer.Status);
            Assert.Equal(VideoProcessingStatus.Busy, heldAnswer.Status);
            Assert.Equal(VideoPendingReason.EncoderBusy, heldAnswer.Pending);
            Assert.Null(heldAnswer.VerifiedOutput);

            //◆ Actual physical completion: the owner's own thread is joined and its files are released.
            Assert.Equal(VideoRetirementStatus.Retired, finalRetirement);
            Assert.True(job.TemporaryFilesRemoved);
        }

        //◆ A real provider refusal of an accepted frame ends that attempt's own native session, through this
        //◆  box's public offer only, and a DIFFERENT job of the same execution then verifies on this same
        //◆  owner. The refused job's own standing is decided nowhere here: it stays Pending, with no
        //◆  candidate, no irrecoverable reason and both of its accepted source frames still on disk.
        //◇ Three positives carry it, not an absence. Removed is answered only for a file that was actually
        //◇  there and is actually gone, so this attempt's own session really opened and wrote its own output
        //◇  (an attempt that opened none would answer AlreadyAbsent); the scratch file is independently
        //◇  observed absent; and the neighbour job reaches Verified, which is reachable only once the native
        //◇  owner's live-session slot is really free, because a held one refuses every other job Busy.
        //◇ The opaque frame is this scenario's own bytes, bound to exactly themselves, so the production
        //◇  read's bound length, digest and framing checks all pass and the refusal is the actual image
        //◇  decode. Which provider fault a real capture would produce is established nowhere here.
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
            //◇ The VALUE a caller releases its own attempt slot on, observed here over the real provider: this
            //◇ case is the only one that produces it from a real GDI+ refusal rather than from a substitute.
            Assert.Equal(VideoPendingReason.AttemptEnded, ended.Pending);
            Assert.Null(ended.VerifiedOutput);
            Assert.Null(ended.IrrecoverableReason);
            //◇ This attempt's own session really wrote its own file, and that file is really gone.
            Assert.Equal(CleanupOutcome.Removed, ended.Scratch);
            Assert.True(scratchAbsent, "the ended attempt's own scratch output is still on disk");
            //◇ Neither accepted source frame is touched: ending a session deletes no input.
            Assert.True(firstFrameRemains, "the refused frame was deleted");
            Assert.True(secondFrameRemains, "the second accepted source frame was deleted");

            //◆ The slot is actually free: a different job of the same execution runs its own whole course to
            //◆  a verified candidate here, instead of meeting a session the first attempt never ended.
            AssertVerifiedCandidate(neighbour, job.Request.Specification.MaxVideoBytes, producedLength,
                producedDigest);
            Assert.Equal(VideoRetirementStatus.Retired, retirement);
            Assert.True(job.TemporaryFilesRemoved);
        }

        //◆ This case's own independent read of a produced candidate. It must run while the scenario's files
        //◆  are still live: an actual retirement releases the whole tree, so a read afterwards finds nothing.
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

        //◆ Shared oracle for a candidate this suite expects Verified: the returned binding is checked
        //◆  against this case's own independent read of the produced file, never the production's own values.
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
