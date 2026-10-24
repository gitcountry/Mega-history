// ◆ Frozen inputs for job decisions, owned by this rule unit.
using System.Collections.Generic;
using System.Collections.Immutable;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Decides_VideoJobTransitions
{
    public sealed class JobView
    {
        public JobView(string executionId, long revision, ImmutableArray<ItemSummary> items, ImmutableArray<ProducerSummary> producers, ImmutableArray<JobSummary> jobs, ImmutableArray<EvidenceGap> gaps, bool handoffBound)
        { ExecutionId = executionId; Revision = revision; Items = items; Producers = producers; Jobs = jobs; Gaps = gaps; HandoffBound = handoffBound; }
        public string ExecutionId { get; }
        public long Revision { get; }
        public ImmutableArray<ItemSummary> Items { get; }
        public ImmutableArray<ProducerSummary> Producers { get; }
        public ImmutableArray<JobSummary> Jobs { get; }
        public ImmutableArray<EvidenceGap> Gaps { get; }
        public bool HandoffBound { get; }
    }
}
