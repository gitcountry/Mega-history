// ◆ EncodingAttempt's startup outcome attribution through held work, clean deferral and escaped progress recording.
using System;
using System.Linq;
using System.Threading;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Xunit;

namespace Mega.Tests.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    public sealed class OpeningOutcomeCustodyUnitTest
    {
        private static readonly CancellationToken None = CancellationToken.None;

        // [Constraint] Diagnostic pairs do not carry MediaFoundationEncoder's actual initial phase/clean-ending proof.
        //   The caller obeys the private status; these synthetic neighbors are not executed native resource failures.
        [Fact]
        public void StartupFailed_DiagnosticPairsRemainPending_WithoutProtocolPlatformPolicy_ThenWorkProgresses()
        {
            foreach (int neighbor in new[] { 0, 1, 2, 3 })
            {
                var parts = new AttemptParts();
                JobRef job = AttemptParts.Job("exec-a", "startup-neighbor");
                parts.Accept(job);
                parts.Attempt.ProcessVideo(parts.Request(job), None);
                string call = neighbor == 0 ? null : neighbor == 3 ? "BeginWriting" : "SetInputMediaType";
                int? code = neighbor == 0 ? (int?)null : neighbor == 2 ? unchecked((int)0x8007000e) : unchecked((int)0xc00d36b4);
                var fact = new EncodeOutcome(EncodeStatus.StartupFailed, parts.Locator(job), "scripted startup", call, code);
                parts.Encoder.BeginOutcomes.Enqueue(fact);
                VideoProcessingAnswer pending = parts.Attempt.ProcessVideo(parts.Request(job), None);
                Assert.Equal(VideoProcessingStatus.Pending, pending.Status);
                Assert.Equal(PendingReason.StartupFailed, pending.Pending);
                Assert.Same(fact, Assert.Single(parts.Encoder.ReturnedBegins()));
                Assert.DoesNotContain(parts.Jobs.Requests(), value => value.Kind == ProgressKind.Irrecoverable);
                Assert.Equal(VideoProcessingStatus.Completed, parts.Attempt.ProcessVideo(parts.Request(job), None).Status);
                Assert.Equal(2, parts.Encoder.Count("Begin"));
                Assert.Null(parts.Encoder.ReturnedBegins().Last().NativeCall);
                Assert.Null(parts.Encoder.ReturnedBegins().Last().NativeHResult);
            }
        }

        // [Constraint] Scripted port results establish caller attribution, not real native late-Open behavior.
        //   Unfinished retains the original encode/opening. A delivered clean startup failure permits fresh work;
        //   neither that later work nor another job inherits its native observation.
        [Fact]
        public void UnfinishedOpening_RetainsItsJobAndOpening_ThenCleanFailureAllowsFreshAndOtherJobProgress()
        {
            var parts = new AttemptParts();
            JobRef job = AttemptParts.Job("exec-a", "job-1");
            parts.Accept(job);
            parts.Attempt.ProcessVideo(parts.Request(job), None);
            parts.Encoder.BeginOutcomes.Enqueue(new EncodeOutcome(EncodeStatus.Unfinished, parts.Locator(job), null, null, null));
            var failed = new EncodeOutcome(EncodeStatus.StartupFailed, parts.Locator(job), "scripted native observation", "SetInputMediaType", unchecked((int)0x80004005));
            parts.Encoder.BeginOutcomes.Enqueue(failed);
            Assert.Equal(VideoProcessingStatus.Expired, parts.Attempt.ProcessVideo(parts.Request(job), None).Status);
            ProgressRequest original = Assert.Single(parts.Jobs.Requests());
            JobRef foreign = AttemptParts.Job("exec-a", "job-2");
            Assert.Equal(VideoProcessingStatus.Busy, parts.Attempt.ProcessVideo(parts.Request(foreign), None).Status);
            Assert.Single(parts.Encoder.Begun());

            VideoProcessingAnswer deferred = parts.Attempt.ProcessVideo(parts.Request(job), None);
            Assert.Equal(VideoProcessingStatus.Pending, deferred.Status);
            Assert.Equal(PendingReason.StartupFailed, deferred.Pending);
            Assert.Same(original.Opening, parts.Jobs.Requests().Last().Opening);
            Assert.Same(parts.Encoder.Begun()[0], parts.Encoder.Begun()[1]);
            Assert.Same(failed, parts.Encoder.ReturnedBegins()[1]);
            Assert.Equal(VideoProcessingStatus.Completed, parts.Attempt.ProcessVideo(parts.Request(job), None).Status);
            ProgressRequest[] openings = parts.Jobs.Requests().Where(value => value.Kind == ProgressKind.Processing).ToArray();
            Assert.Equal(2, openings.Length);
            Assert.NotEqual(openings[0].Opening.AttemptId, openings[1].Opening.AttemptId);
            Assert.NotSame(parts.Encoder.Begun()[1], parts.Encoder.Begun()[2]);
            Assert.Null(parts.Encoder.ReturnedBegins()[2].NativeCall);
            Assert.Null(parts.Encoder.ReturnedBegins()[2].NativeHResult);

            parts.Accept(foreign);
            Assert.Equal(VideoProcessingStatus.Completed, parts.Attempt.ProcessVideo(parts.Request(foreign), None).Status);
            Assert.Same(foreign, parts.Encoder.Begun().Last().Job);
            Assert.Null(parts.Encoder.ReturnedBegins().Last().NativeCall);
        }

        // [Constraint] A thrown Pending commit never reaches Done: the original protocol opening stays held.
        //   Its next Begin is fresh native work under that SAME opening, without copying the consumed native fact.
        [Fact]
        public void StartupDeferralRecordingThrows_ResumeKeepsProtocolOpeningButSubmitsFreshNativeWork()
        {
            var parts = new AttemptParts();
            JobRef job = AttemptParts.Job("exec-a", "job-1");
            parts.Accept(job);
            parts.Attempt.ProcessVideo(parts.Request(job), None);
            var primary = new EncodeOutcome(EncodeStatus.StartupFailed, parts.Locator(job), "scripted native observation", "BeginWriting", unchecked((int)0x80004005));
            parts.Encoder.BeginOutcomes.Enqueue(primary);
            var escaped = new InvalidOperationException("pending record escaped");
            parts.Jobs.OnRecord = value =>
            {
                if (value.Kind != ProgressKind.Pending) return;
                parts.Jobs.OnRecord = null;
                throw escaped;
            };
            Assert.Same(escaped, Record.Exception(() => parts.Attempt.ProcessVideo(parts.Request(job), None)));
            ProgressRequest opening = Assert.Single(parts.Jobs.Requests(), value => value.Kind == ProgressKind.Processing);
            ProgressRequest pending = Assert.Single(parts.Jobs.Requests(), value => value.Kind == ProgressKind.Pending);
            Assert.Same(opening.Opening, pending.Opening);
            Assert.Same(primary, Assert.Single(parts.Encoder.ReturnedBegins()));

            Assert.Equal(VideoProcessingStatus.Completed, parts.Attempt.ProcessVideo(parts.Request(job), None).Status);
            Assert.Single(parts.Jobs.Requests(), value => value.Kind == ProgressKind.Processing);
            Assert.Equal(2, parts.Encoder.Count("Begin"));
            Assert.Same(parts.Encoder.Begun()[0], parts.Encoder.Begun()[1]);
            Assert.Null(parts.Encoder.ReturnedBegins()[1].NativeCall);
            Assert.Null(parts.Encoder.ReturnedBegins()[1].NativeHResult);
            Assert.Equal(2, parts.Admission.Acquired().Length);
            Assert.Equal(2, parts.Admission.Released().Length);
        }
    }
}
