// ◆ Producers, items, gaps and samples section changes; constructed only by this unit.
using System.Collections.Generic;
using System.Collections.Immutable;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;


namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Decides_EvidenceIntake
{
    // [Constraint] Unavailable is only Accept's new-payload missing-budget decision: no proposal or refusal.
    //   It preserves an unestablished required input; it is not a permission to allocate or a permanent rejection.
    public enum IntakeDecisionKind { Proposed, NoChange, Refused, Unavailable }

    public sealed class IntakeProposal
    {
        internal IntakeProposal(ProducerSummary producer, ItemSummary item, bool newPayload, EvidenceGap gap, int samples,
            ItemUse addedUse, long? addedUseOrdinal)
        { Producer = producer; Item = item; NewPayload = newPayload; Gap = gap; Samples = samples;
            AddedUse = addedUse; AddedUseOrdinal = addedUseOrdinal; }
        public ProducerSummary Producer { get; }
        // [Constraint] the item header after this intake; a proposal carries only its new use, never the old use set.
        public ItemSummary Item { get; }
        public ItemUse AddedUse { get; }
        // [Constraint] original zero-based position within this exact parent; null when no use is added.
        public long? AddedUseOrdinal { get; }
        // [Constraint] true only for a new occurrence: the payload is written and its bytes counted once; a use added
        //   to a recorded occurrence writes and charges nothing.
        public bool NewPayload { get; }
        public EvidenceGap Gap { get; }
        public int Samples { get; }
    }

    public enum RetirementDecisionKind { Proposed, Existing, Refused }

    // [Constraint] the producers section change for one retirement: the producer becomes Retired and the gaps not yet
    //   recorded are added, in the same commit.
    public sealed class ProducerRetirementProposal
    {
        internal ProducerRetirementProposal(ProducerRef producer, ImmutableArray<EvidenceGap> newGaps, Mega.TestExecution.Enforces_SingleExecutionWriter.GrantPurpose retiredBy) { Producer = producer; NewGaps = newGaps; RetiredBy = retiredBy; }
        public ProducerRef Producer { get; }
        public ImmutableArray<EvidenceGap> NewGaps { get; }
        public Mega.TestExecution.Enforces_SingleExecutionWriter.GrantPurpose RetiredBy { get; }
    }

    public sealed class RetirementDecision
    {
        internal RetirementDecision(RetirementDecisionKind kind, ProducerRetirementProposal proposal, EvidenceRefusal refusal) { Kind = kind; Proposal = proposal; Refusal = refusal; }
        public RetirementDecisionKind Kind { get; }
        public ProducerRetirementProposal Proposal { get; }
        public EvidenceRefusal Refusal { get; }
    }

    public sealed class IntakeDecision
    {
        internal IntakeDecision(IntakeDecisionKind kind, IntakeProposal proposal, EvidenceRequirement requirement, EvidenceRefusal refusal) { Kind = kind; Proposal = proposal; Requirement = requirement; Refusal = refusal; }
        public IntakeDecisionKind Kind { get; }
        public IntakeProposal Proposal { get; }
        public EvidenceRequirement Requirement { get; }
        public EvidenceRefusal Refusal { get; }
    }
}
