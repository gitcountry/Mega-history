// ◆ Completeness, handoff and seal decisions; proposals constructed only by this unit.
using System.Collections.Generic;
using System.Collections.Immutable;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Assesses_EvidenceCompleteness
{
    public sealed class CompletenessAssessment
    {
        internal CompletenessAssessment(Completeness completeness, ImmutableArray<EvidenceGap> gaps) { Completeness = completeness; Gaps = gaps; }
        public Completeness Completeness { get; }
        public ImmutableArray<EvidenceGap> Gaps { get; }
    }

    public sealed class HandoffDecision
    {
        internal HandoffDecision(Handoff proposal, CleanupDuty temporaryFrames, HandoffOwedReason owed) { Proposal = proposal; TemporaryFrames = temporaryFrames; Owed = owed; }
        public Handoff Proposal { get; }
        // [Constraint] the TemporaryFrames duty committed with the binding, or null when the caller established their
        //   removal.
        public CleanupDuty TemporaryFrames { get; }
        public HandoffOwedReason Owed { get; }
    }

    public sealed class SealDecision
    {
        internal SealDecision(SourceManifest proposal, ImmutableArray<SealNotReadyReason> notReady) { Proposal = proposal; NotReady = notReady; }
        public SourceManifest Proposal { get; }
        public ImmutableArray<SealNotReadyReason> NotReady { get; }
    }
}
