// ◆ Frozen inputs for intake decisions, owned by this rule unit.
using System.Collections.Generic;
using System.Collections.Immutable;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Decides_EvidenceIntake
{
    public sealed class IntakeView
    {
        public IntakeView(string executionId, long revision, ImmutableArray<ProducerSummary> producers, ImmutableArray<ItemSummary> items, long acceptedBytes, int acceptedFrames, bool handoffBound, ImmutableArray<EvidenceGap> recordedGaps)
        { ExecutionId = executionId; Revision = revision; Producers = producers; Items = items; AcceptedBytes = acceptedBytes; AcceptedFrames = acceptedFrames; HandoffBound = handoffBound; RecordedGaps = recordedGaps; }
        public string ExecutionId { get; }
        public long Revision { get; }
        public ImmutableArray<ProducerSummary> Producers { get; }
        public ImmutableArray<ItemSummary> Items { get; }
        public long AcceptedBytes { get; }
        public int AcceptedFrames { get; }
        public bool HandoffBound { get; }
        // [Constraint] the recorded gaps with their content, so a retried gap is Existing only when unchanged.
        public ImmutableArray<EvidenceGap> RecordedGaps { get; }
    }
}
