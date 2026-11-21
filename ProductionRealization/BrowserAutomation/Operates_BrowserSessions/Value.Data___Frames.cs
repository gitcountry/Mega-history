//◆ Scope: Carries frame-admission snapshots, offers and retirement standing across the capture seam.
using System;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;

namespace Mega.BrowserAutomation.Operates_BrowserSessions
{
    public sealed class FrameAdmissionSnapshot
    {
        public FrameAdmissionSnapshot(long admittedThrough, bool unnumberedImageMayRemain)
        { AdmittedThrough = admittedThrough; UnnumberedImageMayRemain = unnumberedImageMayRemain; }
        public long AdmittedThrough { get; }
        public bool UnnumberedImageMayRemain { get; }
    }

    public sealed class FrameBounds
    {
        public FrameBounds(long maxBytes, int maxWidth, int maxHeight, TimeSpan cadence, int jpegQuality) { MaxBytes = maxBytes; MaxWidth = maxWidth; MaxHeight = maxHeight; Cadence = cadence; JpegQuality = jpegQuality; }
        public long MaxBytes { get; }
        public int MaxWidth { get; }
        public int MaxHeight { get; }
        public TimeSpan Cadence { get; }
        public int JpegQuality { get; }
    }

    public enum VerificationImageStanding { Captured, Expired, Unavailable, Unknown }

    public sealed class VerificationImageAnswer
    {
        public VerificationImageAnswer(VerificationImageStanding standing, SessionRef session = null,
            ObservationTime observed = null, ImmutableArray<byte> jpeg = default)
        { Standing = standing; Session = session; Observed = observed; Jpeg = jpeg; }
        public VerificationImageStanding Standing { get; }
        public SessionRef Session { get; }
        public ObservationTime Observed { get; }
        public ImmutableArray<byte> Jpeg { get; }
    }

    public sealed class StartFramesRequest
    {
        public StartFramesRequest(ExecutionBinding binding, FrameBounds bounds, MonotonicCut cut) { Binding = binding; Bounds = bounds; Cut = cut; }
        public ExecutionBinding Binding { get; }
        public FrameBounds Bounds { get; }
        public MonotonicCut Cut { get; }
    }

    public enum FrameLossStage { Provider, Ingress, TemporaryStorage }
    public enum FrameLossGroup { Ordinary, Cutoff }
    //◆ BoundInference:
    //◆   From:       FramingRefused
    //◆   Warrants:   Consumer representation checks rejected the bytes. Distinguish capacity and storage failures with
    //◆               the stage and flags. Value 4 remains unused.
    //◆ BoundInference:
    //◆   From:       StartUnconfirmed
    //◆   Warrants:   Provider could not establish attachment; its report supplies neither source nor count. This
    //◆               establishes no missing interval, process death or failure trigger.
    //◆ BoundInference:
    //◆   From:       UnorderedCutoff
    //◆   Warrants:   Cutoff membership or cadence accounting was unestablished. Count and source completeness state
    //◆               whether any particular lost sample was established; the flag alone establishes none.
    [Flags]
    public enum FrameLossReason { None = 0, Full = 1, Oversize = 2, Provider = 8, OverBound = 16, WriteFailed = 32, UnorderedCutoff = 64, FramingRefused = 128, StartUnconfirmed = 256 }
    //◆ Invariant:    Loss counts saturate and lose CountComplete on overflow or unknown count. SourceComplete requires
    //◆               every extent comparable; endpoints are an envelope. Keep receipt brackets separate from source,
    //◆               and never widen ordinary loss with cutoff uncertainty. Provider reports keep actual reported
    //◆               extent; storage uses represented sample points. Ingress can bound one failed selection by its
    //◆               sampled wait's earliest receipt and refused head or cutoff; that cutoff is not a sampled point.
    //◆               The count is not the number of callbacks sampled out. Provider stage text adds omitted bytes only.
    public sealed class FrameLoss
    {
        public FrameLoss(FrameLossStage stage, FrameLossGroup group, FrameLossReason reasons, long knownCount, bool countComplete, long reports,
            long unknownCountReports, long knownSourceCount, bool sourceComplete, ObservationTime firstSource,
            ObservationTime lastSource, ObservationTime firstReceipt, ObservationTime lastReceipt, long omittedStageBytes)
        { Stage = stage; Group = group; Reasons = reasons; KnownCount = knownCount; CountComplete = countComplete; Reports = reports;
          UnknownCountReports = unknownCountReports; KnownSourceCount = knownSourceCount; SourceComplete = sourceComplete;
          FirstSource = firstSource; LastSource = lastSource; FirstReceipt = firstReceipt; LastReceipt = lastReceipt; OmittedStageBytes = omittedStageBytes; }
        public FrameLossStage Stage { get; }
        public FrameLossGroup Group { get; }
        public FrameLossReason Reasons { get; }
        public long KnownCount { get; }
        public bool CountComplete { get; }
        public long Reports { get; }
        public long UnknownCountReports { get; }
        public long KnownSourceCount { get; }
        public bool SourceComplete { get; }
        public ObservationTime FirstSource { get; }
        public ObservationTime LastSource { get; }
        public ObservationTime FirstReceipt { get; }
        public ObservationTime LastReceipt { get; }
        public long OmittedStageBytes { get; }
    }

    //◆ Invariant:    The sink receives JPEGs only. Degradation travels in final loss summaries.
    public enum FrameOfferKind { Frame, HeldFrame }

    public sealed class FrameOffer
    {
        public FrameOffer(FrameOfferKind kind, string executionId, SessionRef session, ImmutableArray<byte> jpeg, int width, int height, ObservationTime source, long sequence)
        { Sequence = sequence; Kind = kind; ExecutionId = executionId; Session = session; Jpeg = jpeg; Width = width; Height = height; Source = source; }
        public long Sequence { get; }
        public FrameOfferKind Kind { get; }
        public string ExecutionId { get; }
        public SessionRef Session { get; }
        public ImmutableArray<byte> Jpeg { get; }
        public int Width { get; }
        public int Height { get; }
        //◆ Invariant:    Frame and HeldFrame use ReceiptTick as the local sample point for membership, nearest still,
        //◆               cutoff, lost slots and represented video timing. Keep original image provenance unchanged,
        //◆               including for a held repeat. For the sample ObservationTime use ReceiptTick as the known
        //◆               source, same domain and precision, Point, and unavailable source UTC.
        //◆ Invariant:    The host supplies the producing clock domain at the first session stamp. Copies and worker
        //◆               reads preserve that domain. A held sample is a new sampled occurrence with old image
        //◆               provenance; receipt never implies external event time.
        public ObservationTime Source { get; }
    }

    public enum SinkAnswer { Accepted, OverBound, Closed, Unavailable }
    public enum FrameControlStatus { Started, Degraded, Refused, Expired, Cancelled }

    public sealed class FrameControlAnswer
    {
        public FrameControlAnswer(FrameControlStatus status, BrowserRefusal refusal) { Status = status; Refusal = refusal; }
        public FrameControlStatus Status { get; }
        public BrowserRefusal Refusal { get; }
    }

    //◆ Invariant:    Retirement is an unskippable nonblocking request. The stream owns progress without a caller cut.
    public sealed class RetireFramesRequest
    {
        public RetireFramesRequest(ExecutionBinding binding, ObservationTime captureCutoff) { Binding = binding; CaptureCutoff = captureCutoff; }
        public ObservationTime CaptureCutoff { get; }
        public ExecutionBinding Binding { get; }
    }

    public enum FrameRetireStatus { Retired, Owed }
    public enum FrameOwedStage { None, Callbacks, Delivery }

    public sealed class FrameRetireAnswer
    {
        public FrameRetireAnswer(FrameRetireStatus status, long delivered, long discarded, FrameOwedStage owed, ImmutableArray<FrameLoss> losses) { Status = status; Delivered = delivered; Discarded = discarded; Owed = owed; Losses = losses; }
        public FrameRetireStatus Status { get; }
        public long Delivered { get; }
        //◆ BoundInference:
        //◆   From:       Discarded
        //◆   Warrants:   Counts refused events and candidates actually discarded, including supersedes and cutoff
        //◆               discards. Buffered arrival alone adds nothing. This count is neither evidence loss total nor
        //◆               coverage.
        public long Discarded { get; }
        public FrameOwedStage Owed { get; }
        //◆ BoundInference:
        //◆   From:       Retired loss summaries
        //◆   Warrants:   Immutable Provider Ordinary, Ingress Ordinary and Ingress Cutoff summaries. Present empty
        //◆               establishes no reported loss. Default on an unfinished answer leaves the loss result
        //◆               unestablished.
        public ImmutableArray<FrameLoss> Losses { get; }
    }
}
