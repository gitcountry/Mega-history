// ◆ Box cases for VideoJobs' AcceptVideoWork and RecordWorkProgress through the public box factory on a real store:
//   atomic job admission, exact retries, the scratch duty, verified output adoption, terminal facts, authority, lapses.
using System;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Threading;
using Mega.SharedPrimitives.Computes_ValueDigests;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Xunit;

namespace Mega.Tests.TestExecutionEvidence.Maintains_EvidenceInventory
{
    // [Constraint] Expectations come from the IVideoJobs, IJobRules and IInventoryStore.AdoptScratch Constraints and
    //   the committer's candidate and job protocol Constraints. The execution read, write tail and qualification are
    //   scripted (controlled box evidence: the scripted qualifier decodes nothing, so MP4 layout is not proven here);
    //   the store, rules and committer are real, and every adopted byte is re-read from the real store.
    public sealed class VideoJobsBoxTest : IDisposable
    {
        private static readonly byte[] FrameA = { 0xFF, 0xD8, 1, 2, 3, 0xFF, 0xD9 };
        private static readonly byte[] FrameB = { 0xFF, 0xD8, 4, 5, 6, 0xFF, 0xD9 };
        private static readonly byte[] Video = { 0, 0, 0, 24, 102, 116, 121, 112, 105, 115, 111, 109, 7, 7, 7, 7 };
        private readonly MaintainsEvidenceInventorySetup _box = new MaintainsEvidenceInventorySetup();

        public void Dispose() { _box.Dispose(); }

        private static JobSummary Single(ImmutableArray<JobSummary> jobs) { return jobs.Single(); }

        [Fact]
        public void AcceptVideoWork_CommitsTheJobWithItsWindowGapsInOneRevision_AndAFreshBoxAnswersTheRetryWithoutAHistoryRead()
        {
            var work = new VideoWorkSetup(_box);
            JobFrame a = work.Frame(FrameA, "frame-1", "w-1");
            JobFrame b = work.Frame(FrameB, "frame-2", "w-1");
            EvidenceGap lost = VideoWorkSetup.Missing("w-1", 1, 100, 200);
            JobRequest request = work.Job("job-1", VideoWorkSetup.Window("w-1", ImmutableArray.Create(lost), a, b));
            long before = work.Point().Pin.Revision;

            JobAnswer accepted = work.Offer.Jobs.AcceptVideoWork(request, CancellationToken.None);
            EvidenceReadPage after = work.Point();
            long log = _box.LogLength;
            int reads = _box.History.Reads;
            JobAnswer retry = _box.Compose().Jobs.AcceptVideoWork(request, CancellationToken.None);

            Assert.Equal(AcceptStatus.Accepted, accepted.Status);
            Assert.Equal("job-1", accepted.Job.JobId);
            Assert.Equal(VideoWorkSetup.TriggerId, accepted.Job.TriggerId);
            Assert.Equal(before + 1, after.Pin.Revision);
            Assert.Equal(after.Pin.Revision, accepted.Job.AcceptedRevision);
            JobSummary job = Single(work.Jobs(after.Pin));
            Assert.Equal(JobDisposition.Pending, job.Disposition);
            Assert.Equal(PendingReason.NotStarted, job.Pending);
            Assert.Equal(new[] { a.Item.ItemId, b.Item.ItemId }, job.Windows.Single().Frames.Select(f => f.Item.ItemId));
            Assert.Equal(lost.GapId, job.Windows.Single().Missing.Single().GapId);
            Assert.Equal(lost.GapId, work.Gaps(after.Pin).Single().GapId);
            Assert.Equal(AcceptStatus.Existing, retry.Status);
            Assert.Equal(accepted.Job.AcceptedRevision, retry.Job.AcceptedRevision);
            Assert.Equal(reads, _box.History.Reads);
            Assert.Equal(log, _box.LogLength);
        }

        [Fact]
        public void AcceptVideoWork_RefusesAndWritesNothing_ForOtherContentUnderTheJobId_OrAFrameOfAnotherProducer()
        {
            var work = new VideoWorkSetup(_box);
            JobFrame a = work.Frame(FrameA, "frame-1", "w-1");
            work.Accepted(work.Job("job-1", VideoWorkSetup.Window("w-1", VideoWorkSetup.NoMissing(), a)));
            long log = _box.LogLength;
            var stranger = new JobRequest(_box.Grant, _box.Producer(generation: 2), "job-2", VideoWorkSetup.TriggerId, TriggerClass.BlockingFailure,
                ImmutableArray.Create(VideoWorkSetup.Window("w-1", VideoWorkSetup.NoMissing(), a)), MaintainsEvidenceInventorySetup.Terms().Video, _box.Cut());

            JobAnswer otherContent = work.Offer.Jobs.AcceptVideoWork(work.Job("job-1", VideoWorkSetup.Window("w-1", ImmutableArray.Create(VideoWorkSetup.Missing("w-1", 1, 0, 50)), a)), CancellationToken.None);
            JobAnswer otherProducer = work.Offer.Jobs.AcceptVideoWork(stranger, CancellationToken.None);

            Assert.Equal(AcceptStatus.Refused, otherContent.Status);
            Assert.Equal(EvidenceRefusal.Conflict, otherContent.Refusal);
            Assert.Equal(AcceptStatus.Refused, otherProducer.Status);
            Assert.Equal(EvidenceRefusal.Invalid, otherProducer.Refusal);
            Assert.Equal(log, _box.LogLength);
            Assert.Empty(work.Gaps());
        }

        [Fact]
        public void AcceptVideoWork_AfterTheHandoff_RefusesANewJob_ButStillAnswersTheAcceptedOneExisting()
        {
            var work = new VideoWorkSetup(_box);
            JobFrame a = work.Frame(FrameA, "frame-1", "w-1", "w-2");
            JobRequest first = work.Job("job-1", VideoWorkSetup.Window("w-1", VideoWorkSetup.NoMissing(), a));
            work.Accepted(first);
            work.Offer.Jobs.RecordWorkProgress(work.Failed(work.Jobs().Single().Job, "frames unreadable"), CancellationToken.None);
            work.RetireProducer();
            _box.History.Terminal = new TerminalSnapshot("terminal-1", TerminalOutcome.Failed, 3, 7, MaintainsEvidenceInventorySetup.Time(70), new TerminalBasis(BasisKind.Lifecycle, "end-1"));
            Assert.Equal(HandoffStatus.Bound, work.Offer.Finalization.BindHandoff(new HandoffRequest(_box.Grant, "terminal-1", true, _box.Cut()), CancellationToken.None).Status);

            JobAnswer late = work.Offer.Jobs.AcceptVideoWork(work.Job("job-2", VideoWorkSetup.Window("w-2", VideoWorkSetup.NoMissing(), a)), CancellationToken.None);
            JobAnswer retry = work.Offer.Jobs.AcceptVideoWork(first, CancellationToken.None);

            Assert.Equal(AcceptStatus.Refused, late.Status);
            Assert.Equal(EvidenceRefusal.HandoffBound, late.Refusal);
            Assert.Equal(AcceptStatus.Existing, retry.Status);
        }

        [Fact]
        public void RecordWorkProgress_Processing_CommitsTheJobsOneScratchDutyBeforeAnyScratch_AndAResendAnswersTheSameAttempt()
        {
            var work = new VideoWorkSetup(_box);
            JobRef job = work.Accepted(work.Job("job-1", VideoWorkSetup.Window("w-1", VideoWorkSetup.NoMissing(), work.Frame(FrameA, "frame-1", "w-1"))));

            ProgressAnswer opened = work.Offer.Jobs.RecordWorkProgress(work.Processing(job), CancellationToken.None);
            EvidenceReadPage point = work.Point();
            long log = _box.LogLength;
            ProgressAnswer resent = _box.Compose().Jobs.RecordWorkProgress(work.Processing(job), CancellationToken.None);
            long afterResend = _box.LogLength;
            ProgressAnswer second = work.Offer.Jobs.RecordWorkProgress(work.Processing(job, "a-2", "a-1"), CancellationToken.None);

            Assert.Equal(AcceptStatus.Accepted, opened.Status);
            Assert.Equal(1, opened.AttemptNumber);
            Assert.False(File.Exists(work.Locator(job.JobId)));
            CleanupDuty duty = work.Cleanup(point.Pin).Single();
            Assert.Equal(CleanupKind.EncoderScratch, duty.Kind);
            Assert.Equal(work.Locator(job.JobId), duty.Locator);
            Assert.Equal("job-1", duty.Job.JobId);
            Assert.Equal(ValueDigest.Of(ImmutableArray.Create(MaintainsEvidenceInventorySetup.ExecutionId, "cleanup", "EncoderScratch", "job-1")), duty.DutyId);
            Assert.Equal(JobDisposition.Processing, Single(work.Jobs(point.Pin)).Disposition);
            Assert.Equal(AcceptStatus.Existing, resent.Status);
            Assert.Equal(1, resent.AttemptNumber);
            Assert.Equal(log, afterResend);
            Assert.Equal(AcceptStatus.Accepted, second.Status);
            Assert.Equal(2, second.AttemptNumber);
            Assert.Single(work.Cleanup());
            Assert.Equal("a-1", Single(work.Jobs()).Attempts.LastFoundUnclosed.AttemptId);
        }

        [Fact]
        public void AcceptVideoWork_AnswersUncertain_WhenItsCommitPublishesAfterTheCut_AndTheRetryReadsItAsExisting()
        {
            var work = new VideoWorkSetup(_box);
            JobRequest request = work.Job("job-1", VideoWorkSetup.Window("w-1", ImmutableArray.Create(VideoWorkSetup.Missing("w-1", 1, 100, 200)), work.Frame(FrameA, "frame-1", "w-1")));

            _box.Tail.AfterGiveBack = n => _box.Clock.Advance(TimeSpan.FromSeconds(31));
            JobAnswer late = work.Offer.Jobs.AcceptVideoWork(request, CancellationToken.None);
            _box.Tail.AfterGiveBack = null;
            long log = _box.LogLength;
            JobAnswer retry = work.Offer.Jobs.AcceptVideoWork(work.Job("job-1", request.Windows.ToArray()), CancellationToken.None);

            Assert.Equal(AcceptStatus.Uncertain, late.Status);
            Assert.Null(late.Job);
            Assert.Equal(AcceptStatus.Existing, retry.Status);
            Assert.Equal("job-1", retry.Job.JobId);
            Assert.Equal(log, _box.LogLength);
            Assert.Single(work.Gaps());
        }

        [Fact]
        public void RecordWorkProgress_Completed_AnswersUncertain_WhenItsCommitPublishesAfterTheCut_AndTheRetryReadsTheVerifiedOutput()
        {
            var work = new VideoWorkSetup(_box);
            JobRef job = work.Accepted(work.Job("job-1", VideoWorkSetup.Window("w-1", VideoWorkSetup.NoMissing(), work.Frame(FrameA, "frame-1", "w-1"))));
            Assert.Equal(AcceptStatus.Accepted, work.Offer.Jobs.RecordWorkProgress(work.Processing(job), CancellationToken.None).Status);
            string scratch = work.WriteScratch(job, Video);

            int givenBack = 0;
            _box.Tail.AfterGiveBack = n => { if (++givenBack == 2) _box.Clock.Advance(TimeSpan.FromSeconds(31)); };
            ProgressAnswer late = work.Offer.Jobs.RecordWorkProgress(work.Completed(job, scratch, Video), CancellationToken.None);
            _box.Tail.AfterGiveBack = null;
            int qualifications = _box.Qualification.Calls;
            ProgressAnswer retry = work.Offer.Jobs.RecordWorkProgress(work.Completed(job, scratch, Video), CancellationToken.None);

            Assert.Equal(AcceptStatus.Uncertain, late.Status);
            Assert.Null(late.VerifiedOutput);
            Assert.Equal(AcceptStatus.Existing, retry.Status);
            Assert.Equal(qualifications, _box.Qualification.Calls);
            Assert.Equal(Video, work.Payload(retry.VerifiedOutput).Bytes.ToArray());
            Assert.Equal(JobDisposition.Completed, Single(work.Jobs()).Disposition);
        }

        [Fact]
        public void RecordWorkProgress_APlannedDeferralWithItsOpening_EndsThatAttemptDeferred_AndTheNextOpeningFindsNothingUnclosed()
        {
            var work = new VideoWorkSetup(_box);
            JobRef job = work.Accepted(work.Job("job-1", VideoWorkSetup.Window("w-1", VideoWorkSetup.NoMissing(), work.Frame(FrameA, "frame-1", "w-1"))));
            ProgressRequest opening = work.Processing(job);
            Assert.Equal(AcceptStatus.Accepted, work.Offer.Jobs.RecordWorkProgress(opening, CancellationToken.None).Status);

            ProgressAnswer deferred = work.Offer.Jobs.RecordWorkProgress(work.Deferral(opening), CancellationToken.None);
            JobSummary afterDeferral = Single(work.Jobs());
            long log = _box.LogLength;
            ProgressAnswer retry = _box.Compose().Jobs.RecordWorkProgress(work.Deferral(opening), CancellationToken.None);
            long afterRetry = _box.LogLength;
            ProgressAnswer next = work.Offer.Jobs.RecordWorkProgress(work.Processing(job, "a-2"), CancellationToken.None);
            JobSummary reopened = Single(work.Jobs());

            Assert.Equal(AcceptStatus.Accepted, deferred.Status);
            Assert.Equal(JobDisposition.Pending, afterDeferral.Disposition);
            Assert.Equal(PendingReason.Paused, afterDeferral.Pending);
            Assert.Equal(AttemptState.Deferred, afterDeferral.Attempts.Latest.State);
            Assert.Null(afterDeferral.Attempts.Latest.FoundAt);
            Assert.Equal(AcceptStatus.Existing, retry.Status);
            Assert.Equal(log, afterRetry);
            Assert.Equal(AcceptStatus.Accepted, next.Status);
            Assert.Equal(2, next.AttemptNumber);
            Assert.Equal(0, reopened.Attempts.FoundUnclosedCount);
            Assert.Null(reopened.Attempts.LastFoundUnclosed);
            Assert.Equal(JobDisposition.Processing, reopened.Disposition);
        }

        [Fact]
        public void RecordWorkProgress_Completed_AdoptsTheQualifiedMp4_IssuesTheVerifiedOutput_AndARetryNeedsNeitherQualificationNorScratch()
        {
            var work = new VideoWorkSetup(_box);
            JobRef job = work.Accepted(work.Job("job-1", VideoWorkSetup.Window("w-1", VideoWorkSetup.NoMissing(), work.Frame(FrameA, "frame-1", "w-1"))));
            Assert.Equal(AcceptStatus.Accepted, work.Offer.Jobs.RecordWorkProgress(work.Processing(job), CancellationToken.None).Status);
            string scratch = work.WriteScratch(job, Video);
            int qualifications = _box.Qualification.Calls;

            ProgressAnswer completed = work.Offer.Jobs.RecordWorkProgress(work.Completed(job, scratch, Video), CancellationToken.None);
            QualificationRequest asked = _box.Qualification.Last;
            File.Delete(scratch);
            long log = _box.LogLength;
            int afterCompletion = _box.Qualification.Calls;
            ProgressAnswer retry = _box.Compose().Jobs.RecordWorkProgress(work.Completed(job, scratch, Video), CancellationToken.None);
            EvidenceReadPage point = work.Point();

            Assert.Equal(AcceptStatus.Accepted, completed.Status);
            Assert.Equal(qualifications + 1, afterCompletion);
            Assert.Equal(RepresentationKind.Mp4, asked.Kind);
            Assert.Equal(CandidateSourceKind.Locator, asked.Source.Kind);
            Assert.Equal(scratch, asked.Source.Locator);
            Assert.Equal(RepresentationRules.Mp4V1RuleId, asked.RuleId);
            Assert.Equal(100663296, asked.Bounds.MaxBytes);
            Assert.Equal(960, asked.Bounds.MaxWidth);
            Assert.Equal(600, asked.Bounds.MaxHeight);
            EvidenceReference output = completed.VerifiedOutput;
            Assert.Equal(Video.Length, output.Length);
            Assert.Equal(MaintainsEvidenceInventorySetup.Sha(Video), output.Sha256);
            PayloadAnswer payload = work.Payload(output);
            Assert.Equal(PayloadStatus.Bytes, payload.Status);
            Assert.Equal(Video, payload.Bytes.ToArray());
            JobSummary recorded = Single(work.Jobs(point.Pin));
            Assert.Equal(JobDisposition.Completed, recorded.Disposition);
            Assert.Equal(output.ItemId, recorded.VerifiedOutput.ItemId);
            ItemSummary item = work.Items(point.Pin).Single(i => i.Item.ItemId == output.ItemId);
            ItemUse use = Assert.Single(work.Uses(item.Item, point.Pin));
            Assert.Equal(ItemRole.VideoOutput, use.Role);
            Assert.Equal(EvidenceRequirement.Required, use.Requirement);
            Assert.Single(work.Cleanup(point.Pin));
            Assert.Equal(AcceptStatus.Existing, retry.Status);
            Assert.Equal(output.ItemId, retry.VerifiedOutput.ItemId);
            Assert.Equal(afterCompletion, _box.Qualification.Calls);
            Assert.Equal(log, _box.LogLength);
        }

        [Fact]
        public void RecordWorkProgress_Completed_CommitsNothing_WhenTheScratchChangedAfterQualification_OrQualificationRefusesIt()
        {
            var work = new VideoWorkSetup(_box);
            JobRef job = work.Accepted(work.Job("job-1", VideoWorkSetup.Window("w-1", VideoWorkSetup.NoMissing(), work.Frame(FrameA, "frame-1", "w-1"))));
            Assert.Equal(AcceptStatus.Accepted, work.Offer.Jobs.RecordWorkProgress(work.Processing(job), CancellationToken.None).Status);
            byte[] changed = (byte[])Video.Clone();
            changed[15] = 8;
            string scratch = work.WriteScratch(job, changed);
            long log = _box.LogLength;
            int payloads = _box.PayloadCount;

            ProgressAnswer mismatch = work.Offer.Jobs.RecordWorkProgress(work.Completed(job, scratch, Video), CancellationToken.None);
            _box.Qualification.Answer = QualificationStatus.Refused;
            _box.Qualification.Refusal = QualificationRefusal.Malformed;
            ProgressAnswer malformed = work.Offer.Jobs.RecordWorkProgress(work.Completed(job, scratch, changed), CancellationToken.None);

            Assert.Equal(AcceptStatus.Refused, mismatch.Status);
            Assert.Equal(EvidenceRefusal.QualificationRefused, mismatch.Refusal);
            Assert.Equal(CandidateRejection.BindingMismatch, mismatch.Rejection);
            Assert.Null(mismatch.VerifiedOutput);
            Assert.Equal(AcceptStatus.Refused, malformed.Status);
            Assert.Equal(CandidateRejection.Malformed, malformed.Rejection);
            Assert.Equal(log, _box.LogLength);
            Assert.Equal(payloads, _box.PayloadCount);
            Assert.Equal(JobDisposition.Processing, Single(work.Jobs()).Disposition);
            Assert.Equal(changed, File.ReadAllBytes(scratch));
        }

        [Fact]
        public void RecordWorkProgress_Irrecoverable_KeepsTheFirstFailure_AndRefusesAnyOtherLaterFact()
        {
            var work = new VideoWorkSetup(_box);
            JobRef job = work.Accepted(work.Job("job-1", VideoWorkSetup.Window("w-1", VideoWorkSetup.NoMissing(), work.Frame(FrameA, "frame-1", "w-1"))));

            ProgressAnswer failed = work.Offer.Jobs.RecordWorkProgress(work.Failed(job, "frames unreadable"), CancellationToken.None);
            long log = _box.LogLength;
            ProgressAnswer retry = _box.Compose().Jobs.RecordWorkProgress(work.Failed(job, "frames unreadable"), CancellationToken.None);
            ProgressAnswer other = work.Offer.Jobs.RecordWorkProgress(work.Failed(job, "another reason"), CancellationToken.None);
            ProgressAnswer reopened = work.Offer.Jobs.RecordWorkProgress(work.Processing(job), CancellationToken.None);

            Assert.Equal(AcceptStatus.Accepted, failed.Status);
            Assert.Equal(AcceptStatus.Existing, retry.Status);
            Assert.Equal(AcceptStatus.Refused, other.Status);
            Assert.Equal(EvidenceRefusal.Conflict, other.Refusal);
            Assert.Equal(AcceptStatus.Refused, reopened.Status);
            Assert.Equal(log, _box.LogLength);
            JobSummary recorded = Single(work.Jobs());
            Assert.Equal(JobDisposition.Irrecoverable, recorded.Disposition);
            Assert.Equal("frames unreadable", recorded.Failure.Reason);
            Assert.Equal(900, recorded.Failure.Observed.SourceTick);
        }

        [Fact]
        public void RecordWorkProgress_UnderASupersededGrant_IsStaleAuthority_AndALapseAfterQualificationAdoptsNothing()
        {
            var work = new VideoWorkSetup(_box);
            JobRef job = work.Accepted(work.Job("job-1", VideoWorkSetup.Window("w-1", VideoWorkSetup.NoMissing(), work.Frame(FrameA, "frame-1", "w-1"))));
            Assert.Equal(AcceptStatus.Accepted, work.Offer.Jobs.RecordWorkProgress(work.Processing(job), CancellationToken.None).Status);
            string scratch = work.WriteScratch(job, Video);
            long log = _box.LogLength;
            int payloads = _box.PayloadCount;

            _box.Tail.Current = new WriterGrant(_box.Binding, "recovery-holder", 4, "fence-4", GrantPurpose.Recovery);
            ProgressAnswer stale = work.Offer.Jobs.RecordWorkProgress(work.Completed(job, scratch, Video), CancellationToken.None);
            _box.Tail.Current = _box.Grant;
            _box.Qualification.AfterQualify = () => _box.Clock.Advance(TimeSpan.FromSeconds(31));
            ProgressAnswer lapsed = work.Offer.Jobs.RecordWorkProgress(work.Completed(job, scratch, Video), CancellationToken.None);

            Assert.Equal(AcceptStatus.StaleAuthority, stale.Status);
            Assert.Equal(AcceptStatus.Expired, lapsed.Status);
            Assert.Equal(log, _box.LogLength);
            Assert.Equal(payloads, _box.PayloadCount);
            Assert.Equal(JobDisposition.Processing, Single(work.Jobs()).Disposition);
        }
    }
}
