// ◆ Closed job values for the codec cases: one accepted job with a window, its Missing extent, a frozen specification
//   and bounded attempt facts, in the state a given attempt outcome leaves.
using System;
using System.Collections.Immutable;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.Tests.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    internal static class JobSpecimen
    {
        internal static AttemptFact Attempt(int number, string attemptId, AttemptState state, long opened, long? foundAt = null)
        {
            return new AttemptFact(number, attemptId, 4242, new DateTimeOffset(2026, 10, 24, 11, 0, 0, TimeSpan.Zero), InventorySpecimen.Time(opened), state,
                foundAt.HasValue ? InventorySpecimen.Time(foundAt.Value) : null);
        }

        // [Constraint] two attempts opened: a-1 found unclosed by a-2's opening at tick 800, a-2 latest in `latest`;
        //   one deferral before the first attempt.
        internal static JobSummary Job(AttemptState latest, JobDisposition disposition = JobDisposition.Processing, PendingReason pending = PendingReason.None)
        {
            var occurrence = new SourceOccurrence("frame-1", new ObservedSession("s-1", 1), InventorySpecimen.Time(10), false, new ContentBinding(100, "aa11"));
            var frame = new JobFrame(new EvidenceReference("exec-1", "item-1", 1, "item-1-r1", 100, "aa11"), occurrence);
            var window = new JobWindow("w-1", InventorySpecimen.Time(0), InventorySpecimen.Time(1000), true, ImmutableArray.Create(frame), ImmutableArray.Create(InventorySpecimen.Gap("gap-w")));
            var attempts = new AttemptSummary(2, 1, 1, Attempt(2, "a-2", latest, 800), Attempt(1, "a-1", AttemptState.FoundUnclosed, 400, 800));
            return new JobSummary(new JobRef("exec-1", "job-1", "trigger-1", 2), InventorySpecimen.Producer(), TriggerClass.BlockingFailure, disposition, pending, null, null,
                ImmutableArray.Create(window), new VideoSpecification(960, 600, 4, 700000, 100663296, 60, 11796480, 16), attempts);
        }

        internal static InventoryDelta Delta(JobSummary job)
        {
            return new InventoryDelta(InventorySpecimen.None<ProducerSummary>(), InventorySpecimen.None<ItemSummary>(), InventorySpecimen.None<ItemQualification>(),
                InventorySpecimen.None<EvidenceGap>(), 0, ImmutableArray.Create(job), null, null, InventorySpecimen.None<CleanupDuty>());
        }
    }
}
