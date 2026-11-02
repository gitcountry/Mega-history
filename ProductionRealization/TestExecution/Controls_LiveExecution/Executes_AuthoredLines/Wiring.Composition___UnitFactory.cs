//◆ Construct line execution over read-only lookup, browser and capture; lifecycle supplies the recording sink per run.
//◆ Best-known arts: composition root; interface segregation; single source of truth.
//◇ Minimal sufficiency: no authority-grant adapter or duplicate continuation/outcome implementation is composed.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;

using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
namespace Mega.TestExecution.Controls_LiveExecution.Executes_AuthoredLines
{
    public static class UnitFactory
    {
        public static ILineExecution Create(IRecordRead read,
            IBrowserSessions sessions, IBrowserEffects effects, ICaptureControl capture, TimeProvider time)
        {
            return new AuthoredLineExecution(read, sessions, effects, capture, time);
        }
    }
}
