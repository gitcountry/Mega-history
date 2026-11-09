//◆ Scope:        Resolve one frozen evidence policy or disclose the configuration failure.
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
        //◆ Meaning:
        //◆   From:       NoConfiguredCoverage.
        //◆   Warrants:   The deployed file is positively absent in a reachable parent.
        //◆ Meaning:
        //◆   From:       Resolved, Invalid or Incompatible.
        //◆   Warrants:   SHA-256 of the exact whole-file bytes. Only Resolved carries complete validated terms.
        //◆ Meaning:
        //◆   From:       Invalid.
        //◆   Warrants:   Malformed settings or the retired layout reported as OldFormat.
        //◆ Meaning:
        //◆   From:       Incompatible.
        //◆   Warrants:   Valid terms for a schema other than RequiredSchema.
        //◆ Meaning:
        //◆   From:       Unavailable.
        //◆   Warrants:   No whole snapshot of at most 64 KiB was established.
        //◆   Excludes:   A digest, partial terms or an invented fallback.
        //◆ Invariant:    Only an omitted sample cadence defaults to one second.
        //◆ Meaning:
        //◆   From:       Expired or Cancelled.
        //◆   Warrants:   The original cut lapsed or its token was withdrawn, with elapsed decided first.
        //◆ Duty:
        //◆   Actor:      Policy consumers.
        //◆   Do:         Keep the execution’s frozen policy. A failed resolution never blocks automation or rewrites
        //◆               prior evidence.
        PolicyResolutionResult ResolvePolicy(PolicyResolutionRequest request, CancellationToken cancellation);
    }
}
