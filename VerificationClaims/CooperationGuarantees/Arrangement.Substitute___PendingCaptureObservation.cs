// ◆ Transparent C23 capture observation: every actual request/result is retained by its synchronized local owner.
using System;
using System.Threading;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;

namespace Mega.Tests.CooperationGuarantees
{
    internal sealed class PendingCaptureObservation : ICaptureControl
    {
        private readonly ICaptureControl _inner;
        private readonly PendingJobAttributionCase _owner;
        internal PendingCaptureObservation(ICaptureControl inner, PendingJobAttributionCase owner) { _inner = inner; _owner = owner; }
        public CaptureAnswer StartCapture(StartCaptureRequest request, CancellationToken cancellation) { _owner.NoteCaptureStart(request); return _inner.StartCapture(request, cancellation); }
        public BoundaryAnswer RecordCommandBoundary(BoundaryRequest request, CancellationToken cancellation) { return _inner.RecordCommandBoundary(request, cancellation); }
        public CaptureStopAnswer StopCaptureSources(StopCaptureSourcesRequest request) { return _inner.StopCaptureSources(request); }
        public RetireCaptureAnswer RetireCapture(RetireCaptureRequest request, CancellationToken cancellation)
        {
            long course = _owner.EnterRetirement(request);
            try
            {
                RetireCaptureAnswer answer = _inner.RetireCapture(request, cancellation);
                _owner.LeaveRetirement(course, answer, null);
                return answer;
            }
            catch (Exception failure) { _owner.LeaveRetirement(course, null, failure); throw; }
        }
    }
}
