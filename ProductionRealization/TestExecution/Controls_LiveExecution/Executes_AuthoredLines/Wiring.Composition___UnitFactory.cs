//◆ Scope: Constructs line execution over read-only lookup, browser and capture with a received lifecycle sink.
using System;
using Mega.TestExecution.Keeps_ExecutionFacts;

using Mega.BrowserAutomation.Operates_BrowserSessions;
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
