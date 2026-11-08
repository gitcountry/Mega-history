//◆ Resolve one frozen evidence policy or disclose the configuration failure.
//◆ Best-known arts: immutable snapshot; fail-closed configuration.
//◇ Minimal sufficiency: one result replaces fallback profiles or mutable policy lookup.
using System.Threading;

namespace Mega.TestExecutionEvidence.Resolves_EvidenceSettings
{
    public interface IPolicyResolutionRead
    {
        //◆ ResolvePolicy [REQ-035, REQ-045]: Answer the exact digest and complete validated terms of the
        //◆  deployed settings, or NoConfiguredCoverage, Invalid, Incompatible or Unavailable; never return partial
        //◆  terms or invent a default, except that an omitted sample cadence is once a second
        //◆  (Contract.Behavior___Product.md O75).
        //◆ A null request throws ArgumentNullException and a null or empty RequiredSchema throws
        //◆  ArgumentException, before any read. Otherwise: no file at the location (positively observed) is
        //◆  NoConfiguredCoverage; a file that was read whole is Resolved, Invalid (Malformed, or OldFormat for the
        //◆  retired MEGA-EVIDENCE-POLICY-V1 layout) or Incompatible (valid terms of another schema than
        //◆  RequiredSchema), each with the SHA-256 of exactly those bytes; a read that could not obtain one whole
        //◆  snapshot of at most 64 KiB (a missing directory, denial, a sharing conflict, an over-ceiling, growing or
        //◆  short file, any failed query) is Unavailable with no digest; then Expired and Cancelled by the original
        //◆  cut and token, elapsed first. Only Resolved carries terms. Failure never blocks automation and never
        //◆  rewrites a prior execution.
        PolicyResolutionResult ResolvePolicy(PolicyResolutionRequest request, CancellationToken cancellation);
    }
}
