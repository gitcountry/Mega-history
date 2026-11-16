//◆ Scope: Carry exact selected frame bindings and a native verification observation for one merged job.
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
namespace Mega.TestExecutionEvidence.Encodes_EvidenceVideos
{
    public enum VideoProcessingStatus { Verified, Pending, Irrecoverable, Busy, Refused, Uncertain, Unavailable, Expired, Cancelled }

    //◆ Invariant:    Both rules require a single Baseline AVC video track. V1 uses one sample per represented
    //◆               interval. V2 splits a final interval over one second to reserve a closing sample.
    public sealed class VideoRules
    {
        private VideoRules() { }
        public const string Mp4V1RuleId = "mp4-mega-encoder-layout-v1";
        public const string Mp4V2RuleId = "mp4-mega-encoder-layout-v2";
    }

    //◆ BoundInference:
    //◆   From:       Pending with AttemptEnded.
    //◆   Warrants:   The exact attempt's session ended, scratch absence is established, exclusion was returned, and the
    //◆               unit holds no turn, slot or session for it. The caller may drop that attempt's reservation.
    //◆               This answer carries no verified output or irrecoverable cause. Recorded terminal facts own
    //◆               terminal job standing.
    //◆   LeavesOpen: The standing of another attempt.
    //◆ BoundInference:
    //◆   From:       Unconfirmed scratch removal after the session ends.
    //◆   Warrants:   Unknown. The narrower removal remains owed.
    //◆ BoundInference:
    //◆   From:       NativeTail.
    //◆   Warrants:   The exact possibly acting call remains held.
    //◆ Invariant:    Append new public pending reasons without changing existing ordinals. Do not introduce a switch
    //◆               over this enum.
    public enum VideoPendingReason { None, Cpu, Disk, EncoderBusy, Sharing, IoFailure, Unknown, NativeTail, AttemptEnded }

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
        //◆ BoundInference:
        //◆   From:       A present Losses array.
        //◆   Warrants:   Each established Missing gap in the caller's Evidence prefix whose recorded origin is
        //◆               BrowserFrames. Consumers judge which extents reach their own windows. An empty array
        //◆               establishes none of those extents.
        //◆   LeavesOpen: Whether the extents cover all losses. Unknown-kind and unknown-origin gaps remain in Evidence
        //◆               for conservative assessment.
        //◆ Precondition:
        //◆   Requires:   An explicitly present Losses array. A default array is refused and cannot stand for unknown
        //◆               gaps.
        //◆   By:         The processing caller.
        public ImmutableArray<MissingExtent> Losses { get; }
        public VideoSpecification Specification { get; }
        public CaptureTerms Capture { get; }
        //◆ Precondition:
        //◆   Requires:   The exact execution's frozen PolicyTerms.Admission, including thresholds and exclusion scope.
        //◆               Absence remains unknown.
        //◆   By:         The processing caller.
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
            : this(binding, job, windows, specification, capture, attemptId, outputRelativePath, cut,
                VideoRules.Mp4V1RuleId) { }

        public VideoVerificationRequest(ExecutionBinding binding, VideoJob job, ImmutableArray<WindowFact> windows,
            VideoSpecification specification, CaptureTerms capture, string attemptId, string outputRelativePath,
            MonotonicCut cut, string qualificationRule)
        { Binding = binding; Job = job; Windows = windows; Specification = specification;
          Capture = capture; AttemptId = attemptId; OutputRelativePath = outputRelativePath; Cut = cut;
          QualificationRule = qualificationRule; }
        public ExecutionBinding Binding { get; }
        public VideoJob Job { get; }
        public ImmutableArray<WindowFact> Windows { get; }
        public VideoSpecification Specification { get; }
        public CaptureTerms Capture { get; }
        public string AttemptId { get; }
        public string OutputRelativePath { get; }
        public string QualificationRule { get; }
        public MonotonicCut Cut { get; }
    }
}
