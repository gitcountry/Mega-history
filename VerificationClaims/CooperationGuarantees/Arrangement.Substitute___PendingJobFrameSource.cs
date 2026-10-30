// ◆ C23's synchronous, case-owned JPEG source; no browser/provider activity is claimed.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.Tests.CooperationGuarantees
{
    // [Constraint] The case offers one freshly generated JPEG at actual host-clock readings. Each Offer returns
    //   before the case offers another. Retirement closes admission without waiting for an acting sink call; its
    //   immutable final mark remains readable. This substitutes source delivery, never capture or inventory.
    internal sealed class PendingJobFrameSource : IFrameStreamControl
    {
        private readonly object _gate = new object();
        private readonly ImmutableArray<byte> _jpeg;
        private readonly int _width, _height;
        private IFrameSink _sink;
        private ExecutionBinding _binding;
        private bool _retiring;
        private int _acting, _starts;
        private long _admitted, _delivered;

        internal PendingJobFrameSource(ImmutableArray<byte> jpeg, int width, int height) { _jpeg = jpeg; _width = width; _height = height; }
        internal int Starts { get { lock (_gate) return _starts; } }
        internal long Offered { get { lock (_gate) return _admitted; } }
        internal bool Stopping { get { lock (_gate) return _retiring; } }

        public FrameControlAnswer StartFrames(StartFramesRequest request, IFrameSink sink, CancellationToken cancellation)
        {
            if (cancellation.IsCancellationRequested) return new FrameControlAnswer(FrameControlStatus.Cancelled, BrowserRefusal.None);
            if (request == null || request.Binding == null || request.Bounds == null || sink == null) return new FrameControlAnswer(FrameControlStatus.Refused, BrowserRefusal.None);
            if (request.Cut.Lapsed(TimeProvider.System.GetElapsedTime(request.Cut.EntryTimestamp))) return new FrameControlAnswer(FrameControlStatus.Expired, BrowserRefusal.None);
            lock (_gate)
            {
                if (_retiring || _jpeg.Length > request.Bounds.MaxBytes || _width > request.Bounds.MaxWidth || _height > request.Bounds.MaxHeight) return new FrameControlAnswer(FrameControlStatus.Refused, BrowserRefusal.None);
                if (_binding != null && !Same(_binding, request.Binding)) return new FrameControlAnswer(FrameControlStatus.Refused, BrowserRefusal.None);
                if (_binding == null) { _binding = request.Binding; _sink = sink; _starts++; }
                return new FrameControlAnswer(FrameControlStatus.Started, BrowserRefusal.None);
            }
        }

        internal bool Offer(ObservationTime observed)
        {
            IFrameSink sink;
            FrameOffer offer;
            lock (_gate)
            {
                if (_retiring) return false;
                if (_binding == null || _sink == null || observed == null) throw new InvalidOperationException("C23 frame source was not started or stamped");
                sink = _sink;
                offer = new FrameOffer(FrameOfferKind.Frame, _binding.ExecutionId, null, _jpeg, _width, _height, observed, ++_admitted);
                _acting++;
            }
            try
            {
                SinkAnswer answer = sink.Offer(offer);
                if (answer != SinkAnswer.Accepted) throw new InvalidOperationException("C23 actual capture sink did not retain its JPEG: " + answer);
                lock (_gate) _delivered++;
                return true;
            }
            finally { lock (_gate) _acting--; }
        }

        public long ReadAdmitted(ExecutionBinding binding) { lock (_gate) return Same(_binding, binding) ? _admitted : 0; }

        public FrameRetireAnswer RetireFrames(RetireFramesRequest request)
        {
            lock (_gate)
            {
                if (_binding != null && (request == null || !Same(_binding, request.Binding))) throw new InvalidOperationException("C23 frame retirement named another binding");
                _retiring = true;
                return _acting == 0
                    ? new FrameRetireAnswer(FrameRetireStatus.Retired, _delivered, 0, FrameOwedStage.None, ImmutableArray<FrameLoss>.Empty)
                    : new FrameRetireAnswer(FrameRetireStatus.Owed, _delivered, 0, FrameOwedStage.Delivery, default(ImmutableArray<FrameLoss>));
            }
        }

        private static bool Same(ExecutionBinding a, ExecutionBinding b)
        {
            return a != null && b != null && string.Equals(a.Root.Identity, b.Root.Identity, StringComparison.Ordinal) && string.Equals(a.ExecutionId, b.ExecutionId, StringComparison.Ordinal) && string.Equals(a.ActivationId, b.ActivationId, StringComparison.Ordinal);
        }
    }
}
