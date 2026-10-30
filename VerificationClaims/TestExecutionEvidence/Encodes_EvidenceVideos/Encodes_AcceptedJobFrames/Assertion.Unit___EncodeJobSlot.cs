// ◆ EncodeJobSlot on literal jobs: claims, exact job keys, holding and release, retirement, the attempt's previous
//   sample, its attempt ordinals and the hand-off of a job between the slot and the settlement custody.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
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

        // [Constraint] Execution spelling aliases are the same job. Another execution, job, trigger or accepted
        //   revision stays a different job; claiming the alias must leave the acting call before another claim.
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

        // [Constraint] What is held answers only for the held job: exclusion, session (null until Begin returned one),
        //   last answer and abandonment reason; Release clears them; the previous sample and attempt ordinals outlive
        //   every job.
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

        // [Constraint] After Retire every claim is Retiring, the held job's facts stay as they were.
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

        // [Constraint] A job handed to settlement custody (Hand) is never Free for the next call, whatever else happens
        //   to the settlement: while the handing call settles it, and while it is owed and unclaimed, it is InCall for
        //   a second call (Busy to the caller); the first call that asks after it is owed claims it (Settle, with that
        //   settlement) and later ones are InCall until EndCall; Reclaim moves it back to the slot, where it is held
        //   acting (InCall) and then SameJob once the acting call left; another job is unaffected; after Retire
        //   everything is Retiring.
        [Fact]
        public void Enter_AJobInCustody_IsNeverFree_OneCallSettlesIt_AndReclaimMovesItBack()
        {
            var slot = EncoderMemorySetup.Custody(AttemptParts.ScratchRoot);
            JobRef a = Job("exec-a", "job-1", 7);
            var exclusion = new ExclusionAnswer(ExclusionStatus.Held, "scope");
            OwedSettlement owed;
            Assert.Equal(SlotClaim.Free, slot.Enter(a, Binding(a), out owed));
            Assert.Null(owed);
            Hold(slot, a, exclusion, Encode(a), null);
            OwedSettlement settlement = Settlement(a);
            Assert.Same(exclusion, slot.Hand(a, settlement));
            Assert.Equal(SlotClaim.InCall, slot.Enter(a, Binding(a), out owed));
            Assert.Null(owed);
            Assert.Null(slot.HeldExclusion(a));
            slot.Owe(settlement);
            slot.EndCall(settlement.Job);
            Assert.Equal(SlotClaim.Settle, slot.Enter(a, Binding(a), out owed));
            Assert.Same(settlement, owed);
            Assert.Equal(SlotClaim.InCall, slot.Enter(a, Binding(a), out owed));
            Assert.Null(owed);
            slot.EndCall(a);
            Assert.Equal(SlotClaim.Settle, slot.Enter(a, Binding(a), out owed));
            Assert.False(slot.Reclaim(Job("exec-b", "job-1", 7), exclusion));
            Assert.True(slot.Reclaim(a, exclusion));
            Assert.Equal(SlotClaim.InCall, slot.Enter(a, Binding(a), out owed));
            Assert.Same(exclusion, slot.HeldExclusion(a));
            slot.EndCall(a);
            Assert.Equal(SlotClaim.SameJob, slot.Enter(a, Binding(a), out owed));
            Assert.Null(owed);
            slot.Retire();
            Assert.Equal(SlotClaim.Retiring, slot.Enter(a, Binding(a), out owed));
        }

        // [Constraint] The split hand-off, driven in the bad order directly: a caller that looked while the slot held the
        //   job (nothing in custody), and claims only after the job was handed to custody (Hand), is answered InCall
        //   and never Free while the handing call acts. After that call ends, Enter takes the owed settlement
        //   (Settle), excluding another call (InCall). It is Free only after Settled AND that caller's EndCall.
        [Fact]
        public void Claim_AfterTheJobWasHandedToCustody_IsInCallNotFree_UntilTheSettlementIsSettled()
        {
            var slot = EncoderMemorySetup.Custody(AttemptParts.ScratchRoot);
            JobRef a = Job("exec-a", "job-1", 7);
            OwedSettlement owed;
            Assert.Equal(SlotClaim.Free, slot.Enter(a, Binding(a), out owed));
            Hold(slot, a, new ExclusionAnswer(ExclusionStatus.Held, "scope"), Encode(a), null);
            OwedSettlement settlement = Settlement(a);
            slot.Hand(a, settlement);
            Assert.Equal(SlotClaim.InCall, slot.Enter(a, Binding(a), out owed));
            slot.Owe(settlement);
            slot.EndCall(settlement.Job);
            Assert.Equal(SlotClaim.Settle, slot.Enter(a, Binding(a), out owed));
            Assert.Same(settlement, owed);
            Assert.Equal(SlotClaim.InCall, slot.Enter(a, Binding(a), out owed));
            Assert.Null(owed);
            JobRef other = Job("exec-b", "job-1", 7);
            Assert.Equal(SlotClaim.Free, slot.Enter(other, Binding(other), out owed));
            slot.Release(Job("exec-b", "job-1", 7));
            slot.EndCall(Job("exec-b", "job-1", 7));
            slot.Settled(a);
            Assert.Equal(SlotClaim.InCall, slot.Enter(a, Binding(a), out owed));
            slot.EndCall(a);
            Assert.Equal(SlotClaim.Free, slot.Enter(a, Binding(a), out owed));
        }

        // [Constraint] The hand-off is never seen half done: while one thread moves a job back and forth between the
        //   slot and the custody (Hand, Reclaim), others asking about that job in a tight loop never get Free (the
        //   job neither held nor owed), SameJob or Settle, only InCall.
        [Fact]
        public void Enter_WhileAJobIsHandedBackAndForth_NeverFindsItUnclaimed()
        {
            var slot = EncoderMemorySetup.Custody(AttemptParts.ScratchRoot);
            JobRef a = Job("exec-a", "job-1", 7);
            ExecutionBinding binding = Binding(a);
            var exclusion = new ExclusionAnswer(ExclusionStatus.Held, "scope");
            OwedSettlement owed;
            Assert.Equal(SlotClaim.Free, slot.Enter(a, Binding(a), out owed));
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
                        if (slot.Enter(a, binding, out ignored) != SlotClaim.InCall) Interlocked.Increment(ref unclaimed);
                });
                askers[t].Start();
            }
            while (Volatile.Read(ref asking) < askers.Length) Thread.Yield();
            try
            {
                for (int i = 0; i < 1000000; i++)
                {
                    slot.Hand(a, settlement);
                    slot.Reclaim(a, exclusion);
                }
            }
            finally
            {
                Volatile.Write(ref finished, 1);
                foreach (Thread asker in askers) asker.Join();
            }
            Assert.Equal(0, Volatile.Read(ref unclaimed));
        }

        private static EncodeJob Encode(JobRef job)
        {
            return new EncodeJob(Binding(job), job, default(ImmutableArray<JobWindow>), null, null, "locator-" + job.JobId);
        }

        // Each direct State course explicitly models the caller's preparation and outer finally.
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
            return slot.Enter(job, Binding(job), out owed);
        }

        private static ExecutionBinding Binding(JobRef job) { return AttemptParts.Grant(job.ExecutionId).Binding; }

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
