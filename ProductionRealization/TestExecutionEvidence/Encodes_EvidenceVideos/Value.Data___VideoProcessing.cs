//◆ The processing request and its closed answer.
using System;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;

namespace Mega.TestExecutionEvidence.Encodes_EvidenceVideos
{
    public sealed class ProcessVideoRequest
    {
        public ProcessVideoRequest(WriterGrant grant, JobRef job, MonotonicCut cut) { Grant = grant; Job = job; Cut = cut; }
        public WriterGrant Grant { get; }
        public JobRef Job { get; }
        public MonotonicCut Cut { get; }
    }

    public enum VideoProcessingStatus { Completed, Pending, Irrecoverable, Busy, Refused, Uncertain, StaleAuthority, Unavailable, Expired, Cancelled }

    public sealed class VideoProcessingAnswer
    {
        public VideoProcessingAnswer(VideoProcessingStatus status, EvidenceReference verifiedOutput, PendingReason pending, string irrecoverableReason, CleanupOutcome? scratch)
        { Status = status; VerifiedOutput = verifiedOutput; Pending = pending; IrrecoverableReason = irrecoverableReason; Scratch = scratch; }
        public VideoProcessingStatus Status { get; }
        public EvidenceReference VerifiedOutput { get; }
        public PendingReason Pending { get; }
        public string IrrecoverableReason { get; }
        //◆ the established outcome of removing this job's scratch once the job is terminal: after its accepted
        //◆  Completed or Irrecoverable commit, or for a terminal job's open EncoderScratch duty (Removed, AlreadyAbsent
        //◆  or Remaining); null when no removal was attempted. The caller records it against the job's EncoderScratch
        //◆  duty.
        public CleanupOutcome? Scratch { get; }
    }
}
