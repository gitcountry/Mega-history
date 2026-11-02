//◆ Compose capture ordering with actual pool, sampler and shared pure window capabilities.
//◆ Best-known arts: composition root; producer-declared sink; ownership-based decomposition.
//◇ Minimal sufficiency: actual pool, sampling and pure rule ports; no lifecycle back-reference.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Samples_MachineAndOwnProcessResources;
namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Conducts_CaptureLifecycle
{
    public static class UnitFactory
    {
        //◆ One capture for one execution: this unit's own pending-state owner, the pool's four roles, the
        //◆  frame stream, the series control, the shared pure rules, the record and the one process clock.
        //◆ The sample admission this capture offers is not returned here: the capture hands itself to the
        //◆  series control when it starts it, so no caller can admit a sample into a capture it did not start.
        public static ICaptureControl Create(IRecordCapture record, IFrameStreamControl stream, IFrameSink sink,
            IFrameProtection protection, IWindowFrames frames, IFramePoolRetirement pool, ISeriesControl samples,
            IWindowRules bounds, IWindowUnion union, TimeProvider time)
        {
            return new CaptureLifecycle(record, stream, sink, protection, frames, pool, samples, bounds, union,
                new CapturePending(), time);
        }
    }
}
