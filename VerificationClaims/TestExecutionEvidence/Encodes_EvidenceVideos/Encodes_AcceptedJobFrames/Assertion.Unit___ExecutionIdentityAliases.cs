// ◆ Execution-ID aliases through EncodingAttempt: healthy progress, original scratch naming, held/owed reuse and
//   exact neighboring identities, over this unit's existing scripted collaborators.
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
    public sealed class EncodingExecutionAliasUnitTest
    {
        private static readonly CancellationToken None = CancellationToken.None;

        // [Constraint] The grant's execution text varies, with its other authority fields unchanged. The unchanged
        //   stored JobRef reaches actual scripted encoding/verified completion, not merely a different non-success.
        [Fact]
        public void GrantExecutionAlias_WithOriginalStoredJob_PrimesAndCompletesWithoutRewritingItsReferences()
        {
            var parts = new AttemptParts();
            JobRef job = AttemptParts.Job("exec-a", "job-1");
            parts.Accept(job);
            WriterGrant grant = AttemptParts.Grant("EXEC-A");

            VideoProcessingAnswer primed = parts.Attempt.ProcessVideo(new ProcessVideoRequest(grant, job, parts.Cut(TimeSpan.FromMinutes(5))), None);
            Assert.Equal(VideoProcessingStatus.Pending, primed.Status);
            Assert.Equal(PendingReason.NotStarted, primed.Pending);
            Assert.Empty(parts.Jobs.Requests());
            VideoProcessingAnswer done = parts.Attempt.ProcessVideo(new ProcessVideoRequest(grant, job, parts.Cut(TimeSpan.FromMinutes(5))), None);
            Assert.Equal(VideoProcessingStatus.Completed, done.Status);
            Assert.Same(parts.Jobs.VerifiedOutput, done.VerifiedOutput);
            Assert.Equal(1, parts.Encoder.Count("Begin"));
            Assert.Equal(1, parts.Encoder.Count("Finalize"));
            Assert.Equal(1, parts.Encoder.Count("DecodeBack"));
            Assert.Same(job, parts.Encoder.Begun().Single().Job);
            Assert.All(parts.Jobs.Requests(), progress => { Assert.Same(grant, progress.Grant); Assert.Same(job, progress.Job); });
            Assert.Equal(parts.Locator(job), parts.Jobs.Requests().Last().Candidate.ScratchLocator);
        }

        // [Constraint] Public job identity permits the execution alias, but the historical scratch digest retains
        //   the original stored spelling. This does not impose a caller spelling or rename any existing locator.
        [Fact]
        public void RequestedJobExecutionAlias_FindsTheStoredSummary_AndUsesItsOriginalSpellingScratch()
        {
            var parts = new AttemptParts();
            JobRef stored = AttemptParts.Job("exec-a", "job-1");
            JobSummary summary = parts.Accept(stored);
            JobRef asked = new JobRef("EXEC-A", stored.JobId, stored.TriggerId, stored.AcceptedRevision);
            WriterGrant grant = AttemptParts.Grant("EXEC-A");
            string originalLocator = parts.Locator(stored);
            string aliasLocator = parts.Locator(asked);
            Assert.NotEqual(originalLocator, aliasLocator);

            VideoProcessingAnswer primed = parts.Attempt.ProcessVideo(new ProcessVideoRequest(grant, asked, parts.Cut(TimeSpan.FromMinutes(5))), None);
            Assert.Equal(VideoProcessingStatus.Pending, primed.Status);
            Assert.Equal(PendingReason.NotStarted, primed.Pending);
            VideoProcessingAnswer done = parts.Attempt.ProcessVideo(new ProcessVideoRequest(grant, asked, parts.Cut(TimeSpan.FromMinutes(5))), None);
            Assert.Equal(VideoProcessingStatus.Completed, done.Status);
            Assert.Same(stored, summary.Job);
            Assert.Same(parts.Jobs.VerifiedOutput, done.VerifiedOutput);
            Assert.Equal(originalLocator, parts.Encoder.Begun().Single().ScratchLocator);
            ProgressRequest processing = Assert.Single(parts.Jobs.Requests(), progress => progress.Kind == ProgressKind.Processing);
            Assert.Equal(originalLocator, processing.ScratchLocator);
            Assert.Equal(originalLocator, parts.Jobs.Requests().Last().Candidate.ScratchLocator);
            Assert.Equal(2, parts.Encoder.Count("RemoveScratch"));
            Assert.All(parts.Encoder.Calls().Where(call => call.StartsWith("RemoveScratch:", StringComparison.Ordinal)),
                call => Assert.Equal("RemoveScratch:" + originalLocator, call));
        }

        // [Constraint] Stored spelling is not necessarily lowercase. The original uppercase digest and cleanup
        //   locator remain stable when a lowercase caller asks for the same logical job.
        [Fact]
        public void UppercaseStoredJob_LowercaseRequestPreservesItsOriginalScratchAndCleanupLocator()
        {
            var parts = new AttemptParts();
            JobRef stored = AttemptParts.Job("EXEC-A", "job-1");
            parts.Accept(stored);
            JobRef asked = new JobRef("exec-a", stored.JobId, stored.TriggerId, stored.AcceptedRevision);
            WriterGrant grant = AttemptParts.Grant("exec-a");
            string originalLocator = parts.Locator(stored);
            Assert.NotEqual(originalLocator, parts.Locator(asked));

            Assert.Equal(VideoProcessingStatus.Pending, parts.Attempt.ProcessVideo(new ProcessVideoRequest(grant, asked, parts.Cut(TimeSpan.FromMinutes(5))), None).Status);
            VideoProcessingAnswer done = parts.Attempt.ProcessVideo(new ProcessVideoRequest(grant, asked, parts.Cut(TimeSpan.FromMinutes(5))), None);
            Assert.Equal(VideoProcessingStatus.Completed, done.Status);
            Assert.Equal(originalLocator, parts.Encoder.Begun().Single().ScratchLocator);
            Assert.Equal(originalLocator, parts.Jobs.Requests().Last().Candidate.ScratchLocator);
            Assert.Equal(2, parts.Encoder.Count("RemoveScratch"));
            Assert.All(parts.Encoder.Calls().Where(call => call.StartsWith("RemoveScratch:", StringComparison.Ordinal)),
                call => Assert.Equal("RemoveScratch:" + originalLocator, call));
        }

        // [Constraint] A terminal alias follows the actual recorded duty locator, which need not be the current
        //   derived name. A neighboring job's duty is untouched and no new encoding or progress commit occurs.
        [Fact]
        public void TerminalExecutionAlias_UsesTheRecordedDutyLocator_AndLeavesOtherJobDutiesAlone()
        {
            var parts = new AttemptParts();
            JobRef stored = AttemptParts.Job("EXEC-A", "job-1");
            JobRef asked = AttemptParts.Job("exec-a", "job-1");
            var verified = new EvidenceReference("EXEC-A", "out", 5, "g1", 10, new string('c', 64));
            parts.Accept(stored, JobDisposition.Completed, PendingReason.None, verified);
            string recorded = AttemptParts.ScratchRoot + "\\historical-owner-issued.mp4";
            Assert.NotEqual(parts.Locator(stored), recorded);
            parts.Read.Open(new CleanupDuty("other", CleanupKind.EncoderScratch, AttemptParts.Job("exec-a", "JOB-1"), recorded + ".other", false));
            parts.Read.Open(new CleanupDuty("actual", CleanupKind.EncoderScratch, asked, recorded, false));
            parts.Encoder.RemoveAnswers.Enqueue(CleanupOutcome.Removed);

            VideoProcessingAnswer done = parts.Attempt.ProcessVideo(parts.Request(asked), None);
            Assert.Equal(VideoProcessingStatus.Completed, done.Status);
            Assert.Same(verified, done.VerifiedOutput);
            Assert.Equal(CleanupOutcome.Removed, done.Scratch);
            Assert.Equal(new[] { "RemoveScratch:" + recorded }, parts.Encoder.Calls());
            Assert.Empty(parts.Jobs.Requests());
        }

        // [Constraint] A valid alias resumes the original held session and opening. Case changes to non-execution
        //   fields and a different revision remain other jobs, without reaching collaborators or reopening the work.
        [Fact]
        public void HeldSession_ExecutionAliasResumesIt_WhileOtherJobFieldsRemainExact()
        {
            var parts = new AttemptParts();
            JobRef job = AttemptParts.Job("exec-a", "job-1");
            parts.Accept(job);
            parts.Attempt.ProcessVideo(parts.Request(job), None);
            parts.Encoder.SliceAnswers.Enqueue(EncodeStatus.Unfinished);
            Assert.Equal(VideoProcessingStatus.Expired, parts.Attempt.ProcessVideo(parts.Request(job), None).Status);
            ProgressRequest opened = Assert.Single(parts.Jobs.Requests());
            int calls = parts.Encoder.Calls().Length;
            WriterGrant grant = AttemptParts.Grant("EXEC-A");
            var neighbors = new[]
            {
                new JobRef("EXEC-A", "JOB-1", job.TriggerId, job.AcceptedRevision),
                new JobRef("EXEC-A", job.JobId, job.TriggerId.ToUpperInvariant(), job.AcceptedRevision),
                new JobRef("EXEC-A", job.JobId, job.TriggerId, job.AcceptedRevision + 1),
            };
            foreach (JobRef neighbor in neighbors)
            {
                Assert.Equal(VideoProcessingStatus.Busy, parts.Attempt.ProcessVideo(new ProcessVideoRequest(grant, neighbor, parts.Cut(TimeSpan.FromMinutes(5))), None).Status);
                Assert.Equal(calls, parts.Encoder.Calls().Length);
            }

            JobRef alias = new JobRef("EXEC-A", job.JobId, job.TriggerId, job.AcceptedRevision);
            VideoProcessingAnswer done = parts.Attempt.ProcessVideo(new ProcessVideoRequest(grant, alias, parts.Cut(TimeSpan.FromMinutes(5))), None);
            Assert.Equal(VideoProcessingStatus.Completed, done.Status);
            Assert.Same(job, parts.Encoder.Begun().Single().Job);
            Assert.Equal(1, parts.Encoder.Count("Begin"));
            Assert.Same(opened, Assert.Single(parts.Jobs.Requests(), progress => progress.Kind == ProgressKind.Processing));
            Assert.Equal(2, parts.Admission.Acquired().Length);
            Assert.Equal(2, parts.Admission.Released().Length);
            Assert.Equal(parts.Locator(job), parts.Jobs.Requests().Last().Candidate.ScratchLocator);
        }

        // [Constraint] The native work already joined and its exact completed candidate is owed. An alias settles
        //   that binding/locator with no new attempt, encode, finalize or decode, and returns the owner's output.
        [Fact]
        public void OwedCandidate_ExecutionAliasSettlesTheOriginalBinding_WithoutAnotherAttemptOrEncode()
        {
            var parts = new AttemptParts();
            JobRef job = AttemptParts.Job("exec-a", "job-1");
            parts.Accept(job);
            parts.Attempt.ProcessVideo(parts.Request(job), None);
            parts.Jobs.Answers.Enqueue(new ProgressAnswer(AcceptStatus.Accepted, null, CandidateRejection.None, EvidenceRefusal.None, 1));
            parts.Jobs.Answers.Enqueue(ScriptedVideoJobs.Answer(AcceptStatus.Uncertain, CandidateRejection.None));
            parts.Jobs.Answers.Enqueue(ScriptedVideoJobs.Answer(AcceptStatus.Uncertain, CandidateRejection.None));
            Assert.Equal(VideoProcessingStatus.Uncertain, parts.Attempt.ProcessVideo(parts.Request(job), None).Status);
            ProgressRequest first = parts.Jobs.Requests().First(progress => progress.Kind == ProgressKind.Completed);
            Assert.Equal(1, parts.Encoder.Count("Begin"));
            Assert.Equal(1, parts.Encoder.Count("DecodeBack"));

            JobRef alias = new JobRef("EXEC-A", job.JobId, job.TriggerId, job.AcceptedRevision);
            VideoProcessingAnswer done = parts.Attempt.ProcessVideo(new ProcessVideoRequest(AttemptParts.Grant("EXEC-A"), alias, parts.Cut(TimeSpan.FromMinutes(5))), None);
            Assert.Equal(VideoProcessingStatus.Completed, done.Status);
            Assert.Same(parts.Jobs.VerifiedOutput, done.VerifiedOutput);
            ProgressRequest last = parts.Jobs.Requests().Last();
            Assert.Same(first.Candidate.Binding, last.Candidate.Binding);
            Assert.Equal(first.Candidate.ScratchLocator, last.Candidate.ScratchLocator);
            Assert.Equal(1, parts.Encoder.Count("Begin"));
            Assert.Equal(1, parts.Encoder.Count("Finalize"));
            Assert.Equal(1, parts.Encoder.Count("DecodeBack"));
            Assert.Single(parts.Jobs.Requests(), progress => progress.Kind == ProgressKind.Processing);
            Assert.Equal(2, parts.Admission.Acquired().Length);
        }

        // [Constraint] Execution case aliases do not merge another execution. Its refusal precedes terms, job read,
        //   admission, observation, progress or encoder calls.
        [Fact]
        public void ForeignExecution_RemainsRefusedBeforeAnyCollaborator()
        {
            var parts = new AttemptParts();
            JobRef foreign = AttemptParts.Job("exec-b", "job-1");
            VideoProcessingAnswer answer = parts.Attempt.ProcessVideo(new ProcessVideoRequest(AttemptParts.Grant("EXEC-A"), foreign, parts.Cut(TimeSpan.FromMinutes(5))), None);
            Assert.Equal(VideoProcessingStatus.Refused, answer.Status);
            Assert.Equal(0, parts.History.Reads);
            Assert.Equal(0, parts.Read.Reads);
            Assert.Empty(parts.Admission.Acquired());
            Assert.Empty(parts.Machine.Requests());
            Assert.Empty(parts.Jobs.Requests());
            Assert.Empty(parts.Encoder.Calls());
        }
    }
}
