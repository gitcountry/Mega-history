// ◆ Frozen inputs for job decisions, owned by this rule unit.
using System.Collections.Generic;
using System.Collections.Immutable;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Decides_VideoJobTransitions
{
    public sealed class JobView
    {
        public JobView(string executionId, long revision, ImmutableArray<ItemSummary> items, ImmutableArray<ProducerSummary> producers, ImmutableArray<JobSummary> jobs, ImmutableArray<EvidenceGap> gaps, bool handoffBound, ImmutableArray<CleanupDuty> cleanup)
        { ExecutionId = executionId; Revision = revision; Items = items; Producers = producers; Jobs = jobs; Gaps = gaps; HandoffBound = handoffBound; Cleanup = cleanup; }
        public string ExecutionId { get; }
        public long Revision { get; }
        public ImmutableArray<ItemSummary> Items { get; }
        public ImmutableArray<ProducerSummary> Producers { get; }
        public ImmutableArray<JobSummary> Jobs { get; }
        public ImmutableArray<EvidenceGap> Gaps { get; }
        public bool HandoffBound { get; }
        // [Constraint] the record's cleanup duties, open and done: a job's recorded EncoderScratch duty is the one a
        //   later Processing reuses (same locator) or conflicts with (another locator), so the rule decides it.
        public ImmutableArray<CleanupDuty> Cleanup { get; }
    }
}
