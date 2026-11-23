//◆ Scope: Calculate protected failure extents and deterministic closed-window union without I/O.
using System;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples
{
    public interface IWindowRules
    {
        //◆ BoundInference:
        //◆   From:       A comparable first frame activity or the start itself when none has reached ingress.
        //◆   Warrants:   The lead-in may shrink. The protected action and the absolute protection end stay whole.
        //◆               An absent or incomparable bound leaves the full lead-in.
        ProtectionSpec OnStart(CaptureTerms terms, ObservationTime operationStart, ObservationTime leadInFloor = null,
            TimeSpan? admittedOperationBudget = null);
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
        //◆ BoundInference:
        //◆   From:       A comparable first frame activity strictly before the boundary observation.
        //◆   Warrants:   The lead-in may shrink to it (REQ-027). An absent, incomparable, equal or later bound leaves
        //◆               the full lead-in, so the request never collapses onto the observation itself. An earlier
        //◆               held protection still extends the extent past this bound.
        //◆ Precondition:
        //◆   Requires:   Supply the extents Capture physically holds. An ended command's held extent applies if its
        //◆               coverage reaches the observation. A stale extent does not apply. Supply leadInFloor only
        //◆               from a known-present frame activity, never from a known-empty or unestablished one.
        //◆   By:         Capture.
        //◆ Scope:
        //◆   Covers:     Candidate extent arithmetic.
        //◆   Excludes:   Qualifying the cause and choosing whether to request footage, both owned by the caller.
        WindowDecision OnExecutionBoundary(CaptureTerms terms, ImmutableArray<ProtectionSpec> held,
            ObservationTime observed, ObservationTime leadInFloor = null);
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
