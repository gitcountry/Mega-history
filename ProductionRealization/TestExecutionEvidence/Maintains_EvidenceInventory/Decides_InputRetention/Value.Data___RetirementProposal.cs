// ◆ Retirement marks and established deletions; constructed only by this unit.
using System.Collections.Generic;
using System.Collections.Immutable;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Decides_InputRetention
{
    public sealed class RetirementProposal
    {
        internal RetirementProposal(ImmutableArray<EvidenceReference> marked, ImmutableArray<EvidenceReference> established) { Marked = marked; Established = established; }
        public ImmutableArray<EvidenceReference> Marked { get; }
        public ImmutableArray<EvidenceReference> Established { get; }
    }

    public sealed class RetentionDecision
    {
        internal RetentionDecision(RetirementProposal proposal, ImmutableArray<KeptInput> kept, EvidenceRefusal refusal) { Proposal = proposal; Kept = kept; Refusal = refusal; }
        public RetirementProposal Proposal { get; }
        public ImmutableArray<KeptInput> Kept { get; }
        public EvidenceRefusal Refusal { get; }
    }
}
