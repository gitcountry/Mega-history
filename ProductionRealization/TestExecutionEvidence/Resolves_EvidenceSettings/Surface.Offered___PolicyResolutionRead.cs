//◆ Scope:        Resolve one frozen evidence policy or disclose the configuration failure.
//◆ Best-known arts: immutable snapshot; fail-closed configuration.
//◇ Minimal sufficiency: one result replaces fallback profiles or mutable policy lookup.
using System.Threading;

namespace Mega.TestExecutionEvidence.Resolves_EvidenceSettings
{
    public interface IPolicyResolutionRead
    {
        //◆ ResolvePolicy [REQ-035, REQ-045]
        //◆ Precondition: Supply a request and nonempty RequiredSchema. Null request and absent schema throw before I/O.
        //◆ Meaning:
        //◆   From:       NoConfiguredCoverage.
        //◆   Warrants:   The deployed file is positively absent in a reachable parent.
        //◆ Meaning:
        //◆   From:       Resolved, Invalid or Incompatible.
        //◆   Warrants:   Digest of one whole snapshot. Only Resolved carries validated terms.
        //◆ Meaning:
        //◆   From:       Invalid or Incompatible.
        //◆   Warrants:   Malformed or retired text layout, or valid terms for a different RequiredSchema respectively.
        //◆ Meaning:
        //◆   From:       Unavailable.
        //◆   Warrants:   No whole snapshot of at most 64 KiB was established.
        //◆   Excludes:   A digest, partial terms or an invented fallback.
        //◆ Invariant:    Only an omitted sample cadence defaults to one second. The original cut and token decide
        //◆               elapsed first.
        //◆ Duty:
        //◆   Actor:      Policy consumers.
        //◆   Do:         Keep the execution’s frozen policy. A failed resolution never blocks automation or rewrites
        //◆               prior evidence.
        PolicyResolutionResult ResolvePolicy(PolicyResolutionRequest request, CancellationToken cancellation);
    }
}
