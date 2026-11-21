//◆ Scope: Offer the case's exact frames through the real capture sink and expose their ingress marks.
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

        public FrameControlAnswer StartFrames(StartFramesRequest request, IFrameSink admittedSink,
            CancellationToken cancellation)
        {
            if (sink != null) throw new InvalidOperationException("Frame stream started twice.");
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

        public FrameAdmissionSnapshot ReadAdmission(ExecutionBinding binding) { return new FrameAdmissionSnapshot(lastOffered, false); }

        public FrameRetireAnswer RetireFrames(RetireFramesRequest request)
        {
            sink = null;
            return new FrameRetireAnswer(FrameRetireStatus.Retired, 0L, 0L, FrameOwedStage.None,
                ImmutableArray<FrameLoss>.Empty);
        }
    }
}
