// ◆ Terminal settlement keeps compact facts; re-decode keeps the original input; failed bookkeeping retries exactly.
using System;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Xunit;

namespace Mega.Tests.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    public sealed class CompactSettlementUnitTest
    {
        [Fact]
        public void TerminalPhases_DoNotRetainTheEncodeJobGraph()
        {
            EncodeJob encode = Input();
            Assert.NotEmpty(encode.Windows[0].Frames);
            Assert.NotEmpty(encode.Windows[0].Missing);
            foreach (SettlementPhase phase in new[] { SettlementPhase.Complete, SettlementPhase.Fail })
            {
                var owed = new OwedSettlement(encode, phase, new ContentBinding(11, new string('b', 64)), phase == SettlementPhase.Fail ? "reason" : null, null);
                Assert.Null(owed.Encode);
            }
        }

        [Fact]
        public void ReDecodePhases_RetainTheExactOriginalInputAndFirstCandidate()
        {
            EncodeJob encode = Input();
            var candidate = new ContentBinding(11, new string('b', 64));
            foreach (SettlementPhase phase in new[] { SettlementPhase.Decode, SettlementPhase.Unverified })
            {
                var owed = new OwedSettlement(encode, phase, candidate, null, null);
                Assert.Same(encode, owed.Encode);
                Assert.Same(candidate, owed.Binding);
                Assert.Same(encode.Windows[0].Frames[0].Occurrence, owed.Encode.Windows[0].Frames[0].Occurrence);
            }
        }

        [Fact]
        public void MalformedCompletion_MissingThenLaterClock_KeepsFailureIdentityWhileAnotherJobCompletes()
        {
            var clock = new ManualClock();
            var parts = new AttemptParts(clock, null, AttemptParts.ScratchRoot);
            JobRef job = AttemptParts.Job("exec-a", "compact-failure");
            JobRef other = AttemptParts.Job("exec-a", "healthy-other");
            parts.Accept(job);
            parts.Attempt.ProcessVideo(parts.Request(job), CancellationToken.None);
            VideoCandidate candidate = null;
            VideoProcessingAnswer sameJobDuring = null;
            parts.Jobs.OnRecord = p =>
            {
                if (p.Job.JobId != job.JobId) return;
                if (p.Kind == ProgressKind.Completed && candidate == null)
                {
                    candidate = p.Candidate;
                    parts.Machine.ClockAbsent = true;
                }
                if (p.Kind == ProgressKind.Irrecoverable)
                    sameJobDuring = parts.Attempt.ProcessVideo(parts.Request(job), CancellationToken.None);
            };
            parts.Jobs.Answers.Enqueue(ScriptedVideoJobs.Answer(AcceptStatus.Accepted, CandidateRejection.None));
            parts.Jobs.Answers.Enqueue(ScriptedVideoJobs.Answer(AcceptStatus.Refused, CandidateRejection.Malformed));
            Assert.Equal(VideoProcessingStatus.Unavailable, parts.Attempt.ProcessVideo(parts.Request(job), CancellationToken.None).Status);
            Assert.NotNull(candidate);
            Assert.Equal(parts.Locator(job), candidate.ScratchLocator);
            Assert.DoesNotContain(parts.Jobs.Requests(), p => p.Kind == ProgressKind.Irrecoverable);

            parts.Machine.ClockAbsent = false;
            parts.Accept(other);
            Assert.Equal(VideoProcessingStatus.Completed, parts.Attempt.ProcessVideo(parts.Request(other), CancellationToken.None).Status);
            parts.Jobs.Answers.Enqueue(ScriptedVideoJobs.Answer(AcceptStatus.Uncertain, CandidateRejection.None));
            parts.Jobs.Answers.Enqueue(ScriptedVideoJobs.Answer(AcceptStatus.Uncertain, CandidateRejection.None));
            Assert.Equal(VideoProcessingStatus.Uncertain, parts.Attempt.ProcessVideo(parts.Request(job), CancellationToken.None).Status);
            ProgressRequest[] failures = parts.Jobs.Requests().Where(p => p.Job.JobId == job.JobId && p.Kind == ProgressKind.Irrecoverable).ToArray();
            Assert.Equal(2, failures.Length);
            Assert.NotNull(failures[0].Failure.Observed);
            Assert.Same(failures[0].Failure, failures[1].Failure);
            Assert.Equal(VideoProcessingStatus.Busy, sameJobDuring.Status);

            clock.Advance(TimeSpan.FromSeconds(5));
            // [Constraint] a frozen failure must not need another clock reading
            parts.Machine.ClockAbsent = true;
            VideoProcessingAnswer settled = parts.Attempt.ProcessVideo(parts.Request(job), CancellationToken.None);
            Assert.Equal(VideoProcessingStatus.Irrecoverable, settled.Status);
            Assert.Equal("the inventory rejected the encoded output as malformed", settled.IrrecoverableReason);
            Assert.Same(failures[0].Failure, parts.Jobs.Requests().Last().Failure);
            Assert.Single(parts.Encoder.Begun().Where(e => e.Job.JobId == job.JobId));
            // [Constraint] A and the healthy B, no A replay
            Assert.Equal(2, parts.Encoder.Count("Begin"));
            Assert.Equal(2, parts.Encoder.Count("DecodeBack"));
        }

        [Fact]
        public void CompactTargetsAndTerminalTransitions_PreserveExactFactsAndSlotCustody()
        {
            EncodeJob encode = Input();
            var candidate = new ContentBinding(11, new string('b', 64));
            var complete = new OwedSettlement(encode, SettlementPhase.Complete, candidate, null, null);
            Assert.Null(complete.Encode);
            Assert.Same(encode.Binding, complete.OriginalBinding);
            Assert.Same(encode.Job, complete.Job);
            Assert.Same(encode.ScratchLocator, complete.ScratchLocator);
            Assert.Same(candidate, complete.Binding);
            var finding = new JobFailure("bounded failure", 0, Point(150));
            var fail = new OwedSettlement(complete, candidate, finding.Reason, finding);
            Assert.Null(fail.Encode);
            Assert.Equal(SettlementPhase.Fail, fail.Phase);
            Assert.Same(complete.OriginalBinding, fail.OriginalBinding);
            Assert.Same(complete.Job, fail.Job);
            Assert.Same(complete.ScratchLocator, fail.ScratchLocator);
            Assert.Same(candidate, fail.Binding);
            Assert.Same(finding, fail.Failure);
            Assert.Equal(finding.Reason, fail.Reason);

            var slot = EncoderMemorySetup.Custody(AttemptParts.ScratchRoot);
            OwedSettlement owned;
            Assert.Equal(SlotClaim.Free, slot.Enter(encode.Job, encode.Binding, out owned));
            Assert.True(slot.Prepare(encode.Job, encode));
            slot.Hold(encode.Job, null, encode, null);
            slot.Hand(encode.Job, fail);
            Assert.Null(slot.HeldEncode(encode.Job));
            Assert.Equal(SlotClaim.InCall, slot.Enter(encode.Job, encode.Binding, out owned));
            slot.Owe(fail);
            slot.EndCall(encode.Job);
            var other = new JobRef("execution", "other-job", "other-trigger", 8);
            Assert.Equal(SlotClaim.Free, slot.Enter(other, encode.Binding, out owned));
            slot.Release(other);
            slot.EndCall(other);
            Assert.Equal(SlotClaim.Settle, slot.Enter(encode.Job, encode.Binding, out owned));
            Assert.Same(fail, owned);
            Assert.Null(owned.Encode);
            slot.Settled(encode.Job);
            slot.EndCall(encode.Job);
            Assert.Equal(SlotClaim.Free, slot.Enter(encode.Job, encode.Binding, out owned));
        }

        private static ObservationTime Point(long tick)
        { return new ObservationTime("clock", true, tick, tick, Disposition.Unavailable, default(DateTimeOffset), default(DateTimeOffset), TimeShape.Point, TimeSpan.FromTicks(1)); }

        private static EncodeJob Input()
        {
            var captured = new ObservationTime("clock", true, 17, 100, Disposition.Unavailable,
                default(DateTimeOffset), default(DateTimeOffset), TimeShape.Point, TimeSpan.FromTicks(1));
            var item = new EvidenceReference("execution", "frame", 2, "generation", 13, new string('a', 64));
            var frame = new JobFrame(item, new SourceOccurrence("occurrence", null, captured, true, new ContentBinding(13, new string('a', 64))));
            var missing = new EvidenceGap("gap", null, EvidenceRequirement.Required, GapKind.CaptureMissing, "window", captured, captured, "kept missing fact");
            var window = new JobWindow("window", Point(0), Point(200), true, ImmutableArray.Create(frame), ImmutableArray.Create(missing));
            return new EncodeJob(new ExecutionBinding(new StorageRoot("C:/test-binding"), "execution", "activation"),
                new JobRef("execution", "job", "trigger", 7), ImmutableArray.Create(window), new VideoSpecification(320, 200, 4, 300000, 50000000, 64, 64000000, 4),
                new CaptureTerms(TimeSpan.FromMilliseconds(250), 640, 400, 55, 196608, TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(90), 404, 8, 1616, 50000000, 0, TimeSpan.FromSeconds(1), 64), "C:/test-scratch/job.mp4");
        }
    }
}
