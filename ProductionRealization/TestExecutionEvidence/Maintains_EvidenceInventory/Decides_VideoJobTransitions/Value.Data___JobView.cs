// ◆ Frozen inputs for job decisions, owned by this rule unit.
using System.Collections.Generic;
using System.Collections.Immutable;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Decides_VideoJobTransitions
{
    public sealed class JobView
    {
        public JobView(string executionId, long revision, ImmutableArray<ItemSummary> items, ImmutableArray<ProducerSummary> producers,
            ImmutableArray<JobSummary> jobs, ImmutableArray<EvidenceGap> gaps, bool handoffBound, ImmutableArray<CleanupDuty> cleanup,
            long? jobCount, long? itemCount, bool? nextItemIdExists, ImmutableArray<JobFrameUseFacts> frameUses)
        { ExecutionId = executionId; Revision = revision; Items = items; Producers = producers; Jobs = jobs; Gaps = gaps;
            HandoffBound = handoffBound; Cleanup = cleanup; JobCount = jobCount; ItemCount = itemCount;
            NextItemIdExists = nextItemIdExists; FrameUses = frameUses; }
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
        // [Constraint] independently qualified complete-prefix counts at Revision; selected row lengths are not totals.
        //   Null is unestablished; NextItemIdExists observes the identity derived from that same ItemCount.
        public long? JobCount { get; }
        public long? ItemCount { get; }
        public bool? NextItemIdExists { get; }
        // [Constraint] only requested frame/window keys, qualified completely at this same Revision. The input graph
        //   is bounded by the admitted request, never a copy of all uses of its parents.
        public ImmutableArray<JobFrameUseFacts> FrameUses { get; }
    }

    // [Constraint] the first original VideoInput use for this exact Item and WindowId after a complete unfiltered
    //   parent traversal at JobView.Revision; null is then established absence. Its original TriggerClass and frozen
    //   Requirement are unchanged. An omitted key is unestablished, never another parent's or window's use.
    public sealed class JobFrameUseFacts
    {
        public JobFrameUseFacts(EvidenceReference item, string windowId, ItemUse firstVideoInput)
        { Item = item; WindowId = windowId; FirstVideoInput = firstVideoInput; }
        public EvidenceReference Item { get; }
        public string WindowId { get; }
        public ItemUse FirstVideoInput { get; }
    }
}
