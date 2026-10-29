// ◆ Single-instance decisions and pure handoff/seal readiness; final authenticated descriptors belong to the committer.
using System.Collections.Immutable;
using Mega.TestExecution.Maintains_ExecutionRecord;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Assesses_EvidenceCompleteness
{
    public sealed class TriggerDecision
    {
        internal TriggerDecision(InventoryReadPin inventory, ExecutionHistoryPin history, bool established,
            TriggerFact trigger, EvidenceGap coverageGap)
        { Inventory = inventory; History = history; Established = established; Trigger = trigger; CoverageGap = coverageGap; }
        internal InventoryReadPin Inventory { get; }
        internal ExecutionHistoryPin History { get; }
        public bool Established { get; }
        public TriggerFact Trigger { get; }
        public EvidenceGap CoverageGap { get; }
    }

    // [Constraint] Established+null Gap is present/inapplicable; !Established is never a known negative.
    public sealed class ObligationInstanceDecision
    {
        internal ObligationInstanceDecision(bool established, EvidenceGap gap) { Established = established; Gap = gap; }
        public bool Established { get; }
        public EvidenceGap Gap { get; }
    }

    public sealed class HandoffDecision
    {
        internal HandoffDecision(bool established, Handoff proposal, CleanupDuty temporaryFrames, HandoffOwedReason owed)
        { Established = established; Proposal = proposal; TemporaryFrames = temporaryFrames; Owed = owed; }
        public bool Established { get; }
        // [Constraint] uncommitted proposal only: Revision/BoundEpoch0 are stamped by the actual commit owner.
        public Handoff Proposal { get; }
        public CleanupDuty TemporaryFrames { get; }
        public HandoffOwedReason Owed { get; }
    }

    public sealed class SealEntryDecision
    {
        internal SealEntryDecision(ManifestEntry entry, EvidenceGap defectGap, ImmutableArray<SealNotReadyReason> notReady)
        { Entry = entry; DefectGap = defectGap; NotReady = notReady; }
        public ManifestEntry Entry { get; }
        public EvidenceGap DefectGap { get; }
        public ImmutableArray<SealNotReadyReason> NotReady { get; }
    }

    // [Constraint] Completeness is present only for a ready Complete/Incomplete decision. No SourceManifest, digest,
    //   revision, copied source graph or effect authority is fabricated. The committer emits retained gaps, this
    //   series defect, entry defects, assessed gaps, preserving order and first original identity/content winner.
    public sealed class SealDecision
    {
        internal SealDecision(Completeness? completeness, ImmutableArray<SealNotReadyReason> notReady, EvidenceGap seriesDefectGap)
        { Completeness = completeness; NotReady = notReady; SeriesDefectGap = seriesDefectGap; }
        public Completeness? Completeness { get; }
        public ImmutableArray<SealNotReadyReason> NotReady { get; }
        public EvidenceGap SeriesDefectGap { get; }
    }
}
