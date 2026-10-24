// ◆ One provider frame or degradation event as received.
using System.Collections.Generic;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Derives_ObservationTiming;

namespace Mega.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames
{
    public enum FrameSubscriptionStatus { Active, NotConfigured, Retired, OtherExecution }

    public sealed class FrameSubscriptionReading
    {
        internal FrameSubscriptionReading(FrameSubscriptionStatus status, FrameBounds bounds) { Status = status; Bounds = bounds; }
        public FrameSubscriptionStatus Status { get; }
        // [Constraint] the StartFrames binding's exact bounds; null unless Active.
        public FrameBounds Bounds { get; }
    }

    internal sealed class QueuedFrame
    {
        internal QueuedFrame(FrameEvent frame, long sequence) { Frame = frame; Sequence = sequence; }
        internal FrameEvent Frame { get; }
        internal long Sequence { get; }
    }

    public enum FrameEventKind { Frame, HeldFrame, Degradation }

    public sealed class FrameEvent
    {
        public FrameEvent(FrameEventKind kind, string executionId, SessionRef session, ImmutableArray<byte> jpeg, int width, int height, ObservationTime source, string degradationStage, FrameLoss loss)
        { Loss = loss; Kind = kind; ExecutionId = executionId; Session = session; Jpeg = jpeg; Width = width; Height = height; Source = source; DegradationStage = degradationStage; }
        // [Constraint] mandatory for Degradation, including unknown counts/source; null for ordinary frames. A report
        //   has one observed receipt, not an inferred source time. No free-text field is accumulated without a bound.
        public FrameLoss Loss { get; }
        public FrameEventKind Kind { get; }
        public string ExecutionId { get; }
        public SessionRef Session { get; }
        public ImmutableArray<byte> Jpeg { get; }
        public int Width { get; }
        public int Height { get; }
        // [Constraint] Frame/Held uses FrameOffer.Source's local sample/provenance convention and keeps the tuple
        //   unchanged. Degradation is a notification observation only: Loss is the sole authority for lost occurrence
        //   extent. Neither notification Source nor receipt is used as report extent, cutoff relevance or coverage.
        public ObservationTime Source { get; }
        public string DegradationStage { get; }
    }
}
