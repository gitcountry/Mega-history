// ◆ Bounded owner-produced coverage reductions, never caller-selected policy or a cause ledger.
namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Assesses_EvidenceCompleteness
{
    public sealed class CoverageJobAssessment
    {
        internal CoverageJobAssessment(InventoryReadPin inventory, bool complete, bool? verified, bool? adequate,
            long? unestablished, long? reported, long? recorded, CoverageCause best)
        { Inventory = inventory; Complete = complete; Verified = verified; Adequate = adequate;
            Unestablished = unestablished; Reported = reported; Recorded = recorded; Best = best; }
        internal InventoryReadPin Inventory { get; }
        public bool Complete { get; }
        internal bool? Verified { get; }
        internal bool? Adequate { get; }
        internal long? Unestablished { get; }
        internal long? Reported { get; }
        internal long? Recorded { get; }
        internal CoverageCause Best { get; }
    }

    // [Constraint] null is the initial fold, not an observed missing source. Complete only after every contributed
    //   job is qualified. A positive exact witness survives unknown alternatives; unknown never becomes false/0.
    public sealed class CoverageFold
    {
        internal CoverageFold(InventoryReadPin inventory, bool complete, long? jobs, bool? verified, bool? adequate,
            long? unestablished, long? reported, long? recorded, CoverageCause best)
        { Inventory = inventory; Complete = complete; Jobs = jobs; Verified = verified; Adequate = adequate;
            Unestablished = unestablished; Reported = reported; Recorded = recorded; Best = best; }
        internal InventoryReadPin Inventory { get; }
        public bool Complete { get; }
        internal long? Jobs { get; }
        internal bool? Verified { get; }
        internal bool? Adequate { get; }
        internal long? Unestablished { get; }
        internal long? Reported { get; }
        internal long? Recorded { get; }
        internal CoverageCause Best { get; }
    }
}
