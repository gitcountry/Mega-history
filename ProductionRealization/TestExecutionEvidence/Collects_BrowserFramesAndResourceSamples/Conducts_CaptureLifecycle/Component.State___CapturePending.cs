//◆ Prioritize required pending windows and stills with short state-only admission decisions.
//◆ Best-known arts: bounded backpressure; explicit priority; short critical sections.
//◇ Minimal sufficiency: no sample queue, Record I/O or collaborator call occurs under this State owner.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Conducts_CaptureLifecycle
{
    internal sealed class CapturePending
    {
        internal bool MayAdmitSample()
        { throw new System.NotImplementedException(); }
        internal void RetainWindow(WindowFact window)
        { throw new System.NotImplementedException(); }
        internal void RetainStill(StillFact still)
        { throw new System.NotImplementedException(); }
    }
}
