//◆ One exact merged job's selected frame bindings and the native verification observation; no durable completion claim.
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
namespace Mega.TestExecutionEvidence.Encodes_EvidenceVideos
{
    public enum VideoProcessingStatus { Verified, Pending, Irrecoverable, Busy, Refused, Uncertain, Unavailable, Expired, Cancelled }

    //◆ Persisted rule for this encoder's single video track with declared Baseline AVC, named here at its own
    //◆  producer. Already recorded artifacts carry these exact bytes, so a changed rule would take a new id.
    public sealed class VideoRules
    {
        private VideoRules() { }
        public const string Mp4V1RuleId = "mp4-mega-encoder-layout-v1";
    }

    //◆ AttemptEnded is one attempt's own custody, and nothing else: that attempt's native session reached a
    //◆  terminal ending, its own scratch has an ESTABLISHED absence, its exclusion hold is back with the port
    //◆  that granted it, and the answering unit retains no session, slot or turn of it. Nothing acts.
    //◆ It states nothing about the JOB: no verified output, no irrecoverable cause and no claim about a later
    //◆  attempt. The job is still Pending, and its standing is authored only where a terminal fact is recorded.
    //◆ What a caller may do with it, and only with it: drop a reservation it holds for THAT job's attempt. An
    //◆  unconfirmed scratch removal is NOT this reason - it keeps the narrower thing owed and says Unknown -
    //◆  and NativeTail keeps its own meaning, a possibly acting call whose tail is retained.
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
        //◆ This field's whole meaning, for every consumer of it.
        //◆ Exactly the frame-source losses the caller's own Evidence prefix ESTABLISHED: the extent of each gap
        //◆  whose producer stated BrowserFrames as its origin and whose kind is Missing. It is not every loss this
        //◆  execution may have suffered, and it is NOT filtered to this job's windows: which of these extents
        //◆  falls inside a window is the consumer's own interval judgment.
        //◆ Empty therefore means "none of THOSE established extents", never that the job was loss-free. A gap of
        //◆  unknown kind, or one whose origin was never established, is deliberately absent here and stays in the
        //◆  gap rows for assessment to treat conservatively; a consumer may not read this array's emptiness as
        //◆  completeness.
        //◆ A default array is a caller that states nothing at all, which this request may not carry: it is refused
        //◆  rather than read as none. A caller may NOT use default to mean "unknown gaps exist", because that
        //◆  refuses the encode forever.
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
