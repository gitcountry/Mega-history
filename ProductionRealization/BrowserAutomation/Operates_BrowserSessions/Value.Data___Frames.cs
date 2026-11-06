//◆ Frame offers to the consumer's sink and the stream's control answers.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;

namespace Mega.BrowserAutomation.Operates_BrowserSessions
{
    public sealed class FrameBounds
    {
        public FrameBounds(long maxBytes, int maxWidth, int maxHeight, TimeSpan cadence, int jpegQuality) { MaxBytes = maxBytes; MaxWidth = maxWidth; MaxHeight = maxHeight; Cadence = cadence; JpegQuality = jpegQuality; }
        public long MaxBytes { get; }
        public int MaxWidth { get; }
        public int MaxHeight { get; }
        public TimeSpan Cadence { get; }
        public int JpegQuality { get; }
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
    //◆ FramingRefused: the consumer's own representation rules rejected the bytes, distinct from a declared
    //◆  bound (OverBound), its capacity (Full) and a failed or unfinished retention (WriteFailed). Value 4 stays
    //◆  unused. Flags states the bitset these values already were; a reader reports the stage with the cause
    //◆  rather than treating a combined integer as a diagnosis.
    //◆ StartUnconfirmed: a capture attachment this provider could not establish, so that session's capture is
    //◆  unestablished. It is the one distinction provider stage text could not carry, because a summary omits
    //◆  that text and counts only its bytes. It never states a lost frame, a missing interval, a process death
    //◆  or an automation failure, and it is no degradation trigger: it accompanies Provider on a report whose
    //◆  count and source stay unknown, and a reader that treats it as a counted loss is reading it wrong.
    [Flags]
    public enum FrameLossReason { None = 0, Full = 1, Oversize = 2, Provider = 8, OverBound = 16, WriteFailed = 32, UnorderedCutoff = 64, FramingRefused = 128, StartUnconfirmed = 256 }
    //◆ counters/flags of actually observed losses, never a synthesized screenshot count. Counts saturate;
    //◆  CountComplete becomes false on a countless report or overflow. SourceComplete only when every contribution has
    //◆  a comparable observed source: First/Last are then an envelope, never an exact missing interval. Partial known
    //◆  source extent is retained separately from the receipt bracket. Provider marks only that a provider report
    //◆  contributed; provider stage text is omitted and its bytes counted. A summary contains fixed fields, no growing
    //◆  reason string. Group separates Ordinary pipeline loss from Ingress Cutoff ordering uncertainty; they never
    //◆  widen each other's envelope. Ingress/TemporaryStorage First/LastSource are the lost sample's represented point
    //◆  (FrameOffer.Source convention), not the image's older production time. Provider First/LastSource are the actual
    //◆  reported loss extent, never a notification time; incomplete/unmapped extent stays incomplete rather than
    //◆  inventing a sampled occurrence.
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

    //◆ sink offers contain JPEGs only; degradation stays at ingress and in final loss summaries.
    public enum FrameOfferKind { Frame, HeldFrame }

    public sealed class FrameOffer
    {
        public FrameOffer(FrameOfferKind kind, string executionId, SessionRef session, ImmutableArray<byte> jpeg, int width, int height, ObservationTime source, long sequence)
        { Sequence = sequence; Kind = kind; ExecutionId = executionId; Session = session; Jpeg = jpeg; Width = width; Height = height; Source = source; }
        //◆ increasing admission mark for a JPEG; assigned by ingress, preserved by the single delivery
        //◆  activity.
        public long Sequence { get; }
        public FrameOfferKind Kind { get; }
        public string ExecutionId { get; }
        public SessionRef Session { get; }
        public ImmutableArray<byte> Jpeg { get; }
        public int Width { get; }
        public int Height { get; }
        //◆ canonical local frame-sample convention, for BOTH Frame and HeldFrame. SourceTick/SourceKnown
        //◆  and source UTC retain the image's actual production provenance (Held: the original), which may be old or
        //◆  unknown. ReceiptTick is the independently observed local receipt/cadence sampling point in ClockDomain,
        //◆  stamped at that occurrence and never re-timed by queue, delivery, storage or acceptance. Membership,
        //◆  nearest-before still, cutoff, inline lost-slot extent and represented video timing all use that SAMPLE
        //◆  point, not image provenance. To compare/store this local sample point as ObservationTime: SourceKnown=true,
        //◆  SourceTick=ReceiptTick, same ClockDomain/Precision, Point; clear image-source UTC to Unavailable (no sample
        //◆  UTC is established by it). Preserve the original tuple unchanged beside the Held flag through
        //◆  buffer/index/SourceOccurrence. This is a real Mega-local sampled occurrence, never a generic rule inferring
        //◆  external event time from receipt. A later sample of an old image remains a distinct Held occurrence, not a
        //◆  claim that a fresh image was produced.
        //◆ ClockDomain is the host's producing clock context (the ClockDomain of
        //◆  IHostObservation.ReadClock().Observed, read at the session's first stamp, never at construction); a stored,
        //◆  copied or worker-read frame keeps it, so two frames of one source stay comparable in any reader.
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

    //◆ no cut: retirement is a nonblocking request whose progress the stream owns, so nothing the caller
    //◆  holds can skip or bound it.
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
        //◆ every non-Accepted IngressAnswer; diagnostic only, never a loss count or evidence of coverage.
        public long Discarded { get; }
        public FrameOwedStage Owed { get; }
        //◆ immutable final Provider Ordinary/Ingress Ordinary/Ingress Cutoff summaries only on Retired;
        //◆  empty then means observed no such loss. A non-Retired default array is not an observation of none. Equal
        //◆  retirement retries keep identical summaries.
        public ImmutableArray<FrameLoss> Losses { get; }
    }
}
