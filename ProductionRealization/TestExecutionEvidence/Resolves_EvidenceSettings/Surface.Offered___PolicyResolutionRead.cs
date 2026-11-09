//◆ Scope: Resolve one frozen evidence policy or disclose the configuration failure.
//◆ Best-known arts: immutable snapshot; fail-closed configuration.
//◇ Minimal sufficiency: one result replaces fallback profiles or mutable policy lookup.
using System.Threading;

namespace Mega.TestExecutionEvidence.Resolves_EvidenceSettings
{
    public interface IPolicyResolutionRead
    {
        //◆ ResolvePolicy [REQ-035, REQ-045]
        //◆ Precondition: Null request throws ArgumentNullException. Null or empty RequiredSchema throws
        //◆               ArgumentException, both before I/O.
        //◆ BoundInference:
        //◆   From:       NoConfiguredCoverage.
        //◆   Warrants:   The deployed file is positively absent in a reachable parent.
        //◆ BoundInference:
        //◆   From:       Resolved, Invalid or Incompatible.
        //◆   Warrants:   SHA-256 of the exact whole-file bytes. Only Resolved carries complete validated terms.
        //◆ BoundInference:
        //◆   From:       Invalid.
        //◆   Warrants:   Malformed settings or the retired layout reported as OldFormat.
        //◆ BoundInference:
        //◆   From:       Incompatible.
        //◆   Warrants:   Valid terms for a schema other than RequiredSchema.
        //◆ BoundInference:
        //◆   From:       Unavailable.
        //◆   Warrants:   No whole snapshot of at most 64 KiB was established, so the answer carries no
        //◆               digest, no partial terms and no invented fallback.
        //◆ Invariant:    Only an omitted sample cadence defaults to one second.
        //◆ BoundInference:
        //◆   From:       Expired or Cancelled.
        //◆   Warrants:   The original cut lapsed or its token was withdrawn, with elapsed decided first.
        //◆ Duty:
        //◆   Actor:      Policy consumers.
        //◆   Do:         Keep the execution’s frozen policy. A failed resolution never blocks automation or rewrites
        //◆               prior evidence.
        PolicyResolutionResult ResolvePolicy(PolicyResolutionRequest request, CancellationToken cancellation);
    }
}
