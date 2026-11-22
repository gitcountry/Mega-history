//◆ Scope: Offers authored frames to the real capture sink and supplies controlled admission snapshots.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;

namespace Mega.Tests.CooperationGuarantees
{
    internal sealed class OfferingFrameStream : IFrameStreamControl
    {
        private IFrameSink sink;
        private long lastOffered;
        internal bool UnnumberedImageMayRemain { get; set; }
        internal FrameControlStatus StartAnswer { get; set; } = FrameControlStatus.Started;

        public FrameControlAnswer StartFrames(StartFramesRequest request, IFrameSink admittedSink,
            CancellationToken cancellation)
        {
            if (sink != null) throw new InvalidOperationException("Frame stream started twice.");
            if (StartAnswer != FrameControlStatus.Started)
                return new FrameControlAnswer(StartAnswer, BrowserRefusal.UnsupportedProperty);
            sink = admittedSink;
            return new FrameControlAnswer(FrameControlStatus.Started, default(BrowserRefusal));
        }

        internal SinkAnswer Offer(FrameOffer frame)
        {
            if (sink == null || frame.Sequence <= lastOffered)
                throw new InvalidOperationException("The offer requires a started sink and an increasing mark.");
            lastOffered = frame.Sequence;
            return sink.Offer(frame);
        }

        public bool TryReadFirstFrameActivity(ExecutionBinding binding, out ObservationTime first)
        { first = null; return false; }

        public FrameAdmissionSnapshot ReadAdmission(ExecutionBinding binding) { return new FrameAdmissionSnapshot(lastOffered, UnnumberedImageMayRemain); }

        public FrameRetireAnswer RetireFrames(RetireFramesRequest request)
        {
            sink = null;
            UnnumberedImageMayRemain = false;
            return new FrameRetireAnswer(FrameRetireStatus.Retired, 0L, 0L, FrameOwedStage.None,
                ImmutableArray<FrameLoss>.Empty);
        }
    }
}
