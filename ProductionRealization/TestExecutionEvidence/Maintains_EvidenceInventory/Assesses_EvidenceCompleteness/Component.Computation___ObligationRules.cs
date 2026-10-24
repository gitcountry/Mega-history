// ◆ Required evidence judged against expected obligations, independent of what was captured.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Assesses_EvidenceCompleteness
{
    internal sealed class ObligationRules : IObligationRules
    {
        public ImmutableArray<EvidenceObligation> Expected(FrozenPolicyResolution policy, ObligationHistoryView history) { throw new NotImplementedException(); }
        public CompletenessAssessment Assess(ImmutableArray<EvidenceObligation> expected, ObligationView view, ObligationHistoryView history, FrozenPolicyResolution policy) { throw new NotImplementedException(); }
        public HandoffDecision HandoffWork(ObligationView view, string terminalIdentity, bool temporaryFramesRemoved) { throw new NotImplementedException(); }
        public SealDecision SealReadiness(ObligationView view, ImmutableArray<PayloadCheck> payloads, SealedExecution execution, FrozenPolicyResolution policy) { throw new NotImplementedException(); }
        public ImmutableArray<TriggerFact> Triggers(FrozenPolicyResolution policy, ObligationHistoryView history, ObligationView view) { throw new NotImplementedException(); }
    }
}
