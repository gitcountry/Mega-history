// ◆ EncodeJobSlot on literal jobs: claims, exact job keys, holding and release, retirement, the attempt's previous
//   sample and its attempt ordinals.
using System;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Admits_EncodingByHostCapacity;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Xunit;

namespace Mega.Tests.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    public sealed class EncodeJobSlotUnitTest
    {
        // [Constraint] Free reserves the slot and marks the call acting; the same job is InCall while that call acts
        //   and SameJob once it left; any other job is OtherJob; after Release the next job is Free.
        [Fact]
        public void Claim_FreeReserves_SameJobOnlyAfterTheActingCallLeft_OtherJobsWait_ReleaseFreesIt()
        {
            var slot = new EncodeJobSlot();
            JobRef a = Job("exec-a", "job-1", 7);
            Assert.Equal(SlotClaim.Free, slot.Claim(a));
            Assert.Equal(SlotClaim.InCall, slot.Claim(Job("exec-a", "job-1", 7)));
            Assert.Equal(SlotClaim.OtherJob, slot.Claim(Job("exec-b", "job-1", 7)));
            slot.Leave(a);
            Assert.Equal(SlotClaim.SameJob, slot.Claim(Job("exec-a", "job-1", 7)));
            Assert.Equal(SlotClaim.InCall, slot.Claim(a));
            slot.Release(Job("exec-b", "job-1", 7));
            Assert.Equal(SlotClaim.OtherJob, slot.Claim(Job("exec-b", "job-1", 7)));
            slot.Release(a);
            Assert.Equal(SlotClaim.Free, slot.Claim(Job("exec-b", "job-1", 7)));
        }

        // [Constraint] The key is the exact JobRef: another execution, a letter-case variant of the execution, another
        //   trigger or accepted revision is another job, never the held one.
        [Fact]
        public void Keys_AreTheExactJobRef_NotTheLocalJobId()
        {
            var slot = new EncodeJobSlot();
            Assert.Equal(SlotClaim.Free, slot.Claim(Job("exec-a", "job-1", 7)));
            slot.Leave(Job("exec-a", "job-1", 7));
            Assert.Equal(SlotClaim.OtherJob, slot.Claim(Job("EXEC-A", "job-1", 7)));
            Assert.Equal(SlotClaim.OtherJob, slot.Claim(Job("exec-a", "job-1", 8)));
            Assert.Equal(SlotClaim.OtherJob, slot.Claim(new JobRef("exec-a", "job-1", "other-trigger", 7)));
            Assert.Equal(SlotClaim.SameJob, slot.Claim(Job("exec-a", "job-1", 7)));
        }

        // [Constraint] What is held answers only for the held job: exclusion, session (null until Begin returned one),
        //   last answer and abandonment reason; Release clears them; the previous sample and attempt ordinals outlive
        //   every job.
        [Fact]
        public void HeldFacts_AnswerOnlyForTheHeldJob_ReleaseClearsThem_SampleAndOrdinalsPersist()
        {
            var slot = new EncodeJobSlot();
            JobRef a = Job("exec-a", "job-1", 7);
            JobRef b = Job("exec-b", "job-1", 7);
            var exclusion = new ExclusionAnswer(ExclusionStatus.Held, "scope");
            MachineSample sample = Sample();
            Assert.Null(slot.Previous());
            slot.Sampled(sample);
            slot.Sampled(null);
            Assert.Equal(SlotClaim.Free, slot.Claim(a));
            slot.Hold(a, exclusion, null, null);
            slot.Hold(b, new ExclusionAnswer(ExclusionStatus.Held, "other"), null, null);
            slot.Note(a, EncodeStatus.Unfinished);
            slot.Abandoning(a, PendingReason.Paused);
            Assert.Same(exclusion, slot.HeldExclusion(a));
            Assert.Null(slot.HeldExclusion(b));
            Assert.Null(slot.HeldSession(a));
            Assert.Equal(EncodeStatus.Unfinished, slot.LastAnswer(a));
            Assert.Null(slot.LastAnswer(b));
            Assert.Equal(PendingReason.Paused, slot.AbandonReason(a));
            Assert.Equal(PendingReason.None, slot.AbandonReason(b));
            Assert.Equal(1, slot.NextAttempt());
            slot.Release(a);
            Assert.Null(slot.HeldExclusion(a));
            Assert.Null(slot.LastAnswer(a));
            Assert.Same(sample, slot.Previous());
            Assert.Equal(2, slot.NextAttempt());
        }

        // [Constraint] After Retire every claim is Retiring, the held job's facts stay as they were.
        [Fact]
        public void Retire_RefusesEveryLaterClaim_AndKeepsTheHeldJob()
        {
            var slot = new EncodeJobSlot();
            JobRef a = Job("exec-a", "job-1", 7);
            var exclusion = new ExclusionAnswer(ExclusionStatus.Held, "scope");
            slot.Claim(a);
            slot.Hold(a, exclusion, null, null);
            slot.Leave(a);
            slot.Retire();
            Assert.Equal(SlotClaim.Retiring, slot.Claim(a));
            Assert.Equal(SlotClaim.Retiring, slot.Claim(Job("exec-b", "job-2", 1)));
            Assert.Same(exclusion, slot.HeldExclusion(a));
        }

        private static JobRef Job(string executionId, string jobId, long revision)
        {
            return new JobRef(executionId, jobId, "trigger-" + jobId, revision);
        }

        private static MachineSample Sample()
        {
            var observed = new ObservationTime("mega-clock-slot", false, 0, 1, Disposition.Unavailable, default(DateTimeOffset), default(DateTimeOffset), TimeShape.Point, TimeSpan.FromTicks(1));
            var unavailable = new Measured<long>(Disposition.Unavailable, 0);
            return new MachineSample(new Measured<double>(Disposition.Unavailable, 0), new Measured<TimeSpan>(Disposition.Unavailable, TimeSpan.Zero), new Measured<TimeSpan>(Disposition.Unavailable, TimeSpan.Zero), unavailable, unavailable, unavailable, ImmutableArray<OwnProcessSample>.Empty, observed);
        }
    }
}
