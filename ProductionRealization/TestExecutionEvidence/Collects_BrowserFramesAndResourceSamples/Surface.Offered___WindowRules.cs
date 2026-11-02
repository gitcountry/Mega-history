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
        WindowDecision OnEnd(CaptureTerms terms, ProtectionSpec protection, BoundaryPhase phase, ObservationTime end);
    }
    public interface IWindowUnion
    {
        //◆ Merge touching/overlapping windows only within one domain/profile; each selected source observation occurs
        //◆ once.
        ImmutableArray<VideoJob> Merge(ImmutableArray<WindowFact> closedWindows);
    }
}
