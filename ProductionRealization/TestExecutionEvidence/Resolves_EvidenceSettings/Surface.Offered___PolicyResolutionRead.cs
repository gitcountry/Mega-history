// ◆ One prospective answer from the reviewed settings file, or an explicit failure.
using System.Threading;

namespace Mega.TestExecutionEvidence.Resolves_EvidenceSettings
{
    public interface IPolicyResolutionRead
    {
        // [Constraint] ResolvePolicy [REQ-035, REQ-045]: Answer the exact digest and complete validated terms of the
        //   deployed settings, or NoConfiguredCoverage, Invalid, Incompatible or Unavailable; never invent a default or
        //   return partial terms.
        PolicyResolutionResult ResolvePolicy(PolicyResolutionRequest request, CancellationToken cancellation);
    }
}
