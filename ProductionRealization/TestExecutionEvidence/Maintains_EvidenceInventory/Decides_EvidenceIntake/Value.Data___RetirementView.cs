// ◆ Frozen inputs for one producer's retirement decision, built by InventoryCommitter under its gate from the inventory
//   record; owned by this rule unit.
using System.Collections.Generic;
using System.Collections.Immutable;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Decides_EvidenceIntake
{
    // [Constraint] Producer is the record's ProducerSummary (its standing says whether it is already retired).
    //   RecordedGaps are the record's gaps whose GapIds appear among the final gaps, with their full content, so the
    //   rule can tell an equal retry from a changed one. Both come from InventoryRecord; no other store or count is
    //   read.
    public sealed class ProducerRetirementView
    {
        public ProducerRetirementView(string executionId, long revision, ProducerSummary producer, ImmutableArray<EvidenceGap> recordedGaps, Mega.TestExecution.Enforces_SingleExecutionWriter.GrantPurpose requesterPurpose)
        { ExecutionId = executionId; Revision = revision; Producer = producer; RecordedGaps = recordedGaps; RequesterPurpose = requesterPurpose; }
        public string ExecutionId { get; }
        public long Revision { get; }
        public ProducerSummary Producer { get; }
        // [Constraint] current validated RetireProducer request's grant purpose, supplied by InventoryCommitter.
        public Mega.TestExecution.Enforces_SingleExecutionWriter.GrantPurpose RequesterPurpose { get; }
        public ImmutableArray<EvidenceGap> RecordedGaps { get; }
    }
}
