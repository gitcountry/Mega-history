// ◆ Present test-owned complete rows as request-qualified facts to the actual job rules.
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Decides_VideoJobTransitions;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.Tests.TestExecutionEvidence.Maintains_EvidenceInventory.Decides_VideoJobTransitions
{
    internal sealed class JobCalls
    {
        private readonly IJobRules _actual = new JobRules();
        internal JobDecision Accept(JobCase input, PolicyTerms terms, JobRequest request)
        { return _actual.Accept(input == null ? null : input.Input(request, null), terms, request); }
        internal JobDecision Progress(JobCase input, ProgressRequest request, QualifiedRepresentation qualified)
        { return _actual.Progress(input == null ? null : input.Input(null, request == null ? null : request.Job), request, qualified); }
    }
}
