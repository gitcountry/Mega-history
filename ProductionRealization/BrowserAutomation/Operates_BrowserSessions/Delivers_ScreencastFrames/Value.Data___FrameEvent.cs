//◆ Scope:        Carry a provider frame or degradation event and the decoded sample selected from it.
using System.Collections.Immutable;
using Mega.SharedPrimitives.Derives_ObservationTiming;

namespace Mega.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames
{
    public enum FrameSubscriptionStatus { Active, NotConfigured, Retired, OtherExecution }

    public sealed class FrameSubscriptionReading
    {
        public FrameSubscriptionReading(FrameSubscriptionStatus status, FrameBounds bounds) { Status = status; Bounds = bounds; }
        public FrameSubscriptionStatus Status { get; }
        //◆ Meaning:
        //◆   From:       Active subscription
        //◆   Warrants:   The exact StartFrames binding’s bounds. Other standings carry null.
        public FrameBounds Bounds { get; }
    }

    //◆ Meaning:
    //◆   From:       Decoded sample
    //◆   Warrants:   Dimensions are read from its image bytes. Default Image and 0 × 0 mean decode unavailable.
    //◆   Excludes:   Provider-reported size or requested bounds.
    public sealed class DecodedFrameSample
    {
        public DecodedFrameSample(ImmutableArray<byte> image, int width, int height) { Image = image; Width = width; Height = height; }
        public ImmutableArray<byte> Image { get; }
        public int Width { get; }
        public int Height { get; }
    }

    internal sealed class QueuedFrame
    {
        internal QueuedFrame(FrameEvent frame, DecodedFrameSample sample, long sequence) { Frame = frame; Sample = sample; Sequence = sequence; }
        internal FrameEvent Frame { get; }
        internal DecodedFrameSample Sample { get; }
        internal long Sequence { get; }
    }

    public enum FrameEventKind { Frame, HeldFrame, Degradation }

    public sealed class FrameEvent
    {
        public FrameEvent(FrameEventKind kind, string executionId, SessionRef session, string encoded, ObservationTime source, string degradationStage, FrameLoss loss)
        { Loss = loss; Kind = kind; ExecutionId = executionId; Session = session; Encoded = encoded; Source = source; DegradationStage = degradationStage; }
        //◆ Precondition: Degradation carries Loss, including unknown counts or source. Ordinary frames carry null Loss.
        //◆               Free text remains bounded.
        public FrameLoss Loss { get; }
        public FrameEventKind Kind { get; }
        public string ExecutionId { get; }
        public SessionRef Session { get; }
        //◆ Invariant:    A frame event owns copied base64 text, never the SDK message. Ingress uses a decoded size
        //◆               bound before allocating; only selection decodes. Degradation has null text.
        public string Encoded { get; }
        //◆ Meaning:
        //◆   From:       Event timing
        //◆   Warrants:   Frame/Held preserves FrameOffer.Source’s sample and provenance. For Degradation, Loss alone
        //◆               supplies occurrence extent.
        //◆   Excludes:   The notification receipt as loss extent, cutoff relevance or coverage.
        public ObservationTime Source { get; }
        public string DegradationStage { get; }
    }
}
