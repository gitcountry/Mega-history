// ◆ The unit's execution-qualified slot extension across EncodingAttempt, its EncodeJobSlot and the encoder: a
//   same-job retry resumes, another execution's same job id waits, and starts only after the actual release.
using System.Linq;
using System.Threading;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Xunit;

namespace Mega.Tests.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    // [Constraint] Owed: materialized accepted footage does not waive an independent Required capture gap (an
    //   inventory completeness fact this unit neither records nor reads).
    public sealed class Encodes_AcceptedJobFramesUnitTest
    {
        // [Constraint] A/job1's slice answers Unfinished: that call answers Expired and the slot keeps A with its
        //   exclusion. B/job1 (another execution, the same local job id) is Busy (EncoderBusy) without being read or
        //   committed. A's retry resumes the same session (no second opening or Begin) and completes; A's late
        //   completion is A's alone: B then starts its own attempt with its own job, locator and opening.
        [Fact]
        public void SameJobRetryResumes_AnotherExecutionsSameJobIdWaits_AndStartsOnlyAfterTheActualRelease()
        {
            var parts = new AttemptParts();
            JobRef a = AttemptParts.Job("exec-a", "job1");
            JobRef b = AttemptParts.Job("exec-b", "job1");
            parts.Accept(a);
            parts.Accept(b);
            CancellationToken none = CancellationToken.None;
            Assert.Equal(PendingReason.NotStarted, parts.Attempt.ProcessVideo(parts.Request(a), none).Pending);
            parts.Encoder.SliceAnswers.Enqueue(EncodeStatus.Unfinished);
            Assert.Equal(VideoProcessingStatus.Expired, parts.Attempt.ProcessVideo(parts.Request(a), none).Status);
            int releasedWhileActing = parts.Admission.Released().Length;
            int readsWhileActing = parts.Read.Reads;

            VideoProcessingAnswer waiting = parts.Attempt.ProcessVideo(parts.Request(b), none);
            Assert.Equal(VideoProcessingStatus.Busy, waiting.Status);
            Assert.Equal(PendingReason.EncoderBusy, waiting.Pending);
            Assert.Equal(readsWhileActing, parts.Read.Reads);
            Assert.DoesNotContain(parts.Jobs.Requests(), p => p.Job == b);
            Assert.Equal(1, releasedWhileActing);

            VideoProcessingAnswer resumed = parts.Attempt.ProcessVideo(parts.Request(a), none);
            Assert.Equal(VideoProcessingStatus.Completed, resumed.Status);
            Assert.Equal(1, parts.Encoder.Count("Begin"));
            Assert.Single(parts.Jobs.Requests(), p => p.Kind == ProgressKind.Processing);
            Assert.Equal(2, parts.Admission.Released().Length);

            VideoProcessingAnswer started = parts.Attempt.ProcessVideo(parts.Request(b), none);
            Assert.Equal(VideoProcessingStatus.Completed, started.Status);
            EncodeJob[] begun = parts.Encoder.Begun();
            Assert.Same(b, begun[1].Job);
            Assert.NotEqual(begun[0].ScratchLocator, begun[1].ScratchLocator);
            ProgressRequest[] forB = parts.Jobs.Requests().Where(p => p.Job == b).ToArray();
            Assert.Equal(new[] { ProgressKind.Processing, ProgressKind.Completed }, forB.Select(p => p.Kind).ToArray());
            Assert.Equal(parts.Locator(b), forB[0].ScratchLocator);
            Assert.NotEqual(parts.Jobs.Requests().First().Opening.AttemptId, forB[0].Opening.AttemptId);
        }
    }
}
