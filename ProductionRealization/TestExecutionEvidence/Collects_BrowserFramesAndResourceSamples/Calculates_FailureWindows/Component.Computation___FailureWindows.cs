//◆ Calculate bounded protection and canonical merged jobs over closed passive window facts.
//◆ Best-known arts: functional core; interval union; lossless timing provenance.
//◇ Minimal sufficiency: no scheduler, copied frame catalog or duplicate live/recovery implementation.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Calculates_FailureWindows
{
    internal sealed class FailureWindows : IWindowRules, IWindowUnion
    {
        public ProtectionSpec OnStart(CaptureTerms terms, TimeSpan lineTimeout, ObservationTime operationStart)
        { throw new System.NotImplementedException(); }
        public WindowDecision OnEnd(CaptureTerms terms,
            ProtectionSpec protection,
            BoundaryPhase phase,
            ObservationTime end)
        { throw new System.NotImplementedException(); }
        public ImmutableArray<VideoJob> Merge(ImmutableArray<WindowFact> closedWindows)
        { throw new System.NotImplementedException(); }
    }
}
