//◆ Builds one execution's capture lifecycle over the buffer, window rules, submission and resource series;
//◆  construction is inert.
using System;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Calculates_FailureWindows;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Samples_MachineAndOwnProcessResources;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Submits_CapturedEvidence;

namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Conducts_CaptureLifecycle
{
    //◆ used only by Collects_BrowserFramesAndResourceSamples's box composition or this unit's own unit test
    //◆  (boundary guard MEGA003); each call builds new instances and forwards no operation.
    public static class UnitFactory
    {
        public static ICaptureControl Create(IFrameProtection protection, IFrameSink sink, IWindowFrames windows, IWindowRules rules, IEvidenceSubmission submission, ISeriesControl series, IFrameStreamControl frames, IInvocationRead invocations, IAuthorityRead authority, string temporaryRoot, TimeProvider time)
        {
            return new CaptureLifecycle(protection, sink, windows, rules, submission, series, frames, invocations, authority, temporaryRoot, time);
        }
    }
}
