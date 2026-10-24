// ◆ Running, TerminalPendingWork (including zero jobs and before handoff), Published, FinalizationFailed,
//   ActivationAbsent (unresolved), or Unavailable with its reason (read failed, expected record missing, acceptance
//   unknown).
using System;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;

namespace Mega.TestExecutionReview.Serves_ReviewReads.Derives_ExecutionReadiness
{
    internal sealed class ReadinessRules : IReadinessRules
    {
        public Readiness Derive(ReadExecutionResult history, EvidenceAnswer evidence, PublicationAnswer publication) { throw new NotImplementedException(); }
    }
}
