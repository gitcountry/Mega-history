//◆ Declares owed assembled encoder candidate, existing-output and retirement cases.
//◆ Best-known arts: owner-local contract cases; independent observations; healthy progression.
//◇ Minimal sufficiency: explicit owed cases replace obsolete private arrangements, not their useful guarantees.
using System;
using System.IO;
using System.Security.Cryptography;
using System.Threading;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos;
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
                if (answer != null && answer.VerifiedOutput != null)
                {
                    byte[] produced = File.ReadAllBytes(answer.VerifiedOutput.Locator);
                    producedLength = produced.Length;
                    using (var hash = new SHA256Managed())
                        producedDigest = BitConverter.ToString(hash.ComputeHash(produced))
                            .Replace("-", string.Empty).ToLowerInvariant();
                }
                framesRemain = File.Exists(job.FirstFramePath) && File.Exists(job.SecondFramePath);
            }
            finally
            {
                //◆ The owner is retired and its files released whatever the assertions above did.
                retirement = job.RetireAndRelease();
            }

            Assert.NotNull(answer);
            Assert.Equal(VideoProcessingStatus.Verified, answer.Status);
            Assert.Equal(VideoPendingReason.None, answer.Pending);
            Assert.Null(answer.IrrecoverableReason);
            //◇ Verified certifies the candidate only: nothing was removed, published or completed here.
            Assert.Null(answer.Scratch);
            Assert.NotNull(answer.VerifiedOutput);
            Assert.Equal(job.Request.ScratchLocator, answer.VerifiedOutput.Locator);
            Assert.StartsWith(job.ScratchRoot, answer.VerifiedOutput.Locator, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(job.SourceRoot, answer.VerifiedOutput.Locator, StringComparison.OrdinalIgnoreCase);
            //◇ The returned binding is this case's own independent read of the produced bytes.
            Assert.NotNull(answer.VerifiedOutput.Content);
            Assert.True(producedLength > 0);
            Assert.Equal(producedLength, answer.VerifiedOutput.Content.Length);
            Assert.Equal(producedDigest, answer.VerifiedOutput.Content.Sha256.ToLowerInvariant());
            Assert.True(producedLength <= job.Request.Specification.MaxVideoBytes);
            //◇ The accepted source frames are still there: a verified candidate deletes no input.
            Assert.True(framesRemain);
            //◆ Only an actual join retires, and only then are this scenario's own files releasable.
            Assert.Equal(VideoRetirementStatus.Retired, retirement);
            Assert.True(job.TemporaryFilesRemoved);
        }

        //◆ Use public observation inputs and actual box behavior, with no private admission/slot calls.
        [Fact]
        public void ProcessVideo_UnavailableMachineReadDefersThenIndependentHealthyWorkProgresses()
        { throw new System.NotImplementedException(); }

        //◆ Known free-disk admission and final output bound both use the same frozen MaxVideoBytes.
        [Fact]
        public void ProcessVideo_FrozenOutputByteLimitRefusesOversizeWithoutDeletingInputs()
        { throw new System.NotImplementedException(); }

        //◆ Distinct execution/activation and actual attempt inputs cannot borrow or replace held native custody.
        [Fact]
        public void ProcessVideo_PendingNativeAttemptDoesNotBecomeAnotherExecutionsWork()
        { throw new System.NotImplementedException(); }

        //◆ Use the public existing-output route after a simulated no-replace move, not a private native call.
        [Fact]
        public void VerifyExisting_ExactFinalOutputIsVerifiedWithoutRawFramesOrNewEncode()
        { throw new System.NotImplementedException(); }

        //◆ Observe actual changed input and a healthy exact-file follow-up without cached-digest promotion.
        [Fact]
        public void VerifyExisting_ChangedBytesOrForeignOutputNeverReturnVerified()
        { throw new System.NotImplementedException(); }

        //◆ The public retirement observation cannot green a timed-out but still-active native owner.
        [Fact]
        public void Retire_OwedNativeWorkIsDisclosedUntilActualPhysicalCompletion()
        { throw new System.NotImplementedException(); }

    }
}
