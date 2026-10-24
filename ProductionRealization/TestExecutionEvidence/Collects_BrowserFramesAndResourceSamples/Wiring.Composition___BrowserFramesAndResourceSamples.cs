// ◆ Box Collects_BrowserFramesAndResourceSamples. Owns collecting one execution's browser frames and resource samples
//   as evidence: temporary frames and their protections, failure windows, submission to Maintains_EvidenceInventory,
//   resource sampling, and removal of an ended execution's temporary frames by a later writer.
using System;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;

namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples
{
    // [Constraint] Hides eviction, window arithmetic, submission retries and cadence. Changes for REQ-027/045 window
    //   terms, buffering or REQ-016. Does not own accepted evidence, encoding, the screencast or host readings.
    //   Construction is inert; the protected frame buffer is the sink Operates_BrowserSessions calls.
    public sealed class BrowserFramesAndResourceSamplesOptions
    {
        // [Constraint] The temporary frame root is also the volume the resource series samples for free disk.
        public BrowserFramesAndResourceSamplesOptions(string temporaryRoot, TimeProvider time) { TemporaryRoot = temporaryRoot; Time = time; }
        public string TemporaryRoot { get; }
        public TimeProvider Time { get; }
    }

    public static class BrowserFramesAndResourceSamplesBox
    {
        public static ICaptureControl Create(BrowserFramesAndResourceSamplesOptions options, IEvidenceIntake intake, IVideoJobs jobs, IFrameStreamControl frames, IHostObservation observation, IOwnedProcessRead owned, IInvocationRead invocations, IAuthorityRead authority, IExecutionWriteTail writeTail)
        {
            TimeProvider time = options.Time;
            BuffersAndProtects_TemporaryFrames.UnitFactory.Create(options.TemporaryRoot, writeTail, time, out BuffersAndProtects_TemporaryFrames.IFrameProtection protection, out IFrameSink sink, out BuffersAndProtects_TemporaryFrames.IWindowFrames windows);
            Submits_CapturedEvidence.IEvidenceSubmission submission = Submits_CapturedEvidence.UnitFactory.Create(intake, jobs, windows, time);
            Samples_MachineAndOwnProcessResources.ISeriesControl series = Samples_MachineAndOwnProcessResources.UnitFactory.Create(observation, submission, owned, time);
            return Conducts_CaptureLifecycle.UnitFactory.Create(protection, sink, windows, Calculates_FailureWindows.UnitFactory.Create(), submission, series, frames, invocations, authority, options.TemporaryRoot, time);
        }

        // [Constraint] the later writer's view of the same temporary store, for removing an ended execution's leftovers
        //   (REQ-007).
        public static ITemporaryFrameCleanup CreateCleanup(BrowserFramesAndResourceSamplesOptions options, IExecutionWriteTail writeTail)
        {
            return BuffersAndProtects_TemporaryFrames.UnitFactory.CreateCleanup(options.TemporaryRoot, writeTail, options.Time);
        }
    }
}
