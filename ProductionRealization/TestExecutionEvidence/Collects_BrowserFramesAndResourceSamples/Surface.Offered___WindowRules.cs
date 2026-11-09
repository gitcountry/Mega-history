//◆ Scope: Calculate protected failure extents and deterministic closed-window union without I/O.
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
        //◆ BoundInference:
        //◆   From:       An authored ending.
        //◆   Warrants:   EndFailed and NotPerformed yield a candidate Window. EndSucceeded yields Release.
        //◆   LeavesOpen: Whether the trigger and obligation qualify for a configured failure tail. The caller supplies
        //◆               that decision. The requested end can exceed actual protected coverage.
        WindowDecision OnEnd(CaptureTerms terms, ProtectionSpec protection, BoundaryPhase phase,
            ObservationTime end, bool includeFailureTail = false);
        //◆ BoundInference:
        //◆   From:       An execution-level boundary observation.
        //◆   Warrants:   The candidate covers its recent lead-in and may extend to an earlier physically held,
        //◆               same-domain protection whose From plus Cap still covers it. To keeps the caller's observation
        //◆               and Clamped stays false. No execution start or command cause is inferred.
        //◆ Precondition:
        //◆   Requires:   Supply the extents Capture physically holds. An ended command's held extent applies if its
        //◆               coverage reaches the observation. A stale extent does not apply.
        //◆   By:         Capture.
        //◆ Scope:
        //◆   Covers:     Candidate extent arithmetic.
        //◆   Excludes:   Qualifying the cause and choosing whether to request footage, both owned by the caller.
        WindowDecision OnExecutionBoundary(CaptureTerms terms, ImmutableArray<ProtectionSpec> held,
            ObservationTime observed);
    }
    public interface IWindowUnion
    {
        //◆ Precondition:
        //◆   Requires:   Supply one execution's complete closed-window set from its own Capture or Recovery record.
        //◆   By:         The caller.
        //◆ BoundInference:
        //◆   From:       Window union.
        //◆   Warrants:   Touching or overlapping windows in one domain and profile merge. Detectably invalid or
        //◆               conflicting input returns default. A genuinely empty set returns Empty.
        //◆ Scope:        Union closed windows. The encoder owns source-observation deduplication.
        ImmutableArray<VideoJob> Merge(ImmutableArray<WindowFact> closedWindows);
    }
}
