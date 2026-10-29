// ◆ Frozen inputs for intake decisions, owned by this rule unit.
using System.Collections.Generic;
using System.Collections.Immutable;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Decides_EvidenceIntake
{
    public sealed class IntakeView
    {
        public IntakeView(string executionId, long revision, ImmutableArray<ProducerSummary> producers, ImmutableArray<ItemSummary> items, long? acceptedBytes, int? acceptedFrames, bool handoffBound, ImmutableArray<EvidenceGap> recordedGaps,
            long? itemCount, bool? nextItemIdExists, OccurrenceUseFacts occurrenceUses)
        { ExecutionId = executionId; Revision = revision; Producers = producers; Items = items; AcceptedBytes = acceptedBytes; AcceptedFrames = acceptedFrames; HandoffBound = handoffBound; RecordedGaps = recordedGaps;
            ItemCount = itemCount; NextItemIdExists = nextItemIdExists; OccurrenceUses = occurrenceUses; }
        public string ExecutionId { get; }
        public long Revision { get; }
        // [Constraint] candidate row sets answer this operation's identities after full-prefix qualification;
        //   a missing match is established absence, never a partial page. Their lengths are not inventory cardinalities.
        //   Complete aggregate facts are established separately at this same revision.
        public ImmutableArray<ProducerSummary> Producers { get; }
        public ImmutableArray<ItemSummary> Items { get; }
        // [Constraint] complete budget totals at Revision; null is unestablished, never zero. Operations that add
        //   a payload require both; a producer fact or an existing occurrence use does not manufacture them.
        public long? AcceptedBytes { get; }
        public int? AcceptedFrames { get; }
        public bool HandoffBound { get; }
        // [Constraint] the recorded gaps with their content, so a retried gap is Existing only when unchanged.
        public ImmutableArray<EvidenceGap> RecordedGaps { get; }
        public long? ItemCount { get; }
        public bool? NextItemIdExists { get; }
        public OccurrenceUseFacts OccurrenceUses { get; }
    }
}
