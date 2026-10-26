// ◆ A capture control that keeps every command boundary it receives and answers it as capture would accept it.
using System;
using System.Collections.Generic;
using System.Threading;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;

namespace Mega.Tests.TestExecution.Controls_LiveExecution.Executes_AuthoredLines
{
    // [Constraint] a Start answers Protected and an ending phase Released. Starting, stopping and retiring capture
    //   belong to the lifecycle, never to a line, so they fail the case.
    internal sealed class RecordingCapture : ICaptureControl
    {
        private readonly object _gate = new object();
        private readonly CallLog _log;
        internal readonly List<BoundaryRequest> Boundaries = new List<BoundaryRequest>();

        internal RecordingCapture(CallLog log)
        {
            _log = log;
        }

        public BoundaryAnswer RecordCommandBoundary(BoundaryRequest request, CancellationToken cancellation)
        {
            lock (_gate) Boundaries.Add(request);
            _log.Add("capture:" + request.Phase);
            return new BoundaryAnswer(request.Phase == BoundaryPhase.Start ? BoundaryStatus.Protected : BoundaryStatus.Released, null, null);
        }

        public CaptureAnswer StartCapture(StartCaptureRequest request, CancellationToken cancellation)
        {
            throw new InvalidOperationException("a line never starts capture");
        }

        public CaptureStopAnswer StopCaptureSources(StopCaptureSourcesRequest request)
        {
            throw new InvalidOperationException("a line never stops capture sources");
        }

        public RetireCaptureAnswer RetireCapture(RetireCaptureRequest request, CancellationToken cancellation)
        {
            throw new InvalidOperationException("a line never retires capture");
        }
    }
}
