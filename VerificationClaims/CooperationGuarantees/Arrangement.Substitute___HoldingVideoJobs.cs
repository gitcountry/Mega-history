// ◆ A consumer-owned wrapper of the real video-job port for the encoder box in a cooperation: it delegates every call
//   to the real inventory and, once, keeps the encoder's call that recorded the Processing attempt inside the port
//   until the case releases it.
using System;
using System.Threading;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;

namespace Mega.Tests.CooperationGuarantees
{
    // [Constraint] Not a product hook: the inventory is the real one and has already committed and answered the
    //   Processing progress (the job is durably Processing with an open attempt and its scratch duty) when the call is
    //   kept; what is held is the encoder's own caller, as a slow reply from storage would hold it. Armed once, it
    //   holds the first Processing commit that was Accepted or Existing. Every hold is bounded: it releases itself
    //   after HoldBound, and the case's cleanup releases it, so a failed case never leaves the encoder blocked; Expired
    //   reports that the bound, not the case, released it.
    internal sealed class HoldingVideoJobs : IVideoJobs, IDisposable
    {
        internal static readonly TimeSpan HoldBound = TimeSpan.FromSeconds(60);
        private readonly IVideoJobs _inner;
        private readonly ManualResetEventSlim _held = new ManualResetEventSlim(false);
        private readonly ManualResetEventSlim _release = new ManualResetEventSlim(false);
        private int _armed;
        private int _expired;

        internal HoldingVideoJobs(IVideoJobs inner)
        {
            _inner = inner;
        }

        internal void Arm()
        {
            Interlocked.Exchange(ref _armed, 1);
        }

        // [Constraint] true once the encoder's Processing call is being held.
        internal bool AwaitHeld(TimeSpan bound)
        {
            return _held.Wait(bound);
        }

        internal void Release()
        {
            _release.Set();
        }

        internal bool Expired { get { return Volatile.Read(ref _expired) == 1; } }

        // [Constraint] The case disposes these owned waits only after its dispatch has joined (or never started),
        //   so no held port call can still use them. Release alone does not retire their handles.
        public void Dispose()
        {
            try { _held.Dispose(); }
            finally { _release.Dispose(); }
        }

        public JobAnswer AcceptVideoWork(JobRequest request, CancellationToken cancellation)
        {
            return _inner.AcceptVideoWork(request, cancellation);
        }

        public ProgressAnswer RecordWorkProgress(ProgressRequest request, CancellationToken cancellation)
        {
            ProgressAnswer answer = _inner.RecordWorkProgress(request, cancellation);
            if (request != null && request.Kind == ProgressKind.Processing && answer != null && (answer.Status == AcceptStatus.Accepted || answer.Status == AcceptStatus.Existing) && Interlocked.CompareExchange(ref _armed, 0, 1) == 1)
            {
                _held.Set();
                if (!_release.Wait(HoldBound)) Interlocked.Exchange(ref _expired, 1);
            }
            return answer;
        }

        public RetireInputsAnswer RetireInputs(RetireInputsRequest request, CancellationToken cancellation)
        {
            return _inner.RetireInputs(request, cancellation);
        }
    }
}
