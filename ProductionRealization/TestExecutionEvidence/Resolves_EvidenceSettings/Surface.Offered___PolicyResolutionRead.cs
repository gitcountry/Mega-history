// ◆ One prospective answer from the reviewed settings file, or an explicit failure.
using System.Threading;

namespace Mega.TestExecutionEvidence.Resolves_EvidenceSettings
{
    public interface IPolicyResolutionRead
    {
        // [Constraint] ResolvePolicy [REQ-035, REQ-045]: Answer the exact digest and complete validated terms of the
        //   deployed settings, or NoConfiguredCoverage, Invalid, Incompatible or Unavailable; never invent a default or
        //   return partial terms.
        // [Constraint] A null request throws ArgumentNullException and a null or empty RequiredSchema throws
        //   ArgumentException, before any read. Otherwise: no file at the location (positively observed) is
        //   NoConfiguredCoverage; a file that was read whole is Resolved, Invalid (Malformed, or OldFormat for the
        //   retired MEGA-EVIDENCE-POLICY-V1 layout) or Incompatible (valid terms of another schema than
        //   RequiredSchema), each with the SHA-256 of exactly those bytes; a read that could not obtain one whole
        //   snapshot of at most 64 KiB (a missing directory, denial, a sharing conflict, an over-ceiling, growing or
        //   short file, any failed query) is Unavailable with no digest; then Expired and Cancelled by the original
        //   cut and token, elapsed first. Only Resolved carries terms. Failure never blocks automation and never
        //   rewrites a prior execution.
        PolicyResolutionResult ResolvePolicy(PolicyResolutionRequest request, CancellationToken cancellation);
    }
}
