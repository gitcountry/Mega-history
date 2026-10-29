// ◆ Unit cases for the job decisions over closed values: admission with its window frames, Missing extents and bounds,
//   exact retries, and progress through attempts, terminal facts and the verified output.
using System.Collections.Immutable;
using System.Linq;
using Mega.SharedPrimitives.Computes_ValueDigests;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Decides_VideoJobTransitions;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Xunit;

namespace Mega.Tests.TestExecutionEvidence.Maintains_EvidenceInventory.Decides_VideoJobTransitions
{
    // [Constraint] Expectations come from the IJobRules Constraints, JobWindow.Missing, AttemptOpening,
    //   ProgressRequest.ScratchLocator and the JobRules identity Constraint. No store, gate, clock or ambient service.
    public sealed class Decides_VideoJobTransitionsUnitTest
    {
        private readonly JobCalls rules = new JobCalls();

        private static void AssertRefused(JobDecision decision, EvidenceRefusal why)
        {
            Assert.Equal(JobDecisionKind.Refused, decision.Kind);
            Assert.Equal(why, decision.Refusal);
            Assert.Null(decision.Proposal);
        }

        private static ImmutableArray<JobItem> Items(params JobItem[] items) { return ImmutableArray.Create(items); }

        private static ImmutableArray<EvidenceGap> Gaps(params EvidenceGap[] gaps) { return ImmutableArray.Create(gaps); }

        private static JobWindow Window(string windowId, ImmutableArray<EvidenceGap> missing, params JobItem[] items)
        {
            return JobValues.Window(windowId, ImmutableArray.CreateRange(items.Select(JobValues.Frame)), missing);
        }

        [Fact]
        public void Accept_ProposesAPendingJobWithItsRecordedFramesAndNewGaps_WhenEveryFrameIsTheProducersWindowInput()
        {
            JobItem first = JobValues.Item(1);
            JobItem second = JobValues.Item(2);
            EvidenceGap lost = JobValues.Missing("w-1", 1, JobValues.Time(10), JobValues.Time(20));

            JobDecision decision = rules.Accept(JobValues.View(Items(first, second)), JobValues.Terms(), JobValues.Request("job-1", Window("w-1", Gaps(lost), first, second)));

            Assert.Equal(JobDecisionKind.Proposed, decision.Kind);
            JobSummary job = decision.Proposal.Job;
            Assert.Equal("job-1", job.Job.JobId);
            Assert.Equal("trigger-1", job.Job.TriggerId);
            Assert.Equal(8, job.Job.AcceptedRevision);
            Assert.Equal(JobValues.ExecutionId, job.Job.ExecutionId);
            Assert.Equal(JobDisposition.Pending, job.Disposition);
            Assert.Equal(PendingReason.NotStarted, job.Pending);
            Assert.Equal(TriggerClass.BlockingFailure, job.TriggerClass);
            Assert.Equal("capture", job.Producer.ProducerId);
            Assert.Null(job.VerifiedOutput);
            Assert.Null(job.Failure);
            Assert.Equal(0, job.Attempts.AttemptsOpened);
            Assert.Equal(new[] { "item-1", "item-2" }, job.Windows.Single().Frames.Select(f => f.Item.ItemId));
            Assert.Same(lost, job.Windows.Single().Missing.Single());
            Assert.Same(lost, decision.Proposal.NewGaps.Single());
            Assert.Null(decision.Proposal.Output);
            Assert.Null(decision.Proposal.ScratchDuty);
        }

        [Fact]
        public void Accept_KeepsTheRecordedSpelling_WhenAnAliasProducerOffersTheJob()
        {
            JobItem first = JobValues.Item(1);
            JobRequest request = JobValues.Request("job-1", JobValues.Producer(execution: "EXEC-1"), TriggerClass.BlockingFailure, JobValues.Video(), JobValues.Window("w-1", first));

            JobDecision decision = rules.Accept(JobValues.View(Items(first)), JobValues.Terms(), request);

            Assert.Equal(JobDecisionKind.Proposed, decision.Kind);
            Assert.Equal("exec-1", decision.Proposal.Job.Job.ExecutionId);
            Assert.Equal("exec-1", decision.Proposal.Job.Producer.ExecutionId);
        }

        [Fact]
        public void Accept_AdmitsWindowsSharingAFrame_EachServedByItsOwnUse()
        {
            JobItem shared = JobValues.Item(1, null, false, false, JobValues.WindowUse("w-1"), JobValues.WindowUse("w-2"));

            JobDecision decision = rules.Accept(JobValues.View(Items(shared)), JobValues.Terms(), JobValues.Request("job-1", JobValues.Window("w-1", shared), JobValues.Window("w-2", shared)));

            Assert.Equal(JobDecisionKind.Proposed, decision.Kind);
            Assert.Equal(2, decision.Proposal.Job.Windows.Length);
        }

        [Fact]
        public void Accept_IsNoChange_ForAnEqualRetry_EvenAtTheJobBoundAndAfterTheHandoff()
        {
            JobItem first = JobValues.Item(1);
            EvidenceGap lost = JobValues.Missing("w-1", 1, JobValues.Time(10), JobValues.Time(20));
            JobRequest request = JobValues.Request("job-1", Window("w-1", Gaps(lost), first));
            JobSummary recorded = rules.Accept(JobValues.View(Items(first)), JobValues.Terms(), request).Proposal.Job;

            JobDecision retry = rules.Accept(JobValues.View(Items(first), ImmutableArray.Create(recorded), Gaps(lost), handoff: true), JobValues.Terms(maxVideoJobs: 1), request);
            JobDecision afterRetirement = rules.Accept(JobValues.View(Items(first), ImmutableArray.Create(recorded), Gaps(lost), producer: JobValues.Retired()), JobValues.Terms(), request);

            Assert.Equal(JobDecisionKind.NoChange, retry.Kind);
            Assert.Same(recorded, retry.Proposal.Job);
            Assert.Empty(retry.Proposal.NewGaps);
            Assert.Equal(JobDecisionKind.NoChange, afterRetirement.Kind);
        }

        [Fact]
        public void Accept_RefusesConflict_WhenTheSameJobIdCarriesOtherContent()
        {
            JobItem first = JobValues.Item(1);
            EvidenceGap lost = JobValues.Missing("w-1", 1, JobValues.Time(10), JobValues.Time(20));
            JobSummary recorded = rules.Accept(JobValues.View(Items(first)), JobValues.Terms(), JobValues.Request("job-1", Window("w-1", Gaps(lost), first))).Proposal.Job;
            JobCase view = JobValues.View(Items(first), ImmutableArray.Create(recorded), Gaps(lost));

            JobDecision otherMissing = rules.Accept(view, JobValues.Terms(), JobValues.Request("job-1", Window("w-1", Gaps(JobValues.Missing("w-1", 1, JobValues.Time(10), JobValues.Time(30))), first)));
            JobDecision clamped = rules.Accept(view, JobValues.Terms(), JobValues.Request("job-1", JobValues.Window("w-1", ImmutableArray.Create(JobValues.Frame(first)), Gaps(lost), true)));
            JobDecision otherClass = rules.Accept(view, JobValues.Terms(), JobValues.Request("job-1", JobValues.Producer(), TriggerClass.ContinuedFailure, JobValues.Video(), Window("w-1", Gaps(lost), first)));

            AssertRefused(otherMissing, EvidenceRefusal.Conflict);
            AssertRefused(clamped, EvidenceRefusal.Conflict);
            AssertRefused(otherClass, EvidenceRefusal.Conflict);
        }

        [Fact]
        public void Accept_RefusesConflict_WhenAFrameIsNotTheWholeProducersRecordedWindowInput()
        {
            JobItem otherGeneration = JobValues.Item(1, JobValues.Producer(generation: 2));
            JobItem otherId = JobValues.Item(2, JobValues.Producer(id: "capture-2"));
            JobItem otherSource = JobValues.Item(3, JobValues.Producer(source: EvidenceSourceKind.VerificationStills));
            JobItem otherWindow = JobValues.Item(4, null, false, false, JobValues.WindowUse("w-9"));
            JobItem otherClass = JobValues.Item(5, null, false, false, JobValues.WindowUse("w-1", TriggerClass.ContinuedFailure));
            JobItem good = JobValues.Item(6);
            JobCase view = JobValues.View(Items(otherGeneration, otherId, otherSource, otherWindow, otherClass, good));

            foreach (JobItem wrong in new[] { otherGeneration, otherId, otherSource, otherWindow, otherClass })
            {
                AssertRefused(rules.Accept(view, JobValues.Terms(), JobValues.Request("job-1", JobValues.Window("w-1", good, wrong))), EvidenceRefusal.Conflict);
            }
            JobFrame changedOccurrence = new JobFrame(good.Item, JobValues.Occurrence(6, 999));
            JobFrame unknownItem = new JobFrame(JobValues.Reference(9), JobValues.Occurrence(9));
            JobFrame changedDigest = new JobFrame(new EvidenceReference(JobValues.ExecutionId, "item-6", 6, "item-6-r6", 100, "zz"), good.Occurrence);
            foreach (JobFrame frame in new[] { changedOccurrence, unknownItem, changedDigest })
            {
                AssertRefused(rules.Accept(view, JobValues.Terms(), JobValues.Request("job-1", JobValues.Window("w-1", ImmutableArray.Create(frame), Gaps()))), EvidenceRefusal.Conflict);
            }
            Assert.Equal(JobDecisionKind.Proposed, rules.Accept(view, JobValues.Terms(), JobValues.Request("job-1", JobValues.Window("w-1", good))).Kind);
        }

        [Fact]
        public void Accept_RefusesInputRetired_WhenAFrameIsMarkedOrDeleted()
        {
            JobItem marked = JobValues.Item(1, null, true, false);
            JobItem deleted = JobValues.Item(2, null, true, true);
            JobCase view = JobValues.View(Items(marked, deleted));

            AssertRefused(rules.Accept(view, JobValues.Terms(), JobValues.Request("job-1", JobValues.Window("w-1", marked))), EvidenceRefusal.InputRetired);
            AssertRefused(rules.Accept(view, JobValues.Terms(), JobValues.Request("job-1", JobValues.Window("w-1", deleted))), EvidenceRefusal.InputRetired);
        }

        [Fact]
        public void Accept_RefusesAJobOfARetiredUnregisteredOrForeignProducer()
        {
            JobItem first = JobValues.Item(1);
            JobRequest request = JobValues.Request("job-1", JobValues.Window("w-1", first));

            AssertRefused(rules.Accept(JobValues.View(Items(first), producer: JobValues.Retired()), JobValues.Terms(), request), EvidenceRefusal.ProducerRetired);
            AssertRefused(rules.Accept(JobValues.View(Items(first), producer: JobValues.Registered(JobValues.Producer(id: "other"))), JobValues.Terms(), request), EvidenceRefusal.Invalid);
            AssertRefused(rules.Accept(JobValues.View(Items(first), execution: "exec-2"), JobValues.Terms(), request), EvidenceRefusal.Foreign);
        }

        [Fact]
        public void Accept_RefusesHandoffBound_ForANewJobOnceTheHandoffIsBound()
        {
            JobItem first = JobValues.Item(1);

            AssertRefused(rules.Accept(JobValues.View(Items(first), handoff: true), JobValues.Terms(), JobValues.Request("job-1", JobValues.Window("w-1", first))), EvidenceRefusal.HandoffBound);
        }

        [Fact]
        public void Accept_RefusesOverBound_OnceTheAcceptedJobsIncludingTerminalOnesReachMaxVideoJobs()
        {
            JobItem first = JobValues.Item(1);
            ImmutableArray<JobSummary> two = ImmutableArray.Create(JobValues.Job("job-a", JobDisposition.Completed, null, JobValues.Reference(50), null, first),
                JobValues.Job("job-b", JobDisposition.Irrecoverable, null, null, JobValues.Failure(), first));
            JobRequest reached = JobValues.Request("job-1", JobValues.Producer(), TriggerClass.BlockingFailure, JobValues.Video(2), JobValues.Window("w-1", first));
            JobRequest below = JobValues.Request("job-1", JobValues.Producer(), TriggerClass.BlockingFailure, JobValues.Video(3), JobValues.Window("w-1", first));

            AssertRefused(rules.Accept(JobValues.View(Items(first), two), JobValues.Terms(maxVideoJobs: 2), reached), EvidenceRefusal.OverBound);
            JobDecision atBound = rules.Accept(JobValues.View(Items(first), two), JobValues.Terms(maxVideoJobs: 3), below);

            Assert.Equal(JobDecisionKind.Proposed, atBound.Kind);
        }

        [Fact]
        public void Accept_RefusesInvalidWindows_AndOverBoundCounts_ExactlyAtTheFrozenBounds()
        {
            JobItem a = JobValues.Item(1, null, false, false, JobValues.WindowUse("w-1"), JobValues.WindowUse("w-2"), JobValues.WindowUse("w-3"));
            JobItem b = JobValues.Item(2, null, false, false, JobValues.WindowUse("w-1"));
            JobCase view = JobValues.View(Items(a, b));

            AssertRefused(rules.Accept(view, JobValues.Terms(), JobValues.Request("job-1")), EvidenceRefusal.Invalid);
            AssertRefused(rules.Accept(view, JobValues.Terms(), JobValues.Request("job-1", JobValues.Window("w-1", a), JobValues.Window("w-1", b))), EvidenceRefusal.Invalid);
            AssertRefused(rules.Accept(view, JobValues.Terms(), JobValues.Request("job-1", JobValues.Window("w-1", a, a))), EvidenceRefusal.Invalid);
            AssertRefused(rules.Accept(view, JobValues.Terms(maxWindows: 2), JobValues.Request("job-1", JobValues.Window("w-1", a), JobValues.Window("w-2", a), JobValues.Window("w-3", a))), EvidenceRefusal.OverBound);
            Assert.Equal(JobDecisionKind.Proposed, rules.Accept(view, JobValues.Terms(maxWindows: 3), JobValues.Request("job-1", JobValues.Window("w-1", a), JobValues.Window("w-2", a), JobValues.Window("w-3", a))).Kind);
            AssertRefused(rules.Accept(view, JobValues.Terms(maxFramesPerWindow: 1), JobValues.Request("job-1", JobValues.Window("w-1", a, b))), EvidenceRefusal.OverBound);
            Assert.Equal(JobDecisionKind.Proposed, rules.Accept(view, JobValues.Terms(maxFramesPerWindow: 2), JobValues.Request("job-1", JobValues.Window("w-1", a, b))).Kind);
        }

        [Fact]
        public void Accept_RefusesInvalid_ForAnotherSpecificationOrAClassWithoutFootage()
        {
            JobItem first = JobValues.Item(1, null, false, false, JobValues.WindowUse("w-1", TriggerClass.ExecutionTimeout));
            JobCase view = JobValues.View(Items(first));

            AssertRefused(rules.Accept(view, JobValues.Terms(), JobValues.Request("job-1", JobValues.Producer(), TriggerClass.ExecutionTimeout, JobValues.Video(), JobValues.Window("w-1", first))), EvidenceRefusal.Invalid);
            JobItem blocking = JobValues.Item(2);
            AssertRefused(rules.Accept(JobValues.View(Items(blocking)), JobValues.Terms(), JobValues.Request("job-1", JobValues.Producer(), TriggerClass.BlockingFailure, JobValues.Video(width: 1280), JobValues.Window("w-1", blocking))), EvidenceRefusal.Invalid);
        }

        [Fact]
        public void Accept_ChecksEachWindowsMissing_ByItsCanonicalIdsClassAndCount()
        {
            JobItem first = JobValues.Item(1);
            JobCase view = JobValues.View(Items(first));
            EvidenceGap g1 = JobValues.Missing("w-1", 1, JobValues.Time(10), JobValues.Time(20));
            EvidenceGap g2 = JobValues.Missing("w-1", 2, JobValues.Time(15), JobValues.Time(30));
            EvidenceGap g3 = JobValues.Missing("w-1", 3, JobValues.Time(5), JobValues.Time(12));
            EvidenceGap g4 = JobValues.Missing("w-1", 4, JobValues.Time(40), JobValues.Time(50));

            JobDecision three = rules.Accept(view, JobValues.Terms(), JobValues.Request("job-1", Window("w-1", Gaps(g1, g2, g3), first)));
            JobDecision four = rules.Accept(view, JobValues.Terms(), JobValues.Request("job-1", Window("w-1", Gaps(g1, g2, g3, g4), first)));
            JobDecision missingDefault = rules.Accept(view, JobValues.Terms(), JobValues.Request("job-1", JobValues.Window("w-1", ImmutableArray.Create(JobValues.Frame(first)), default(ImmutableArray<EvidenceGap>))));
            JobDecision wrongOrdinal = rules.Accept(view, JobValues.Terms(), JobValues.Request("job-1", Window("w-1", Gaps(g2), first)));
            JobDecision otherExecution = rules.Accept(view, JobValues.Terms(), JobValues.Request("job-1", Window("w-1", Gaps(JobValues.Missing("w-1", 1, JobValues.Time(10), JobValues.Time(20), id: JobValues.GapId("w-1", 1, "exec-2"))), first)));
            JobDecision otherKind = rules.Accept(view, JobValues.Terms(), JobValues.Request("job-1", Window("w-1", Gaps(JobValues.Missing("w-1", 1, JobValues.Time(10), JobValues.Time(20), kind: GapKind.Degraded)), first)));
            JobDecision otherRequirement = rules.Accept(view, JobValues.Terms(), JobValues.Request("job-1", Window("w-1", Gaps(JobValues.Missing("w-1", 1, JobValues.Time(10), JobValues.Time(20), EvidenceRequirement.Optional)), first)));

            Assert.Equal(JobDecisionKind.Proposed, three.Kind);
            Assert.Equal(3, three.Proposal.NewGaps.Length);
            AssertRefused(four, EvidenceRefusal.Invalid);
            AssertRefused(missingDefault, EvidenceRefusal.Invalid);
            AssertRefused(wrongOrdinal, EvidenceRefusal.Invalid);
            AssertRefused(otherExecution, EvidenceRefusal.Invalid);
            AssertRefused(otherKind, EvidenceRefusal.Invalid);
            AssertRefused(otherRequirement, EvidenceRefusal.Invalid);
        }

        [Fact]
        public void Accept_RefusesAKnownExtentOutsideTheWindow_AndKeepsAnUnknownOneUnestablished()
        {
            JobItem first = JobValues.Item(1);
            JobCase view = JobValues.View(Items(first));

            JobDecision before = rules.Accept(view, JobValues.Terms(), JobValues.Request("job-1", Window("w-1", Gaps(JobValues.Missing("w-1", 1, JobValues.Time(-50), JobValues.Time(20))), first)));
            JobDecision after = rules.Accept(view, JobValues.Terms(), JobValues.Request("job-1", Window("w-1", Gaps(JobValues.Missing("w-1", 1, JobValues.Time(10), JobValues.Time(1500))), first)));
            JobDecision inverted = rules.Accept(view, JobValues.Terms(), JobValues.Request("job-1", Window("w-1", Gaps(JobValues.Missing("w-1", 1, JobValues.Time(300), JobValues.Time(100))), first)));
            JobDecision edges = rules.Accept(view, JobValues.Terms(), JobValues.Request("job-1", Window("w-1", Gaps(JobValues.Missing("w-1", 1, JobValues.Time(0), JobValues.Time(1000))), first)));
            JobDecision unknownEnd = rules.Accept(view, JobValues.Terms(), JobValues.Request("job-1", Window("w-1", Gaps(JobValues.Missing("w-1", 1, JobValues.Time(-50), JobValues.Unknown(1500))), first)));

            AssertRefused(before, EvidenceRefusal.Invalid);
            AssertRefused(after, EvidenceRefusal.Invalid);
            AssertRefused(inverted, EvidenceRefusal.Invalid);
            Assert.Equal(JobDecisionKind.Proposed, edges.Kind);
            Assert.Equal(JobDecisionKind.Proposed, unknownEnd.Kind);
            Assert.False(unknownEnd.Proposal.NewGaps.Single().To.SourceKnown);
            Assert.True(unknownEnd.Proposal.NewGaps.Single().From.SourceKnown);
        }

        [Fact]
        public void Accept_AdmitsZeroFramesOnlyWithTheOneFullWindowExtent()
        {
            JobCase view = JobValues.View(Items());
            EvidenceGap whole = JobValues.Missing("w-1", 1, JobValues.Time(0), JobValues.Time(1000));

            JobDecision full = rules.Accept(view, JobValues.Terms(), JobValues.Request("job-1", Window("w-1", Gaps(whole))));
            JobDecision none = rules.Accept(view, JobValues.Terms(), JobValues.Request("job-1", Window("w-1", Gaps())));
            JobDecision part = rules.Accept(view, JobValues.Terms(), JobValues.Request("job-1", Window("w-1", Gaps(JobValues.Missing("w-1", 1, JobValues.Time(0), JobValues.Time(500))))));

            Assert.Equal(JobDecisionKind.Proposed, full.Kind);
            Assert.Empty(full.Proposal.Job.Windows.Single().Frames);
            AssertRefused(none, EvidenceRefusal.Invalid);
            AssertRefused(part, EvidenceRefusal.Invalid);
        }

        [Fact]
        public void Accept_ReusesAnEqualRecordedGap_AndRefusesConflictForOtherContentUnderItsId()
        {
            JobItem first = JobValues.Item(1);
            EvidenceGap lost = JobValues.Missing("w-1", 1, JobValues.Time(10), JobValues.Time(20));
            EvidenceGap changed = JobValues.Missing("w-1", 1, JobValues.Time(10), JobValues.Time(25));
            JobRequest request = JobValues.Request("job-1", Window("w-1", Gaps(lost), first));

            JobDecision reused = rules.Accept(JobValues.View(Items(first), gaps: Gaps(lost)), JobValues.Terms(), request);
            JobDecision conflicting = rules.Accept(JobValues.View(Items(first), gaps: Gaps(changed)), JobValues.Terms(), request);

            Assert.Equal(JobDecisionKind.Proposed, reused.Kind);
            Assert.Empty(reused.Proposal.NewGaps);
            AssertRefused(conflicting, EvidenceRefusal.Conflict);
        }

        [Fact]
        public void Progress_CountsAPendingDeferralBeforeTheFirstAttempt_AndAnEqualPendingIsNoChange()
        {
            JobItem first = JobValues.Item(1);
            JobSummary job = JobValues.Job("job-1", JobDisposition.Pending, null, null, null, first);

            JobDecision deferred = rules.Progress(JobValues.View(Items(first), ImmutableArray.Create(job)), JobValues.Pending(PendingReason.CpuBusy), null);
            JobSummary afterDeferral = deferred.Proposal.Job;
            JobDecision repeated = rules.Progress(JobValues.View(Items(first), ImmutableArray.Create(afterDeferral)), JobValues.Pending(PendingReason.CpuBusy), null);
            JobDecision none = rules.Progress(JobValues.View(Items(first), ImmutableArray.Create(job)), JobValues.Pending(PendingReason.None), null);

            Assert.Equal(JobDecisionKind.Proposed, deferred.Kind);
            Assert.Equal(PendingReason.CpuBusy, afterDeferral.Pending);
            Assert.Equal(1, afterDeferral.Attempts.DeferralsBeforeFirstAttempt);
            Assert.Equal(0, afterDeferral.Attempts.AttemptsOpened);
            Assert.Equal(JobDecisionKind.NoChange, repeated.Kind);
            AssertRefused(none, EvidenceRefusal.Invalid);
        }

        [Fact]
        public void Progress_FirstProcessing_OpensAttemptOneWithTheJobsOneScratchDuty_AndItsResendIsNoChange()
        {
            JobItem first = JobValues.Item(1);
            JobSummary job = JobValues.Job("job-1", JobDisposition.Pending, null, null, null, first);

            JobDecision opened = rules.Progress(JobValues.View(Items(first), ImmutableArray.Create(job)), JobValues.Processing(JobValues.Opening("a-1")), null);
            CleanupDuty duty = opened.Proposal.ScratchDuty;
            JobCase after = JobValues.View(Items(first), ImmutableArray.Create(opened.Proposal.Job), cleanup: ImmutableArray.Create(duty));
            JobDecision resend = rules.Progress(after, JobValues.Processing(JobValues.Opening("a-1")), null);
            JobDecision otherLocator = rules.Progress(after, JobValues.Processing(JobValues.Opening("a-2", "a-1"), @"D:\scratch\other"), null);
            JobDecision changedOpening = rules.Progress(after, JobValues.Processing(JobValues.Opening("a-1", null, 777)), null);

            Assert.Equal(JobDecisionKind.Proposed, opened.Kind);
            Assert.Equal(JobDisposition.Processing, opened.Proposal.Job.Disposition);
            AttemptFact latest = opened.Proposal.Job.Attempts.Latest;
            Assert.Equal(1, latest.Number);
            Assert.Equal("a-1", latest.AttemptId);
            Assert.Equal(AttemptState.Open, latest.State);
            Assert.Equal(4242, latest.ProcessId);
            Assert.Equal(CleanupKind.EncoderScratch, duty.Kind);
            Assert.Equal(JobValues.Locator, duty.Locator);
            Assert.Equal("job-1", duty.Job.JobId);
            Assert.False(duty.Done);
            Assert.Equal(ValueDigest.Of(ImmutableArray.Create("exec-1", "cleanup", "EncoderScratch", "job-1")), duty.DutyId);
            Assert.Equal(JobDecisionKind.NoChange, resend.Kind);
            Assert.Equal(1, resend.Proposal.Job.Attempts.Latest.Number);
            AssertRefused(otherLocator, EvidenceRefusal.Conflict);
            AssertRefused(changedOpening, EvidenceRefusal.Conflict);
        }

        [Fact]
        public void Progress_ALaterOpening_FindsItsStatedPredecessorUnclosed_AndRefusesChangedForAnyOtherPredecessor()
        {
            JobItem first = JobValues.Item(1);
            var attempts = new AttemptSummary(1, 0, 2, JobValues.Attempt(1, "a-1"), null);
            JobSummary job = JobValues.Job("job-1", JobDisposition.Processing, attempts, null, null, first);
            var duty = new CleanupDuty("duty-1", CleanupKind.EncoderScratch, JobValues.Ref(), JobValues.Locator, false);
            JobCase view = JobValues.View(Items(first), ImmutableArray.Create(job), cleanup: ImmutableArray.Create(duty));

            JobDecision second = rules.Progress(view, JobValues.Processing(JobValues.Opening("a-2", "a-1", 800)), null);
            JobDecision wrongPredecessor = rules.Progress(view, JobValues.Processing(JobValues.Opening("a-2", "a-0")), null);
            JobDecision noPredecessor = rules.Progress(view, JobValues.Processing(JobValues.Opening("a-2")), null);
            JobCase afterSecond = JobValues.View(Items(first), ImmutableArray.Create(second.Proposal.Job), cleanup: ImmutableArray.Create(duty));
            JobDecision supersededResend = rules.Progress(afterSecond, JobValues.Processing(JobValues.Opening("a-1")), null);

            Assert.Equal(JobDecisionKind.Proposed, second.Kind);
            Assert.Null(second.Proposal.ScratchDuty);
            AttemptSummary next = second.Proposal.Job.Attempts;
            Assert.Equal(2, next.AttemptsOpened);
            Assert.Equal(2, next.Latest.Number);
            Assert.Equal("a-2", next.Latest.AttemptId);
            Assert.Equal(1, next.FoundUnclosedCount);
            Assert.Equal(2, next.DeferralsBeforeFirstAttempt);
            Assert.Equal("a-1", next.LastFoundUnclosed.AttemptId);
            Assert.Equal(AttemptState.FoundUnclosed, next.LastFoundUnclosed.State);
            Assert.Equal(800, next.LastFoundUnclosed.FoundAt.SourceTick);
            Assert.Equal(400, next.LastFoundUnclosed.Opened.SourceTick);
            foreach (JobDecision changed in new[] { wrongPredecessor, noPredecessor, supersededResend })
            {
                AssertRefused(changed, EvidenceRefusal.Conflict);
                Assert.Equal(CandidateRejection.Changed, changed.Rejection);
            }
        }

        [Fact]
        public void Progress_AKeyedDeferral_EndsItsOwnOpenAttemptAsDeferred_AndTheNextOpeningFindsNothingUnclosed()
        {
            JobItem first = JobValues.Item(1);
            var duty = new CleanupDuty("duty-1", CleanupKind.EncoderScratch, JobValues.Ref(), JobValues.Locator, false);
            JobSummary job = JobValues.Job("job-1", JobDisposition.Processing, new AttemptSummary(1, 0, 0, JobValues.Attempt(1, "a-1"), null), null, null, first);
            JobCase view = JobValues.View(Items(first), ImmutableArray.Create(job), cleanup: ImmutableArray.Create(duty));

            JobDecision deferred = rules.Progress(view, JobValues.Deferral(JobValues.Opening("a-1", null, 400)), null);
            JobCase after = JobValues.View(Items(first), ImmutableArray.Create(deferred.Proposal.Job), cleanup: ImmutableArray.Create(duty));
            JobDecision retry = rules.Progress(after, JobValues.Deferral(JobValues.Opening("a-1", null, 400)), null);
            JobDecision otherReason = rules.Progress(after, JobValues.Deferral(JobValues.Opening("a-1", null, 400), PendingReason.CpuBusy), null);
            JobDecision reopened = rules.Progress(after, JobValues.Processing(JobValues.Opening("a-1", null, 400)), null);
            JobDecision namedPredecessor = rules.Progress(after, JobValues.Processing(JobValues.Opening("a-2", "a-1", 900)), null);
            JobDecision next = rules.Progress(after, JobValues.Processing(JobValues.Opening("a-2", null, 900)), null);

            Assert.Equal(JobDecisionKind.Proposed, deferred.Kind);
            JobSummary ended = deferred.Proposal.Job;
            Assert.Equal(JobDisposition.Pending, ended.Disposition);
            Assert.Equal(PendingReason.Paused, ended.Pending);
            Assert.Equal(AttemptState.Deferred, ended.Attempts.Latest.State);
            Assert.Equal("a-1", ended.Attempts.Latest.AttemptId);
            Assert.Equal(400, ended.Attempts.Latest.Opened.SourceTick);
            Assert.Null(ended.Attempts.Latest.FoundAt);
            Assert.Equal(0, ended.Attempts.FoundUnclosedCount);
            Assert.Equal(0, ended.Attempts.DeferralsBeforeFirstAttempt);
            Assert.Equal(1, ended.Attempts.AttemptsOpened);
            Assert.Null(deferred.Proposal.ScratchDuty);
            Assert.Equal(JobDecisionKind.NoChange, retry.Kind);
            AssertRefused(otherReason, EvidenceRefusal.Conflict);
            AssertRefused(reopened, EvidenceRefusal.Conflict);
            AssertRefused(namedPredecessor, EvidenceRefusal.Conflict);
            Assert.Equal(CandidateRejection.Changed, namedPredecessor.Rejection);
            Assert.Equal(JobDecisionKind.Proposed, next.Kind);
            Assert.Equal(2, next.Proposal.Job.Attempts.Latest.Number);
            Assert.Equal(0, next.Proposal.Job.Attempts.FoundUnclosedCount);
            Assert.Null(next.Proposal.Job.Attempts.LastFoundUnclosed);
        }

        [Fact]
        public void Progress_AKeyedDeferral_ClosesOnlyItsExactAttempt_AndAnUnkeyedPendingLeavesAnOpenAttemptToBeFoundUnclosed()
        {
            JobItem first = JobValues.Item(1);
            var duty = new CleanupDuty("duty-1", CleanupKind.EncoderScratch, JobValues.Ref(), JobValues.Locator, false);
            var attempts = new AttemptSummary(2, 1, 0, JobValues.Attempt(2, "a-2"), JobValues.Attempt(1, "a-1", AttemptState.FoundUnclosed));
            JobSummary job = JobValues.Job("job-1", JobDisposition.Processing, attempts, null, null, first);
            JobCase view = JobValues.View(Items(first), ImmutableArray.Create(job), cleanup: ImmutableArray.Create(duty));

            JobDecision olderAttempt = rules.Progress(view, JobValues.Deferral(JobValues.Opening("a-1", null, 400)), null);
            JobDecision unknownAttempt = rules.Progress(view, JobValues.Deferral(JobValues.Opening("a-9", null, 400)), null);
            JobDecision otherFacts = rules.Progress(view, JobValues.Deferral(JobValues.Opening("a-2", "a-1", 401)), null);
            JobDecision unkeyed = rules.Progress(view, JobValues.Pending(PendingReason.CpuBusy), null);
            JobCase afterUnkeyed = JobValues.View(Items(first), ImmutableArray.Create(unkeyed.Proposal.Job), cleanup: ImmutableArray.Create(duty));
            JobDecision opener = rules.Progress(afterUnkeyed, JobValues.Processing(JobValues.Opening("a-3", "a-2", 950)), null);

            AssertRefused(olderAttempt, EvidenceRefusal.Conflict);
            Assert.Equal(CandidateRejection.Changed, olderAttempt.Rejection);
            AssertRefused(unknownAttempt, EvidenceRefusal.Conflict);
            Assert.Equal(CandidateRejection.Changed, unknownAttempt.Rejection);
            AssertRefused(otherFacts, EvidenceRefusal.Conflict);
            Assert.Equal(CandidateRejection.None, otherFacts.Rejection);
            Assert.Equal(AttemptState.Open, unkeyed.Proposal.Job.Attempts.Latest.State);
            Assert.Equal(PendingReason.CpuBusy, unkeyed.Proposal.Job.Pending);
            Assert.Equal(0, unkeyed.Proposal.Job.Attempts.DeferralsBeforeFirstAttempt);
            AttemptSummary found = opener.Proposal.Job.Attempts;
            Assert.Equal(2, found.FoundUnclosedCount);
            Assert.Equal("a-2", found.LastFoundUnclosed.AttemptId);
            Assert.Equal(AttemptState.FoundUnclosed, found.LastFoundUnclosed.State);
        }

        [Fact]
        public void Progress_Irrecoverable_KeepsTheFirstFailure_AndATerminalJobAnswersOnlyItsEqualRetry()
        {
            JobItem first = JobValues.Item(1);
            var attempts = new AttemptSummary(1, 0, 0, JobValues.Attempt(1, "a-1"), null);
            JobSummary job = JobValues.Job("job-1", JobDisposition.Processing, attempts, null, null, first);

            JobDecision withoutFailure = rules.Progress(JobValues.View(Items(first), ImmutableArray.Create(job)), JobValues.Failed(null), null);
            JobDecision failed = rules.Progress(JobValues.View(Items(first), ImmutableArray.Create(job)), JobValues.Failed(JobValues.Failure()), null);
            JobCase terminal = JobValues.View(Items(first), ImmutableArray.Create(failed.Proposal.Job));
            JobDecision retry = rules.Progress(terminal, JobValues.Failed(JobValues.Failure()), null);
            JobDecision other = rules.Progress(terminal, JobValues.Failed(JobValues.Failure("another reason")), null);
            JobDecision pending = rules.Progress(terminal, JobValues.Pending(PendingReason.CpuBusy), null);
            JobDecision completed = rules.Progress(terminal, JobValues.Completed(), JobValues.Mp4());

            AssertRefused(withoutFailure, EvidenceRefusal.Invalid);
            Assert.Equal(JobDisposition.Irrecoverable, failed.Proposal.Job.Disposition);
            Assert.Equal("decoder refused the frames", failed.Proposal.Job.Failure.Reason);
            Assert.Equal(AttemptState.Irrecoverable, failed.Proposal.Job.Attempts.Latest.State);
            Assert.Equal(JobDecisionKind.NoChange, retry.Kind);
            AssertRefused(other, EvidenceRefusal.Conflict);
            AssertRefused(pending, EvidenceRefusal.Conflict);
            AssertRefused(completed, EvidenceRefusal.Conflict);
        }

        [Fact]
        public void Progress_Completed_IssuesTheVerifiedOutputOnlyForTheQualifiedMp4OfTheCandidate_UnderTheJobsScratchDuty()
        {
            JobItem optional = JobValues.Item(1, null, false, false, JobValues.WindowUse("w-1", TriggerClass.ContinuedFailure, EvidenceRequirement.Optional));
            JobSummary pendingJob = JobValues.Job("job-1", JobDisposition.Processing, new AttemptSummary(1, 0, 0, JobValues.Attempt(1, "a-1"), null), null, null, optional);
            JobSummary job = new JobSummary(pendingJob.Job, pendingJob.Producer, TriggerClass.ContinuedFailure, pendingJob.Disposition, pendingJob.Pending, null, null, pendingJob.Windows, pendingJob.Specification, pendingJob.Attempts);
            var duty = new CleanupDuty("duty-1", CleanupKind.EncoderScratch, JobValues.Ref(), JobValues.Locator, false);
            JobCase view = JobValues.View(Items(optional, JobValues.Item(2)), ImmutableArray.Create(job), cleanup: ImmutableArray.Create(duty));
            JobCase withoutDuty = JobValues.View(Items(optional, JobValues.Item(2)), ImmutableArray.Create(job));
            var elsewhere = new CleanupDuty("duty-1", CleanupKind.EncoderScratch, JobValues.Ref(), @"D:\scratch\other", false);
            JobCase otherLocator = JobValues.View(Items(optional, JobValues.Item(2)), ImmutableArray.Create(job), cleanup: ImmutableArray.Create(elsewhere));

            AssertRefused(rules.Progress(withoutDuty, JobValues.Completed(), JobValues.Mp4()), EvidenceRefusal.Conflict);
            AssertRefused(rules.Progress(otherLocator, JobValues.Completed(), JobValues.Mp4()), EvidenceRefusal.Conflict);

            JobDecision unqualified = rules.Progress(view, JobValues.Completed(), null);
            JobDecision otherDigest = rules.Progress(view, JobValues.Completed(), JobValues.Mp4(sha: "dd44"));
            JobDecision otherLength = rules.Progress(view, JobValues.Completed(), JobValues.Mp4(length: 4095));
            JobDecision otherRule = rules.Progress(view, JobValues.Completed(), JobValues.Mp4(ruleId: "mp4-other"));
            JobDecision jpeg = rules.Progress(view, JobValues.Completed(), JobValues.Mp4(kind: RepresentationKind.Jpeg));
            JobDecision completed = rules.Progress(view, JobValues.Completed(), JobValues.Mp4());

            AssertRefused(unqualified, EvidenceRefusal.QualificationRefused);
            AssertRefused(otherDigest, EvidenceRefusal.QualificationRefused);
            Assert.Equal(CandidateRejection.BindingMismatch, otherDigest.Rejection);
            AssertRefused(otherLength, EvidenceRefusal.QualificationRefused);
            AssertRefused(otherRule, EvidenceRefusal.QualificationRefused);
            AssertRefused(jpeg, EvidenceRefusal.QualificationRefused);
            Assert.Equal(JobDecisionKind.Proposed, completed.Kind);
            ItemSummary output = completed.Proposal.Output;
            Assert.Equal("exec-1", output.Item.ExecutionId);
            Assert.Equal("item-3", output.Item.ItemId);
            Assert.Equal(8, output.Item.InventoryRevision);
            Assert.Equal("item-3-r8", output.Item.Generation);
            Assert.Equal(JobValues.OutputLength, output.Item.Length);
            Assert.Equal(JobValues.OutputSha, output.Item.Sha256);
            Assert.Null(output.Producer);
            Assert.Null(output.Occurrence);
            Assert.Equal(1L, output.UseSummary.Count);
            ItemUse use = completed.Proposal.OutputUse;
            Assert.Equal(ItemRole.VideoOutput, use.Role);
            Assert.Equal(EvidenceRequirement.Optional, use.Requirement);
            Assert.Equal(TriggerClass.ContinuedFailure, use.TriggerClass);
            Assert.Equal(JobDisposition.Completed, completed.Proposal.Job.Disposition);
            Assert.Same(output.Item, completed.Proposal.Job.VerifiedOutput);
            Assert.Equal(AttemptState.Completed, completed.Proposal.Job.Attempts.Latest.State);
        }

        // [Constraint] JobRules.Completion: only an Open latest attempt completes; a Deferred one needs a new opening.
        [Fact]
        public void Progress_Completed_IsRefused_WhenTheLatestAttemptWasDeferred_AndAcceptedOnceANewAttemptOpened()
        {
            JobItem first = JobValues.Item(1);
            var duty = new CleanupDuty("duty-1", CleanupKind.EncoderScratch, JobValues.Ref(), JobValues.Locator, false);
            JobSummary deferred = JobValues.Job("job-1", JobDisposition.Pending, new AttemptSummary(1, 0, 0, JobValues.Attempt(1, "a-1", AttemptState.Deferred), null), null, null, first);
            JobSummary reopened = JobValues.Job("job-1", JobDisposition.Processing, new AttemptSummary(2, 0, 0, JobValues.Attempt(2, "a-2"), null), null, null, first);
            JobSummary noAttempt = JobValues.Job("job-1", JobDisposition.Processing, null, null, null, first);

            JobDecision afterDeferral = rules.Progress(JobValues.View(Items(first), ImmutableArray.Create(deferred), cleanup: ImmutableArray.Create(duty)), JobValues.Completed(), JobValues.Mp4());
            JobDecision withoutAttempt = rules.Progress(JobValues.View(Items(first), ImmutableArray.Create(noAttempt), cleanup: ImmutableArray.Create(duty)), JobValues.Completed(), JobValues.Mp4());
            JobDecision afterReopening = rules.Progress(JobValues.View(Items(first), ImmutableArray.Create(reopened), cleanup: ImmutableArray.Create(duty)), JobValues.Completed(), JobValues.Mp4());

            AssertRefused(afterDeferral, EvidenceRefusal.Conflict);
            Assert.Equal(CandidateRejection.None, afterDeferral.Rejection);
            AssertRefused(withoutAttempt, EvidenceRefusal.Conflict);
            Assert.Equal(JobDecisionKind.Proposed, afterReopening.Kind);
            Assert.Equal(AttemptState.Completed, afterReopening.Proposal.Job.Attempts.Latest.State);
            Assert.Equal("a-2", afterReopening.Proposal.Job.Attempts.Latest.AttemptId);
        }

        [Fact]
        public void Progress_OnACompletedJob_TheEqualCandidateIsNoChangeWithoutQualification_AndAnotherIsConflict()
        {
            JobItem first = JobValues.Item(1);
            EvidenceReference output = new EvidenceReference("exec-1", "item-2", 8, "item-2-r8", JobValues.OutputLength, JobValues.OutputSha);
            JobCase view = JobValues.View(Items(first), ImmutableArray.Create(JobValues.Job("job-1", JobDisposition.Completed, null, output, null, first)));

            JobDecision retry = rules.Progress(view, JobValues.Completed(), null);
            JobDecision other = rules.Progress(view, JobValues.Completed(sha: "dd44"), JobValues.Mp4(sha: "dd44"));

            Assert.Equal(JobDecisionKind.NoChange, retry.Kind);
            Assert.Same(output, retry.Proposal.Job.VerifiedOutput);
            AssertRefused(other, EvidenceRefusal.Conflict);
        }

        [Fact]
        public void Progress_RefusesAnUnknownJobOrAnotherReferenceToIt()
        {
            JobItem first = JobValues.Item(1);
            JobCase view = JobValues.View(Items(first), ImmutableArray.Create(JobValues.Job("job-1", JobDisposition.Pending, null, null, null, first)));
            var otherRevision = new ProgressRequest(null, new JobRef(JobValues.ExecutionId, "job-1", "trigger-1", 6), ProgressKind.Pending, PendingReason.CpuBusy, null, null, null, null,
                default(Mega.SharedPrimitives.Calculates_MonotonicCuts.MonotonicCut));

            AssertRefused(rules.Progress(view, JobValues.Pending(PendingReason.CpuBusy, "job-9"), null), EvidenceRefusal.Invalid);
            AssertRefused(rules.Progress(view, otherRevision, null), EvidenceRefusal.Conflict);
        }

        [Fact]
        public void Accept_UsesTheCompleteQualifiedJobCount_AndUnknownIsNotAnEmptyBacklog()
        {
            IJobRules actual = new JobRules();
            JobItem item = JobValues.Item(1);
            JobRequest request = JobValues.Request("job-1", JobValues.Window("w-1", item));
            JobView input = JobValues.View(Items(item)).Input(request, null);
            var full = new JobView(input.ExecutionId, input.Revision, input.Items, input.Producers, input.Jobs,
                input.Gaps, false, input.Cleanup, 16, 100, false, input.FrameUses);
            var unknown = new JobView(input.ExecutionId, input.Revision, input.Items, input.Producers, input.Jobs,
                input.Gaps, false, input.Cleanup, null, 100, false, input.FrameUses);
            var available = new JobView(input.ExecutionId, input.Revision, input.Items, input.Producers, input.Jobs,
                input.Gaps, false, input.Cleanup, 15, 100, false, input.FrameUses);

            AssertRefused(actual.Accept(full, JobValues.Terms(), request), EvidenceRefusal.OverBound);
            AssertRefused(actual.Accept(unknown, JobValues.Terms(), request), EvidenceRefusal.Invalid);
            JobDecision accepted = actual.Accept(available, JobValues.Terms(), request);
            Assert.Equal(JobDecisionKind.Proposed, accepted.Kind);
            Assert.Equal("job-1", accepted.Proposal.Job.Job.JobId);
            Assert.Same(item.Item, accepted.Proposal.Job.Windows[0].Frames[0].Item);
        }

        [Fact]
        public void Accept_RequiresTheExactQualifiedFrameParent_AndTheExactWindowFactStillAdmits()
        {
            IJobRules actual = new JobRules();
            JobItem item = JobValues.Item(1);
            JobRequest request = JobValues.Request("job-1", JobValues.Window("w-1", item));
            JobView input = JobValues.View(Items(item)).Input(request, null);
            var alias = new EvidenceReference(item.Item.ExecutionId, item.Item.ItemId, item.Item.InventoryRevision + 1,
                item.Item.Generation, item.Item.Length, item.Item.Sha256);
            var wrong = new JobView(input.ExecutionId, input.Revision, input.Items, input.Producers, input.Jobs,
                input.Gaps, false, input.Cleanup, 0, 1, false,
                ImmutableArray.Create(new JobFrameUseFacts(alias, "w-1", item.Uses[0])));
            var incomplete = new JobView(input.ExecutionId, input.Revision, input.Items, input.Producers, input.Jobs,
                input.Gaps, false, input.Cleanup, 0, 1, false, default(ImmutableArray<JobFrameUseFacts>));

            AssertRefused(actual.Accept(wrong, JobValues.Terms(), request), EvidenceRefusal.Invalid);
            AssertRefused(actual.Accept(incomplete, JobValues.Terms(), request), EvidenceRefusal.Invalid);
            Assert.Equal(JobDecisionKind.Proposed, actual.Accept(input, JobValues.Terms(), request).Kind);
        }

        [Fact]
        public void Progress_UsesTheCompleteItemOrdinalAndOriginalFrozenRequirement_AndUnknownOrOverflowDoesNotComplete()
        {
            IJobRules actual = new JobRules();
            JobItem item = JobValues.Item(1, null, false, false,
                JobValues.WindowUse("w-1", TriggerClass.ContinuedFailure, EvidenceRequirement.Optional));
            JobSummary seed = JobValues.Job("job-1", JobDisposition.Processing,
                new AttemptSummary(1, 0, 0, JobValues.Attempt(1, "a-1"), null), null, null, item);
            var job = new JobSummary(seed.Job, seed.Producer, TriggerClass.ContinuedFailure, seed.Disposition,
                seed.Pending, null, null, seed.Windows, seed.Specification, seed.Attempts);
            var duty = new CleanupDuty("duty-1", CleanupKind.EncoderScratch, job.Job, JobValues.Locator, false);
            JobView input = JobValues.View(Items(item), ImmutableArray.Create(job), cleanup: ImmutableArray.Create(duty)).Input(null, job.Job);
            var sparse = new JobView(input.ExecutionId, input.Revision, input.Items, input.Producers, input.Jobs,
                input.Gaps, false, input.Cleanup, 1, 100, false, input.FrameUses);
            var unknown = new JobView(input.ExecutionId, input.Revision, input.Items, input.Producers, input.Jobs,
                input.Gaps, false, input.Cleanup, 1, null, false, input.FrameUses);
            var overflow = new JobView(input.ExecutionId, input.Revision, input.Items, input.Producers, input.Jobs,
                input.Gaps, false, input.Cleanup, 1, long.MaxValue, false, input.FrameUses);

            AssertRefused(actual.Progress(unknown, JobValues.Completed(), JobValues.Mp4()), EvidenceRefusal.Invalid);
            AssertRefused(actual.Progress(overflow, JobValues.Completed(), JobValues.Mp4()), EvidenceRefusal.Invalid);
            JobDecision completed = actual.Progress(sparse, JobValues.Completed(), JobValues.Mp4());
            Assert.Equal(JobDecisionKind.Proposed, completed.Kind);
            Assert.Equal("item-101", completed.Proposal.Output.Item.ItemId);
            Assert.Equal("item-101-r8", completed.Proposal.Output.Item.Generation);
            Assert.Equal(EvidenceRequirement.Optional, completed.Proposal.OutputUse.Requirement);
            Assert.Equal(TriggerClass.ContinuedFailure, completed.Proposal.OutputUse.TriggerClass);
            Assert.Equal(1L, completed.Proposal.Output.UseSummary.Count);
            Assert.Equal(AttemptState.Completed, completed.Proposal.Job.Attempts.Latest.State);
        }

        [Fact]
        public void Progress_RefusesAnUnrepresentableUnkeyedDeferral_WhileEqualRetryProcessingAndTheAdjacentCountProgress()
        {
            IJobRules actual = new JobRules();
            JobSummary seed = JobValues.Job("job-1", JobDisposition.Pending,
                new AttemptSummary(0, 0, int.MaxValue, null, null));
            var paused = new JobSummary(seed.Job, seed.Producer, seed.TriggerClass, JobDisposition.Pending,
                PendingReason.Paused, null, null, seed.Windows, seed.Specification, seed.Attempts);
            JobView full = JobValues.View(Items(), ImmutableArray.Create(paused)).Input(null, paused.Job);

            AssertRefused(actual.Progress(full, JobValues.Pending(PendingReason.CpuBusy), null), EvidenceRefusal.Invalid);
            JobDecision same = actual.Progress(full, JobValues.Pending(PendingReason.Paused), null);
            Assert.Equal(JobDecisionKind.NoChange, same.Kind);
            Assert.Same(paused, same.Proposal.Job);
            Assert.Equal(int.MaxValue, same.Proposal.Job.Attempts.DeferralsBeforeFirstAttempt);

            JobDecision processing = actual.Progress(full, JobValues.Processing(JobValues.Opening("a-1")), null);
            Assert.Equal(JobDecisionKind.Proposed, processing.Kind);
            Assert.Equal(JobDisposition.Processing, processing.Proposal.Job.Disposition);
            Assert.Equal(1, processing.Proposal.Job.Attempts.AttemptsOpened);
            Assert.Equal(int.MaxValue, processing.Proposal.Job.Attempts.DeferralsBeforeFirstAttempt);

            var adjacent = new JobSummary(seed.Job, seed.Producer, seed.TriggerClass, JobDisposition.Pending,
                PendingReason.Paused, null, null, seed.Windows, seed.Specification,
                new AttemptSummary(0, 0, int.MaxValue - 1, null, null));
            JobView available = JobValues.View(Items(), ImmutableArray.Create(adjacent)).Input(null, adjacent.Job);
            JobDecision last = actual.Progress(available, JobValues.Pending(PendingReason.CpuBusy), null);
            Assert.Equal(JobDecisionKind.Proposed, last.Kind);
            Assert.Equal(PendingReason.CpuBusy, last.Proposal.Job.Pending);
            Assert.Equal(int.MaxValue, last.Proposal.Job.Attempts.DeferralsBeforeFirstAttempt);
            JobView again = JobValues.View(Items(), ImmutableArray.Create(last.Proposal.Job)).Input(null, last.Proposal.Job.Job);
            Assert.Equal(JobDecisionKind.NoChange, actual.Progress(again, JobValues.Pending(PendingReason.CpuBusy), null).Kind);
        }
    }
}
