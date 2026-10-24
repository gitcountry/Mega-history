// ◆ Inputs accepted, unmarked and this execution's; job bound independent; producer not retired; no job after handoff.
using System;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Decides_VideoJobTransitions
{
    internal sealed class JobRules : IJobRules
    {
        public JobDecision Accept(JobView view, PolicyTerms terms, JobRequest request) { throw new NotImplementedException(); }
        public JobDecision Progress(JobView view, ProgressRequest request, QualifiedRepresentation qualifiedOutput) { throw new NotImplementedException(); }
    }
}
