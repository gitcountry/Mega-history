//◆ Calculate protected failure extents and deterministic closed-window union without I/O.
//◆ Best-known arts: functional core; interval union; stable canonical identifiers.
//◇ Minimal sufficiency: one pure capture/recovery rule; no private-factory reach-through.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples
{
    public interface IWindowRules
    {
        ProtectionSpec OnStart(CaptureTerms terms, TimeSpan lineTimeout, ObservationTime operationStart);
        //◆ OnEnd reports a candidate Window for EndFailed/NotPerformed and a Release for EndSucceeded; it never
        //◆ qualifies whether footage is actually requested. That qualification (trigger class and resolved
        //◆ obligation) belongs to the caller, CaptureLifecycle, not this rule.
        WindowDecision OnEnd(CaptureTerms terms, ProtectionSpec protection, BoundaryPhase phase, ObservationTime end);
        //◆ OnExecutionBoundary reports the candidate Window of an execution-level boundary no authored command
        //◆ caused: a recent lead-in before the caller's own observation, extended earlier ONLY to a physically
        //◆ held same-domain protection whose own From+Cap still covers that observation. It fabricates no
        //◆ execution start, so a long run's deadline extent is its last lead-in and never its first seconds; a
        //◆ covering protection lends physical context only, never a claim that its command caused this event.
        //◆ To is the caller's own observation unchanged and Clamped is false. Which boundaries actually qualify,
        //◆ and whether footage is requested for them, belongs to the caller, not this rule.
        //◆ Caller obligation: `held` is what Capture actually holds now. This rule reads no liveness and no
        //◆ resolution state, so an already-ended extent still covering the observation is deliberately
        //◆ applicable, while a stale one whose own coverage ended is not.
        WindowDecision OnExecutionBoundary(CaptureTerms terms, ImmutableArray<ProtectionSpec> held,
            ObservationTime observed);
    }
    public interface IWindowUnion
    {
        //◆ Merge touching/overlapping windows only within one domain/profile; each selected source observation occurs
        //◆ once.
        //◆ Caller precondition: closedWindows is one execution's complete closed-window set from its owning
        //◆ Capture or Recovery record; each record calls Merge on its own set. A detectably invalid or conflicting
        //◆ input returns default (unestablished), never a healthy Empty; a genuinely empty set returns Empty.
        ImmutableArray<VideoJob> Merge(ImmutableArray<WindowFact> closedWindows);
    }
}
