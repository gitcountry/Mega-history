// ◆ Present complete test-owned rows as candidate-specific intake facts to the actual intake rules.
using System.Collections.Immutable;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Decides_EvidenceIntake;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.Tests.TestExecutionEvidence.Maintains_EvidenceInventory.Decides_EvidenceIntake
{
    internal sealed class IntakeCalls
    {
        private readonly IIntakeRules _actual = new IntakeRules();
        internal IntakeDecision Register(IntakeCase input, ProducerRef producer)
        { return _actual.Register(input.Input(), producer); }
        internal RetirementDecision Retire(ProducerRetirementView input, ProducerRef producer, ImmutableArray<EvidenceGap> gaps)
        { return _actual.Retire(input, producer, gaps); }
        internal IntakeDecision Gap(IntakeCase input, ProducerRef producer, EvidenceGap gap)
        { return _actual.Gap(input.Input(), producer, gap); }
        internal IntakeDecision Samples(IntakeCase input, ProducerRef producer, PolicyTerms terms, int count)
        { return _actual.Samples(input.Input(), producer, terms, count); }
        internal IntakeDecision Accept(IntakeCase input, PolicyTerms terms, CandidateRequest request, QualifiedRepresentation qualified)
        { return _actual.Accept(input.Input(request), terms, request, qualified); }
        internal IntakeDecision Recorded(IntakeCase input, CandidateRequest request)
        { return _actual.Recorded(input.Input(request), request); }
    }
}
