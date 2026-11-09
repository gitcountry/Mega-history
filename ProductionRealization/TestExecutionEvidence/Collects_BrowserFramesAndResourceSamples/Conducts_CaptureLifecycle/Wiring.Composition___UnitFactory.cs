//◆ Scope:        Composes capture ordering with the pool, sampler and shared window rules.
//◆ Best-known arts: composition root; producer-declared sink; ownership-based decomposition.
//◇ Minimal sufficiency: actual pool, sampling and pure rule ports; no lifecycle back-reference.
using System;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Samples_MachineAndOwnProcessResources;
namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Conducts_CaptureLifecycle
{
    public static class UnitFactory
    {
        //◆ Scope:        Composes one capture for one execution.
        //◆ Invariant:    Capture gives its sample admission to the series when starting it.
        public static ICaptureControl Create(IRecordCapture record, IFrameStreamControl stream, IFrameSink sink,
            IFrameProtection protection, IWindowFrames frames, IFramePoolRetirement pool, ISeriesControl samples,
            IWindowRules bounds, TimeProvider time)
        {
            return new CaptureLifecycle(record, stream, sink, protection, frames, pool, samples, bounds,
                new CapturePending(), time);
        }
    }
}
