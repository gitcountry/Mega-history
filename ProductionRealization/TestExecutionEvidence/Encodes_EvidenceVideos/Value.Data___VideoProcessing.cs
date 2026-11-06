//◆ One exact merged job's selected frame bindings and the native verification observation; no durable completion claim.
using System;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
namespace Mega.TestExecutionEvidence.Encodes_EvidenceVideos
{
    public enum VideoProcessingStatus { Verified, Pending, Irrecoverable, Busy, Refused, Uncertain, Unavailable, Expired, Cancelled }

    public enum VideoPendingReason { None, Cpu, Disk, EncoderBusy, Sharing, IoFailure, Unknown, NativeTail }

    public enum CleanupOutcome { Removed, AlreadyAbsent, Remaining, RemovalUnconfirmed }

    public sealed class ProcessVideoRequest
    {
        public ProcessVideoRequest(
            ExecutionBinding binding,
            VideoJob job,
            ImmutableArray<WindowFact> windows,
            ImmutableArray<MissingExtent> losses,
            VideoSpecification specification,
            CaptureTerms capture,
            AdmissionTerms admission,
            string attemptId,
            string scratchLocator,
            MonotonicCut cut)
        {
            Binding = binding;
            Job = job;
            Windows = windows;
            Losses = losses;
            Specification = specification;
            Capture = capture;
            Admission = admission;
            AttemptId = attemptId;
            ScratchLocator = scratchLocator;
            Cut = cut;
        }
        public ExecutionBinding Binding { get; }
        public VideoJob Job { get; }
        public ImmutableArray<WindowFact> Windows { get; }
        //◆ The final established source losses overlapping this job's own windows, as the caller already recorded
        //◆  them. An empty array is the caller's statement that it observed none; a default array is unestablished
        //◆  loss, which this request may not carry, so it is refused rather than read as none.
        //◇ Required because an encode that cannot tell "no loss observed" from "loss never established" would let
        //◇ a successful output stand in for footage nobody established was there.
        public ImmutableArray<MissingExtent> Losses { get; }
        public VideoSpecification Specification { get; }
        public CaptureTerms Capture { get; }
        //◆ this exact execution's frozen PolicyTerms.Admission, carried unchanged: the thresholds and the
        //◆  exclusion scope encoding admission decides by. Absent stays unknown through the admission contract,
        //◆  never a default and never another execution's settings.
        public AdmissionTerms Admission { get; }
        public string AttemptId { get; }
        public string ScratchLocator { get; }
        public MonotonicCut Cut { get; }
    }

    public sealed class VideoProcessingAnswer
    {
        public VideoProcessingAnswer(
            VideoProcessingStatus status,
            VerifiedVideoCandidate verifiedOutput,
            VideoPendingReason pending,
            string irrecoverableReason,
            CleanupOutcome? scratch)
        {
            Status = status;
            VerifiedOutput = verifiedOutput;
            Pending = pending;
            IrrecoverableReason = irrecoverableReason;
            Scratch = scratch;
        }
        public VideoProcessingStatus Status { get; }
        public VerifiedVideoCandidate VerifiedOutput { get; }
        public VideoPendingReason Pending { get; }
        public string IrrecoverableReason { get; }
        public CleanupOutcome? Scratch { get; }
    }

    public sealed class VerifiedVideoCandidate
    {
        public VerifiedVideoCandidate(string locator, ContentBinding content) { Locator = locator; Content = content; }
        public string Locator { get; }
        public ContentBinding Content { get; }
    }

    public sealed class VideoVerificationRequest
    {
        public VideoVerificationRequest(ExecutionBinding binding, VideoJob job, ImmutableArray<WindowFact> windows,
            VideoSpecification specification, CaptureTerms capture, string attemptId, string outputRelativePath,
            MonotonicCut cut)
        { Binding = binding; Job = job; Windows = windows; Specification = specification;
          Capture = capture; AttemptId = attemptId; OutputRelativePath = outputRelativePath; Cut = cut; }
        public ExecutionBinding Binding { get; }
        public VideoJob Job { get; }
        public ImmutableArray<WindowFact> Windows { get; }
        public VideoSpecification Specification { get; }
        public CaptureTerms Capture { get; }
        public string AttemptId { get; }
        public string OutputRelativePath { get; }
        public MonotonicCut Cut { get; }
    }
}
