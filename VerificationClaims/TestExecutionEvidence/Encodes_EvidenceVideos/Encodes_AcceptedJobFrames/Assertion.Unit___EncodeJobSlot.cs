//◆ EncodeJobSlot on literal jobs: claims, exact job keys, holding and release, retirement, the attempt's previous
//◆  sample, its attempt ordinals and the hand-off of a job between the slot and the settlement custody.
using System;
using System.Collections.Immutable;
using System.Threading;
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
        [Fact]
        public void Claim_FreeReserves_SameJobOnlyAfterTheActingCallLeft_OtherJobsWait_ReleaseFreesIt()
        {
            var slot = EncoderMemorySetup.Custody(AttemptParts.ScratchRoot);
            JobRef a = Job("exec-a", "job-1", 7);
            Assert.Equal(SlotClaim.Free, Claim(slot, a));
            Assert.Equal(SlotClaim.InCall, Claim(slot, Job("exec-a", "job-1", 7)));
            Assert.Equal(SlotClaim.OtherJob, Claim(slot, Job("exec-b", "job-1", 7)));
            slot.EndCall(a);
            Assert.Equal(SlotClaim.SameJob, Claim(slot, Job("exec-a", "job-1", 7)));
            Assert.Equal(SlotClaim.InCall, Claim(slot, a));
            slot.Release(Job("exec-b", "job-1", 7));
            slot.EndCall(Job("exec-b", "job-1", 7));
            Assert.Equal(SlotClaim.OtherJob, Claim(slot, Job("exec-b", "job-1", 7)));
            slot.Release(a);
            slot.EndCall(a);
            Assert.Equal(SlotClaim.Free, Claim(slot, Job("exec-b", "job-1", 7)));
        }

        [Fact]
        public void Keys_FoldOnlyExecutionSpelling_AndKeepOtherJobFieldsExact()
        {
            var slot = EncoderMemorySetup.Custody(AttemptParts.ScratchRoot);
            Assert.Equal(SlotClaim.Free, Claim(slot, Job("exec-a", "job-1", 7)));
            slot.EndCall(Job("exec-a", "job-1", 7));
            Assert.Equal(SlotClaim.SameJob, Claim(slot, Job("EXEC-A", "job-1", 7)));
            slot.EndCall(Job("EXEC-A", "job-1", 7));
            Assert.Equal(SlotClaim.OtherJob, Claim(slot, Job("exec-b", "job-1", 7)));
            Assert.Equal(SlotClaim.OtherJob, Claim(slot, new JobRef("exec-a", "JOB-1", "trigger-job-1", 7)));
            Assert.Equal(SlotClaim.OtherJob, Claim(slot, Job("exec-a", "job-1", 8)));
            Assert.Equal(SlotClaim.OtherJob, Claim(slot, new JobRef("exec-a", "job-1", "other-trigger", 7)));
            Assert.Equal(SlotClaim.OtherJob, Claim(slot, new JobRef("exec-a", "job-1", "TRIGGER-JOB-1", 7)));
            Assert.Equal(SlotClaim.SameJob, Claim(slot, Job("exec-a", "job-1", 7)));
        }

        [Fact]
        public void HeldFacts_AnswerOnlyForTheHeldJob_ReleaseClearsThem_SampleAndOrdinalsPersist()
        {
            var slot = EncoderMemorySetup.Custody(AttemptParts.ScratchRoot);
            JobRef a = Job("exec-a", "job-1", 7);
            JobRef b = Job("exec-b", "job-1", 7);
            var exclusion = new ExclusionAnswer(ExclusionStatus.Held, "scope");
            MachineSample sample = Sample();
            Assert.Null(slot.Previous());
            slot.Sampled(sample);
            slot.Sampled(null);
            Assert.Equal(SlotClaim.Free, Claim(slot, a));
            Hold(slot, a, exclusion, null, null);
            Hold(slot, b, new ExclusionAnswer(ExclusionStatus.Held, "other"), null, null);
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
            slot.EndCall(a);
            Assert.Null(slot.HeldExclusion(a));
            Assert.Null(slot.LastAnswer(a));
            Assert.Same(sample, slot.Previous());
            Assert.Equal(2, slot.NextAttempt());
        }

        [Fact]
        public void Retire_RefusesEveryLaterClaim_AndKeepsTheHeldJob()
        {
            var slot = EncoderMemorySetup.Custody(AttemptParts.ScratchRoot);
            JobRef a = Job("exec-a", "job-1", 7);
            var exclusion = new ExclusionAnswer(ExclusionStatus.Held, "scope");
            Claim(slot, a);
            Hold(slot, a, exclusion, null, null);
            slot.EndCall(a);
            slot.Retire();
            Assert.Equal(SlotClaim.Retiring, Claim(slot, a));
            Assert.Equal(SlotClaim.Retiring, Claim(slot, Job("exec-b", "job-2", 1)));
            Assert.Same(exclusion, slot.HeldExclusion(a));
        }

        [Fact]
        public void Enter_AJobInCustody_IsNeverFree_OneCallSettlesIt_AndReclaimMovesItBack()
        {
            var slot = EncoderMemorySetup.Custody(AttemptParts.ScratchRoot);
            JobRef a = Job("exec-a", "job-1", 7);
            var exclusion = new ExclusionAnswer(ExclusionStatus.Held, "scope");
            OwedSettlement owed;
            Assert.Equal(SlotClaim.Free, slot.Enter(a, null, out owed));
            Assert.Null(owed);
            Hold(slot, a, exclusion, Encode(a), null);
            OwedSettlement settlement = Settlement(a);
            Assert.Same(exclusion, slot.Hand(a, settlement));
            Assert.Equal(SlotClaim.InCall, slot.Enter(a, null, out owed));
            Assert.Null(owed);
            Assert.Null(slot.HeldExclusion(a));
            slot.Owe(settlement);
            slot.EndCall(settlement.Job);
            Assert.Equal(SlotClaim.Settle, slot.Enter(a, null, out owed));
            Assert.Same(settlement, owed);
            Assert.Equal(SlotClaim.InCall, slot.Enter(a, null, out owed));
            Assert.Null(owed);
            slot.EndCall(a);
            Assert.Equal(SlotClaim.Settle, slot.Enter(a, null, out owed));
            Assert.False(slot.Reclaim(Job("exec-b", "job-1", 7), exclusion));
            Assert.True(slot.Reclaim(a, exclusion));
            Assert.Equal(SlotClaim.InCall, slot.Enter(a, null, out owed));
            Assert.Same(exclusion, slot.HeldExclusion(a));
            slot.EndCall(a);
            Assert.Equal(SlotClaim.SameJob, slot.Enter(a, null, out owed));
            Assert.Null(owed);
            slot.Retire();
            Assert.Equal(SlotClaim.Retiring, slot.Enter(a, null, out owed));
        }

        //◇ Driven in the bad order directly: the caller looked while the slot held the job and claims only after it
        //◇  was handed to custody.
        [Fact]
        public void Claim_AfterTheJobWasHandedToCustody_IsInCallNotFree_UntilTheSettlementIsSettled()
        {
            var slot = EncoderMemorySetup.Custody(AttemptParts.ScratchRoot);
            JobRef a = Job("exec-a", "job-1", 7);
            OwedSettlement owed;
            Assert.Equal(SlotClaim.Free, slot.Enter(a, null, out owed));
            Hold(slot, a, new ExclusionAnswer(ExclusionStatus.Held, "scope"), Encode(a), null);
            OwedSettlement settlement = Settlement(a);
            slot.Hand(a, settlement);
            Assert.Equal(SlotClaim.InCall, slot.Claim(a));
            slot.Owe(settlement);
            slot.EndCall(settlement.Job);
            Assert.Equal(SlotClaim.InCall, slot.Claim(a));
            Assert.Equal(SlotClaim.Free, slot.Claim(Job("exec-b", "job-1", 7)));
            slot.Release(Job("exec-b", "job-1", 7));
            slot.EndCall(Job("exec-b", "job-1", 7));
            slot.DropCustody(a);
            slot.EndCall(a);
            Assert.Equal(SlotClaim.Free, slot.Claim(a));
        }

        //◇ Other threads ask about the job in a tight loop while one thread moves it between the slot and the custody,
        //◇  so a half-done hand-off would be seen.
        [Fact]
        public void Enter_WhileAJobIsHandedBackAndForth_NeverFindsItUnclaimed()
        {
            var slot = EncoderMemorySetup.Custody(AttemptParts.ScratchRoot);
            JobRef a = Job("exec-a", "job-1", 7);
            var exclusion = new ExclusionAnswer(ExclusionStatus.Held, "scope");
            OwedSettlement owed;
            Assert.Equal(SlotClaim.Free, slot.Enter(a, null, out owed));
            Hold(slot, a, exclusion, Encode(a), null);
            OwedSettlement settlement = Settlement(a);
            int finished = 0;
            int unclaimed = 0;
            int asking = 0;
            var askers = new Thread[3];
            for (int t = 0; t < askers.Length; t++)
            {
                askers[t] = new Thread(() =>
                {
                    OwedSettlement ignored;
                    Interlocked.Increment(ref asking);
                    while (Volatile.Read(ref finished) == 0)
                        if (slot.Enter(a, null, out ignored) != SlotClaim.InCall) Interlocked.Increment(ref unclaimed);
                });
                askers[t].Start();
            }
            while (Volatile.Read(ref asking) < askers.Length) Thread.Yield();
            for (int i = 0; i < 1000000; i++)
            {
                slot.Hand(a, settlement);
                slot.Reclaim(a, exclusion);
            }
            Volatile.Write(ref finished, 1);
            foreach (Thread asker in askers) asker.Join();
            Assert.Equal(0, Volatile.Read(ref unclaimed));
        }

        private static EncodeJob Encode(JobRef job)
        {
            return new EncodeJob(null, job, default(ImmutableArray<JobWindow>), null, null, "locator-" + job.JobId);
        }

        //◇ Each direct State course explicitly models the caller's preparation and outer finally.
        private static void Hold(EncodeJobSlot slot, JobRef job, ExclusionAnswer exclusion, EncodeJob encode, IEncodeSession session)
        {
            if (encode != null) Assert.True(slot.Prepare(job, encode));
            slot.Hold(job, exclusion, encode, session);
        }

        private static OwedSettlement Settlement(JobRef job)
        {
            return new OwedSettlement(Encode(job), SettlementPhase.Unverified, null, null, null);
        }

        private static SlotClaim Claim(EncodeJobSlot slot, JobRef job)
        {
            OwedSettlement owed;
            return slot.Enter(job, null, out owed);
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
