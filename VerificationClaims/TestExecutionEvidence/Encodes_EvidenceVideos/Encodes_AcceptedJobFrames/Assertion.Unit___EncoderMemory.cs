// ◆ Logical byte admission and ownership in the actual Protocol/State over finite scripted producers; no native probe.
using System;
using System.Linq;
using System.Threading;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Xunit;

namespace Mega.Tests.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    public sealed class EncoderMemoryUnitTest
    {
        [Fact]
        public void ReadAdmission_ReservesBeforeForeignCalls_AndRefusesTheNextByteWithoutEffects()
        {
            var calibration = new AttemptParts();
            JobRef job = AttemptParts.Job("exec-a", "read-boundary");
            calibration.Accept(job);
            long admitted = 0;
            calibration.History.OnRead = request =>
            {
                admitted = calibration.Memory.ChargedBytes;
                Assert.True(admitted >= 2 * calibration.History.Limits.MaxRetainedBytesPerScan + 2 * calibration.Read.Limits.MaxStateBytesPerRead);
                return calibration.History.ReadModel(request);
            };
            Assert.Equal(VideoProcessingStatus.Pending, calibration.Attempt.ProcessVideo(calibration.Request(job), CancellationToken.None).Status);
            Assert.True(admitted > 0);
            Assert.Same(calibration.History.Limits, calibration.Memory.HistoryLimits);
            Assert.Same(calibration.Read.Limits, calibration.Memory.InventoryLimits);

            // [Constraint] current 32-byte empty carrier overlaps the new backing array
            long entryCapacity = admitted + 32;
            var refused = Parts(entryCapacity - 1);
            refused.Accept(job);
            Assert.Equal(VideoProcessingStatus.Unavailable, refused.Attempt.ProcessVideo(refused.Request(job), CancellationToken.None).Status);
            Assert.Equal(0, refused.History.Reads);
            Assert.Equal(0, refused.Read.Reads);
            Assert.Empty(refused.Jobs.Requests());
            Assert.Empty(refused.Admission.Acquired());
            Assert.Equal(0, refused.Encoder.Count("Begin"));
            Assert.Equal(0, refused.Memory.RetainedJobs);

            // [Constraint] The empty backing-array carrier (32 bytes) overlaps the newly allocated array in this
            //   logical convention. This exactly permitted entry reaches its real read, then declines the larger
            //   encode BEFORE Processing.
            var entryOnly = Parts(entryCapacity);
            entryOnly.Accept(job);
            Assert.Equal(VideoProcessingStatus.Unavailable, entryOnly.Attempt.ProcessVideo(entryOnly.Request(job), CancellationToken.None).Status);
            Assert.Equal(1, entryOnly.History.Reads);
            Assert.Equal(1, entryOnly.Read.Reads);
            Assert.Empty(entryOnly.Jobs.Requests());
            Assert.Equal(0, entryOnly.Encoder.Count("Begin"));
            Assert.True(entryOnly.Memory.ChargedBytes <= entryCapacity);
        }

        [Fact]
        public void OwedRetryHeadroom_RefusesNewProcessing_ThenSettlesOldAndCompletesTheNewJob()
        {
            JobRef a = AttemptParts.Job("exec-a", "accepted-a");
            JobRef b = AttemptParts.Job("exec-a", "healthy-new-b");
            var calibration = new AttemptParts();
            OweCompletion(calibration, a);
            long pairedPeak = 0;
            calibration.Jobs.OnRecord = p =>
            {
                if (p.Job.JobId == b.JobId && p.Kind == ProgressKind.Processing) pairedPeak = calibration.Memory.ChargedBytes;
            };
            calibration.Accept(b);
            Assert.Equal(VideoProcessingStatus.Completed, calibration.Attempt.ProcessVideo(calibration.Request(b), CancellationToken.None).Status);
            // [Constraint] A is still owed while healthy B completes
            Assert.Equal(1, calibration.Memory.RetainedJobs);
            Assert.Equal(VideoProcessingStatus.Completed, calibration.Attempt.ProcessVideo(calibration.Request(a), CancellationToken.None).Status);
            Assert.True(pairedPeak > 0);

            var limited = Parts(pairedPeak - 1);
            OweCompletion(limited, a);
            VideoCandidate first = limited.Jobs.Requests().First(p => p.Kind == ProgressKind.Completed).Candidate;
            limited.Accept(b);
            Assert.Equal(VideoProcessingStatus.Unavailable, limited.Attempt.ProcessVideo(limited.Request(b), CancellationToken.None).Status);
            Assert.DoesNotContain(limited.Jobs.Requests(), p => p.Job.JobId == b.JobId);
            Assert.Equal(1, limited.Encoder.Count("Begin"));
            Assert.True(limited.Memory.ChargedBytes <= pairedPeak - 1);
            Assert.Equal(VideoProcessingStatus.Completed, limited.Attempt.ProcessVideo(limited.Request(a), CancellationToken.None).Status);
            Assert.Same(first.Binding, limited.Jobs.Requests().Last().Candidate.Binding);
            // [Constraint] settlement used its reserved headroom, no replay
            Assert.Equal(1, limited.Encoder.Count("Begin"));
            Assert.Equal(VideoProcessingStatus.Completed, limited.Attempt.ProcessVideo(limited.Request(b), CancellationToken.None).Status);
            Assert.Equal(2, limited.Encoder.Count("Begin"));
            Assert.Equal(0, limited.Memory.RetainedJobs);
            Assert.True(limited.Memory.ChargedBytes <= pairedPeak - 1);
        }

        [Fact]
        public void CompactShrink_WaitsForTheCallerFinally_AndAnExceptionKeepsTheCandidateRetryable()
        {
            var parts = new AttemptParts();
            JobRef job = AttemptParts.Job("exec-a", "exception-memory");
            parts.Accept(job);
            parts.Attempt.ProcessVideo(parts.Request(job), CancellationToken.None);
            long during = 0;
            VideoCandidate first = null;
            var primary = new InvalidOperationException("deliberate progress observer failure");
            parts.Jobs.OnRecord = p =>
            {
                if (p.Kind != ProgressKind.Completed) return;
                during = parts.Memory.ChargedBytes;
                first = p.Candidate;
                Assert.Equal(VideoProcessingStatus.Busy, parts.Attempt.ProcessVideo(parts.Request(job), CancellationToken.None).Status);
                throw primary;
            };
            Assert.Same(primary, Assert.Throws<InvalidOperationException>(() => parts.Attempt.ProcessVideo(parts.Request(job), CancellationToken.None)));
            // [Constraint] the logical working charge shrinks only after the outer caller finally
            Assert.True(parts.Memory.ChargedBytes < during);
            Assert.Equal(1, parts.Memory.RetainedJobs);
            parts.Jobs.OnRecord = null;
            Assert.Equal(VideoProcessingStatus.Completed, parts.Attempt.ProcessVideo(parts.Request(job), CancellationToken.None).Status);
            Assert.Same(first.Binding, parts.Jobs.Requests().Last().Candidate.Binding);
            Assert.Equal(1, parts.Encoder.Count("Begin"));
            Assert.Equal(0, parts.Memory.RetainedJobs);
        }

        [Fact]
        public void StateNativeHold_SurvivesCallerEndAndRetirement_UntilTheOwnerSignalsActualRelease()
        {
            // [Constraint] State transition challenge only: the release signal is modeled, not a fake observed native
            //   call/join.
            var parts = new AttemptParts();
            JobRef job = AttemptParts.Job("exec-a", "held-native-state");
            JobSummary summary = parts.Accept(job);
            ExecutionBinding binding = parts.Request(job).Grant.Binding;
            var encode = new EncodeJob(binding, job, summary.Windows, summary.Specification, parts.History.Terms.Capture, parts.Locator(job));
            EncodeJobSlot slot = parts.Memory;
            OwedSettlement ignored;
            Assert.Equal(SlotClaim.Free, slot.Enter(job, binding, out ignored));
            Assert.True(slot.Prepare(job, encode));
            slot.Hold(job, null, encode, null);
            long preparation = slot.PrepareEncoder(encode);
            Assert.True(preparation > 0);
            try
            {
                Assert.True(slot.AdmitSession(preparation));
                // [Constraint] promotion is not release
                slot.EndPreparation(preparation);
                long held = slot.ChargedBytes;
                // [Constraint] a lapsed caller leaves the real hold charged
                slot.EndCall(job);
                Assert.True(slot.NativeMemoryHeld);
                Assert.Equal(held, slot.ChargedBytes);
                slot.Retire();
                Assert.True(slot.NativeMemoryHeld);
                Assert.Equal(held, slot.ChargedBytes);
                Assert.Equal(SlotClaim.Retiring, slot.Enter(AttemptParts.Job("exec-a", "other"), binding, out ignored));
                slot.SessionReleased();
                Assert.False(slot.NativeMemoryHeld);
                // [Constraint] native release does not erase the caller/accepted inputs
                Assert.Equal(1, slot.RetainedJobs);
                Assert.Equal(held, slot.ChargedBytes);
            }
            finally
            {
                slot.EndPreparation(preparation);
                slot.SessionReleased();
                slot.Release(job);
                slot.EndCall(job);
            }
            Assert.Equal(0, slot.RetainedJobs);
            Assert.False(slot.NativeMemoryHeld);
        }

        [Fact]
        public void InvalidMemoryOrUnmatchedProducerConfiguration_IsRejectedAtConstruction()
        {
            // [Constraint] Data is inert; the actual owner validates it
            var inert = new EncoderMemoryProfile(0, 0);
            Assert.Equal(0, inert.MaxChargedBytesTotal);
            Assert.Throws<ArgumentException>(() => new EncodeJobSlot(inert, EncoderMemorySetup.History(), EncoderMemorySetup.Inventory(), AttemptParts.ScratchRoot));
            var history = EncoderMemorySetup.History();
            var tooSmallRow = new SourceReadAdmissionLimits(8, 256 * 1024, 2 * 1024 * 1024, history.MaxRetainedBytesPerScan - 1, TimeSpan.FromMinutes(5));
            Assert.Throws<ArgumentException>(() => new EncodeJobSlot(EncoderMemorySetup.Profile(), history, tooSmallRow, AttemptParts.ScratchRoot));
        }

        private static AttemptParts Parts(long maximum)
        {
            return new AttemptParts(new ManualClock(), null, AttemptParts.ScratchRoot, null,
                new EncoderMemoryProfile(maximum, EncoderMemorySetup.Profile().NativeReserveBytesPerSession),
                EncoderMemorySetup.History(), EncoderMemorySetup.Inventory());
        }
        private static void OweCompletion(AttemptParts parts, JobRef job)
        {
            parts.Accept(job);
            Assert.Equal(VideoProcessingStatus.Pending, parts.Attempt.ProcessVideo(parts.Request(job), CancellationToken.None).Status);
            parts.Jobs.Answers.Enqueue(ScriptedVideoJobs.Answer(AcceptStatus.Accepted, CandidateRejection.None));
            parts.Jobs.Answers.Enqueue(ScriptedVideoJobs.Answer(AcceptStatus.Uncertain, CandidateRejection.None));
            parts.Jobs.Answers.Enqueue(ScriptedVideoJobs.Answer(AcceptStatus.Uncertain, CandidateRejection.None));
            Assert.Equal(VideoProcessingStatus.Uncertain, parts.Attempt.ProcessVideo(parts.Request(job), CancellationToken.None).Status);
        }
    }
}
