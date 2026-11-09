//◆ Scope:        Calculate protected failure extents and deterministic closed-window union without I/O.
//◆ Best-known arts: functional core; interval union; stable canonical identifiers.
//◇ Minimal sufficiency: one pure capture/recovery rule; no private-factory reach-through.
using System;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples
{
    public interface IWindowRules
    {
        ProtectionSpec OnStart(CaptureTerms terms, TimeSpan lineTimeout, ObservationTime operationStart);
        //◆ Meaning:
        //◆   From:       An authored ending.
        //◆   Warrants:   EndFailed and NotPerformed yield candidate Window. EndSucceeded yields Release.
        //◆   Excludes:   The caller decides whether trigger class and resolved obligation request footage.
        WindowDecision OnEnd(CaptureTerms terms, ProtectionSpec protection, BoundaryPhase phase, ObservationTime end);
        //◆ Meaning:
        //◆   From:       An execution-level boundary observation.
        //◆   Warrants:   The candidate covers its recent lead-in and may extend to an earlier physically held,
        //◆               same-domain protection whose From plus Cap still covers it. To keeps the caller's observation
        //◆               and Clamped stays false.
        //◆   Excludes:   A fabricated execution start or an inference that a covering command caused the boundary.

        //◆ Precondition:
        //◆   Requires:   Supply the extents Capture physically holds. An ended command's held extent applies if its
        //◆               coverage reaches the observation. A stale extent does not apply.
        //◆   By:         Capture.

        //◆ Scope:
        //◆   Owns:       Candidate extent arithmetic.
        //◆   Excludes:   The caller decides whether the cause qualifies and footage is requested.
        WindowDecision OnExecutionBoundary(CaptureTerms terms, ImmutableArray<ProtectionSpec> held,
            ObservationTime observed);
    }
    public interface IWindowUnion
    {
        //◆ Precondition:
        //◆   Requires:   Supply one execution's complete closed-window set from its own Capture or Recovery record.
        //◆   By:         The caller.

        //◆ Meaning:
        //◆   From:       Window union.
        //◆   Warrants:   Touching or overlapping windows in one domain and profile merge. Detectably invalid or
        //◆               conflicting input returns default; a genuinely empty set returns Empty.
        //◆   Excludes:   Deduplication of source observations, which belongs to the encoder.
        ImmutableArray<VideoJob> Merge(ImmutableArray<WindowFact> closedWindows);
    }
}
