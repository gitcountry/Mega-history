// ◆ Controlled history, recovery-record and authority neighbours for the reconciliation unit: each operation answers
//   from its scripted function and records its call.
using System;
using System.Collections.Generic;
using System.Threading;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;

namespace Mega.Tests.TestExecution.Settles_ExecutionObligations.Reconciles_ExecutionsAsLaterWriter
{
    internal sealed class ScriptedAuthority : IExecutionAuthority
    {
        private readonly NeighbourCalls _calls;
        internal ScriptedAuthority(NeighbourCalls calls) { _calls = calls; }
        internal Func<AcquireRequest, AcquireResult> OnAcquire { get; set; }
        internal Func<ReleaseRequest, ReleaseResult> OnRelease { get; set; }

        public AcquireResult Acquire(AcquireRequest request, CancellationToken cancellation) { _calls.Add("Acquire", request, cancellation); return OnAcquire(request); }
        public ReleaseResult Release(ReleaseRequest request, CancellationToken cancellation) { _calls.Add("Release", request, cancellation); return OnRelease(request); }
    }

    internal sealed class ScriptedHistory : IExecutionRead
    {
        private readonly NeighbourCalls _calls;
        internal ScriptedHistory(NeighbourCalls calls) { _calls = calls; }
        internal Func<ReadExecutionRequest, ReadExecutionResult> OnRead { get; set; }
        internal List<ExecutionReadCursor> Released { get; } = new List<ExecutionReadCursor>();

        public ReadExecutionResult ReadExecution(ReadExecutionRequest request, CancellationToken cancellation) { _calls.Add("ReadExecution", request, cancellation); return OnRead(request); }
        public void ReleaseRead(ExecutionReadCursor cursor) { Released.Add(cursor); }
    }

    internal sealed class ScriptedRecoveryRecord : IExecutionRecoveryRecord
    {
        private readonly NeighbourCalls _calls;
        internal ScriptedRecoveryRecord(NeighbourCalls calls) { _calls = calls; }
        internal Func<BoundaryLossRequest, BoundaryLossAnswer> OnBoundaryLoss { get; set; }
        internal Func<CloseRecordingRequest, CloseRecordingAnswer> OnClose { get; set; }
        internal Func<LifecycleRequest, LifecycleAnswer> OnCleanup { get; set; }
        internal Func<LifecycleRequest, LifecycleAnswer> OnProcessObservation { get; set; }

        public BoundaryLossAnswer RecordBoundaryLoss(BoundaryLossRequest request, CancellationToken cancellation) { _calls.Add("RecordBoundaryLoss", request, cancellation); return OnBoundaryLoss(request); }
        public CloseRecordingAnswer CloseCommandRecording(CloseRecordingRequest request, CancellationToken cancellation) { _calls.Add("CloseCommandRecording", request, cancellation); return OnClose(request); }
        public LifecycleAnswer RecordRecoveredCleanup(LifecycleRequest request, CancellationToken cancellation) { _calls.Add("RecordRecoveredCleanup", request, cancellation); return OnCleanup(request); }
        public LifecycleAnswer RecordRecoveredProcessObservation(LifecycleRequest request, CancellationToken cancellation) { _calls.Add("RecordRecoveredProcessObservation", request, cancellation); return OnProcessObservation(request); }
    }
}
