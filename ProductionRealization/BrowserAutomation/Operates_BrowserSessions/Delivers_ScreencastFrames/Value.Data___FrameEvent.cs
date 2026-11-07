//◆ One provider frame or degradation event as received, and the decoded sample a selected frame carries.
using System.Collections.Generic;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Derives_ObservationTiming;

namespace Mega.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames
{
    public enum FrameSubscriptionStatus { Active, NotConfigured, Retired, OtherExecution }

    public sealed class FrameSubscriptionReading
    {
        public FrameSubscriptionReading(FrameSubscriptionStatus status, FrameBounds bounds) { Status = status; Bounds = bounds; }
        public FrameSubscriptionStatus Status { get; }
        //◆ the StartFrames binding's exact bounds; null unless Active.
        public FrameBounds Bounds { get; }
    }

    //◆ the decoded image of one selected candidate: Image missing (IsDefault) means the encoded sample could
    //◆  not be decoded, and the pixel size is then 0 x 0. Width/Height are read from the image itself, never from
    //◆  the provider message or the requested bounds.
    public sealed class DecodedFrameSample
    {
        public DecodedFrameSample(ImmutableArray<byte> image, int width, int height) { Image = image; Width = width; Height = height; }
        public ImmutableArray<byte> Image { get; }
        public int Width { get; }
        public int Height { get; }
    }

    //◆ one admitted frame: the received event, the decoded image it was admitted on and its admission mark.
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
        //◆ mandatory for Degradation, including unknown counts/source; null for ordinary frames. A report
        //◆  has one observed receipt, not an inferred source time. No free-text field is accumulated without a bound.
        public FrameLoss Loss { get; }
        public FrameEventKind Kind { get; }
        public string ExecutionId { get; }
        public SessionRef Session { get; }
        //◆ the provider's own base64 JPEG text, owned by this event: the callback copies it out of the
        //◆  provider message, so nothing of that message is retained. Its decoded byte count bounds admission before
        //◆  anything is decoded or copied; the image itself exists only for a selected frame. Null for Degradation.
        public string Encoded { get; }
        //◆ Frame/Held uses FrameOffer.Source's local sample/provenance convention and keeps the tuple
        //◆  unchanged. Degradation is a notification observation only: Loss is the sole authority for lost occurrence
        //◆  extent. Neither notification Source nor receipt is used as report extent, cutoff relevance or coverage.
        public ObservationTime Source { get; }
        public string DegradationStage { get; }
    }
}
