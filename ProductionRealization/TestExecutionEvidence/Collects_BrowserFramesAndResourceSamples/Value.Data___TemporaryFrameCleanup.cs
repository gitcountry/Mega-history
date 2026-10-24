// ◆ Recovery cleanup of an ended execution's temporary frames: request, refusal and answer.
using System;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples
{
    public sealed class RemoveFramesRequest
    {
        public RemoveFramesRequest(ExecutionBinding execution, WriterGrant grant, MonotonicCut cut) { Execution = execution; Grant = grant; Cut = cut; }
        public ExecutionBinding Execution { get; }
        // [Constraint] the caller's grant for this execution: holding it establishes that the live host can no longer
        //   write.
        public WriterGrant Grant { get; }
        public MonotonicCut Cut { get; }
    }

    public enum FrameCleanupStatus { Removed, AlreadyAbsent, Incomplete, Unfinished, Refused, Unavailable, Expired, Cancelled }

    public enum FrameCleanupRefusal { None, LiveGrant, StaleGrant, Foreign }

    public sealed class FrameCleanupAnswer
    {
        public FrameCleanupAnswer(FrameCleanupStatus status, int remainingFiles, FrameCleanupRefusal refusal) { Status = status; RemainingFiles = remainingFiles; Refusal = refusal; }
        public FrameCleanupStatus Status { get; }
        public int RemainingFiles { get; }
        public FrameCleanupRefusal Refusal { get; }
    }
}
