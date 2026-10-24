// ◆ Construction surface of unit Conducts_CaptureLifecycle (box Collects_BrowserFramesAndResourceSamples): inert wiring
//   of its own components and Adapters.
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
    // [Constraint] used only by Collects_BrowserFramesAndResourceSamples's box composition (boundary guard MEGA003);
    //   each call builds new instances and forwards no operation.
    public static class UnitFactory
    {
        // [Constraint] the capture lifecycle, offered as the box's capture control.
        public static ICaptureControl Create(IFrameProtection protection, IFrameSink sink, IWindowFrames windows, IWindowRules rules, IEvidenceSubmission submission, ISeriesControl series, IFrameStreamControl frames, IInvocationRead invocations, IAuthorityRead authority, string temporaryRoot, TimeProvider time)
        {
            return new CaptureLifecycle(protection, sink, windows, rules, submission, series, frames, invocations, authority, temporaryRoot, time);
        }
    }
}
