// ◆ Source matches the registered producer; bounds and priority before acceptance; exact-retry identity.
using System.Collections.Generic;
using System.Collections.Immutable;
using System;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Decides_EvidenceIntake
{
    internal sealed class IntakeRules : IIntakeRules
    {
        public IntakeDecision Register(IntakeView view, ProducerRef producer) { throw new NotImplementedException(); }
        public RetirementDecision Retire(ProducerRetirementView view, ImmutableArray<EvidenceGap> finalGaps) { throw new NotImplementedException(); }
        public IntakeDecision Accept(IntakeView view, PolicyTerms terms, CandidateRequest request, QualifiedRepresentation qualified) { throw new NotImplementedException(); }
        public IntakeDecision Gap(IntakeView view, EvidenceGap gap) { throw new NotImplementedException(); }
        public IntakeDecision Samples(IntakeView view, PolicyTerms terms, int count) { throw new NotImplementedException(); }
    }
}
