// ◆ A scripted capture control (ICaptureControl): start, the early source stop and retirement answers as queued.
using System;
using System.Collections.Generic;
using System.Threading;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;

namespace Mega.Tests.TestExecution.Controls_LiveExecution.Conducts_ExecutionLifecycle
{
    // [Constraint] queued answers first, then Started, Stopped and Retired with nothing deferred or acting.
    internal sealed class ScriptedCapture : ICaptureControl
    {
        private readonly object _gate = new object();
        private readonly CallJournal _journal;
        private readonly Queue<CaptureStatus> _starts = new Queue<CaptureStatus>();
        private readonly Queue<CaptureStopStatus> _stops = new Queue<CaptureStopStatus>();
        private readonly Queue<RetireCaptureAnswer> _retires = new Queue<RetireCaptureAnswer>();
        private readonly List<StartCaptureRequest> _startRequests = new List<StartCaptureRequest>();
        private readonly List<StopCaptureSourcesRequest> _stopRequests = new List<StopCaptureSourcesRequest>();
        private readonly List<RetireCaptureRequest> _retireRequests = new List<RetireCaptureRequest>();

        internal ScriptedCapture(CallJournal journal) { _journal = journal; }

        internal StartCaptureRequest[] StartRequests { get { lock (_gate) return _startRequests.ToArray(); } }
        internal StopCaptureSourcesRequest[] StopRequests { get { lock (_gate) return _stopRequests.ToArray(); } }
        internal RetireCaptureRequest[] RetireRequests { get { lock (_gate) return _retireRequests.ToArray(); } }

        internal void QueueStart(params CaptureStatus[] answers)
        {
            lock (_gate) foreach (CaptureStatus answer in answers) _starts.Enqueue(answer);
        }

        internal void QueueStop(params CaptureStopStatus[] answers)
        {
            lock (_gate) foreach (CaptureStopStatus answer in answers) _stops.Enqueue(answer);
        }

        internal void QueueRetire(params RetireCaptureAnswer[] answers)
        {
            lock (_gate) foreach (RetireCaptureAnswer answer in answers) _retires.Enqueue(answer);
        }

        public CaptureAnswer StartCapture(StartCaptureRequest request, CancellationToken cancellation)
        {
            _journal.Add("StartCapture");
            lock (_gate)
            {
                _startRequests.Add(request);
                CaptureStatus status = _starts.Count > 0 ? _starts.Dequeue() : CaptureStatus.Started;
                return new CaptureAnswer(status, null, status == CaptureStatus.Degraded ? "Series" : null);
            }
        }

        public CaptureStopAnswer StopCaptureSources(StopCaptureSourcesRequest request)
        {
            _journal.Add("StopCaptureSources");
            lock (_gate)
            {
                _stopRequests.Add(request);
                CaptureStopStatus status = _stops.Count > 0 ? _stops.Dequeue() : CaptureStopStatus.Stopped;
                return new CaptureStopAnswer(status, status == CaptureStopStatus.Owed ? CaptureOwedStage.Series : CaptureOwedStage.None, true);
            }
        }

        public RetireCaptureAnswer RetireCapture(RetireCaptureRequest request, CancellationToken cancellation)
        {
            _journal.Add("RetireCapture");
            lock (_gate)
            {
                _retireRequests.Add(request);
                if (_retires.Count > 0) return _retires.Dequeue();
                return new RetireCaptureAnswer(RetireCaptureStatus.Retired, CaptureOwedStage.None, 0, 0, 0, 0, 0, 0, true);
            }
        }

        public BoundaryAnswer RecordCommandBoundary(BoundaryRequest request, CancellationToken cancellation) { throw new NotSupportedException("the line owner records boundaries, never the lifecycle"); }
    }
}
