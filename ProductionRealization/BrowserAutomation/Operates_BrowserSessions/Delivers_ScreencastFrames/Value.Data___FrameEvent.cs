//◆ Scope: Carries frame and degradation events, decoded samples, and subscription standing.
using System.Collections.Immutable;
using Mega.SharedPrimitives.Derives_ObservationTiming;

namespace Mega.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames
{
    public enum FrameSubscriptionStatus { Active, NotConfigured, Retired, OtherExecution }

    public sealed class FrameSubscriptionReading
    {
        public FrameSubscriptionReading(FrameSubscriptionStatus status, FrameBounds bounds) { Status = status; Bounds = bounds; }
        public FrameSubscriptionStatus Status { get; }
        //◆ BoundInference:
        //◆   From:       Active subscription
        //◆   Warrants:   The exact StartFrames binding’s bounds. Other standings carry null.
        public FrameBounds Bounds { get; }
    }

    //◆ BoundInference:
    //◆   From:       Decoded sample
    //◆   Warrants:   Dimensions come from the decoded bytes, independent of reported size or requested bounds. Default
    //◆               Image and 0 × 0 mean decode unavailable.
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
            : this(kind, executionId, session, encoded, source, degradationStage, loss, 0) { }
        public FrameEvent(FrameEventKind kind, string executionId, SessionRef session, string encoded, ObservationTime source, string degradationStage, FrameLoss loss, long restart)
        { Loss = loss; Kind = kind; ExecutionId = executionId; Session = session; Encoded = encoded; Source = source; DegradationStage = degradationStage; Restart = restart; }
        //◆ Precondition: Degradation carries Loss, including unknown counts or source. Ordinary frames carry null Loss.
        //◆               Free text remains bounded.
        public FrameLoss Loss { get; }
        public FrameEventKind Kind { get; }
        public string ExecutionId { get; }
        public SessionRef Session { get; }
        //◆ Invariant:    A frame event owns copied base64 text, never the SDK message. Ingress uses a decoded size
        //◆               bound before allocating; only selection decodes. Degradation has null text.
        public string Encoded { get; }
        //◆ BoundInference:
        //◆   From:       Event timing
        //◆   Warrants:   Frame/Held preserves the sample and image provenance. For Degradation, Loss alone supplies
        //◆               occurrence extent. Its notification receipt establishes no extent, cutoff relevance or
        //◆               coverage.
        public ObservationTime Source { get; }
        public string DegradationStage { get; }
        //◆ BoundInference:
        //◆   From:       Restart
        //◆   Warrants:   The provider's restart ordinal when the callback entered: 0 initially, and a provider-wide
        //◆               higher ordinal after each restart reservation.
        //◆   LeavesOpen: Which cast captured the picture. Chrome can deliver an earlier encode after a restart;
        //◆               its current native id does not identify that capture. Sample points remain local receipts.
        public long Restart { get; }
    }
}
