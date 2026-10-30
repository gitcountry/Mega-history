// ◆ Local empty capture protocol, retaining admission and the first cutoff; no real media or samples are claimed.
using System;
using System.Collections.Generic;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;

namespace Mega.Tests.TestRunnerIntegration.Connects_FitSharpToRuntime
{
    internal sealed class PreAcquireCapture : ICaptureControl
    {
        private readonly object _gate = new object();
        private ObservationTime _cutoff;
        private readonly PreAcquireAuthority _authority;
        internal readonly List<StartCaptureRequest> Starts = new List<StartCaptureRequest>();
        internal PreAcquireCapture(PreAcquireAuthority authority) { _authority = authority; }
        public CaptureAnswer StartCapture(StartCaptureRequest request, CancellationToken cancellation)
        {
            CutEnd end = PreAcquireCase.End(request.Cut, cancellation);
            if (end != CutEnd.None) return new CaptureAnswer(CaptureStatus.Cancelled, null, "not admitted");
            PreAcquireCase.Require(_authority.Active(request.Grant), "capture needs own active local grant");
            lock (_gate)
            {
                PreAcquireCase.Require(_cutoff == null, "capture after cutoff");
                Starts.Add(request);
                return new CaptureAnswer(CaptureStatus.Started, null, null);
            }
        }
        public CaptureStopAnswer StopCaptureSources(StopCaptureSourcesRequest request)
        {
            lock (_gate)
            {
                PreAcquireCase.Require(Starts.Count != 0 && PreAcquireCase.Same(Starts[0].Grant.Binding, request.Binding), "foreign capture stop");
                if (_cutoff == null) _cutoff = request.Cutoff;
                return new CaptureStopAnswer(CaptureStopStatus.Stopped, CaptureOwedStage.None, true);
            }
        }
        public RetireCaptureAnswer RetireCapture(RetireCaptureRequest request, CancellationToken cancellation)
        {
            StopCaptureSources(new StopCaptureSourcesRequest(request.Grant.Binding, request.SourceCutoff));
            return new RetireCaptureAnswer(RetireCaptureStatus.Retired, CaptureOwedStage.None, 0, 0, 0, 0, 0, 0, true);
        }
        public BoundaryAnswer RecordCommandBoundary(BoundaryRequest request, CancellationToken cancellation) { throw new InvalidOperationException("no command boundary in this Pair"); }
    }
}
