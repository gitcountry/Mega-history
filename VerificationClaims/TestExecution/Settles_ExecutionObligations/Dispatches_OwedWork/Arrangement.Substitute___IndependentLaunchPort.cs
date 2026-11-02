//◆ Scripts the one independent-launch port this kick receives and can hold its call open.
//◆ Best-known arts: recording test double; deterministic rendezvous rather than timing.
//◇ Minimal sufficiency: one bounded hold and one scripted answer; no clock, queue or worker simulation.
using System;
using System.Threading;
using Mega.TestExecution.Controls_OwnedProcesses;

namespace Mega.Tests.TestExecution.Settles_ExecutionObligations.Dispatches_OwedWork
{
    //◆ A scripted port, not a real launch: nothing is created, pinned or identified here, so no case using it
    //◆ claims an operating-system launch or an actual worker. It counts its calls, retains the exact arguments
    //◆ and cut it was given, answers one scripted result, and can hold the call inside the port until the case
    //◆ releases it, which is how a nonblocking kick and an unended call are observed without relying on timing.
    internal sealed class HeldIndependentLaunch : IIndependentLaunch, IDisposable
    {
        //◆ Every hold ends: a case that fails before releasing cannot leave the launch call blocked for ever.
        private static readonly TimeSpan HoldBound = TimeSpan.FromSeconds(30);
        private readonly ManualResetEventSlim _release = new ManualResetEventSlim(true);
        private readonly ManualResetEventSlim _entered = new ManualResetEventSlim(false);
        private readonly object _gate = new object();
        private int _calls;
        private bool _returned;
        private IndependentLaunchRequest _received;

        internal IndependentLaunchResult Result { get; set; }
        //◆ When set, the one call throws instead of answering, which is the port failure a launch activity must
        //◆ absorb rather than end unobserved.
        internal bool Throws { get; set; }
        internal int Calls { get { lock (_gate) return _calls; } }
        internal IndependentLaunchRequest Received { get { lock (_gate) return _received; } }

        //◆ Hold before the kick; the call then waits in the port until Release.
        internal void Hold() { _release.Reset(); }
        internal void Release() { _release.Set(); }
        //◆ Waits until the launch call has actually entered the port, so a case never asserts about a call that
        //◆ has not started; false means it never arrived.
        internal bool AwaitEntered() { return _entered.Wait(HoldBound); }

        public IndependentLaunchResult LaunchIndependent(IndependentLaunchRequest request,
            CancellationToken cancellation)
        {
            lock (_gate)
            {
                _calls++;
                _received = request;
            }
            _entered.Set();
            try
            {
                _release.Wait(HoldBound);
                if (Throws) throw new InvalidOperationException("scripted independent-launch port failure");
                return Result;
            }
            finally
            {
                lock (_gate) _returned = true;
            }
        }

        //◆ Only the arrangement owning this port disposes it, once a retirement positively observed its launch
        //◆ call ended. A call that has not returned keeps both gates retained: this port never disposes a gate a
        //◆ waiter may still be inside, and never leans on the subject absorbing that failure for it.
        public void Dispose()
        {
            lock (_gate)
            {
                if (_calls != 0 && !_returned) return;
            }
            _release.Dispose();
            _entered.Dispose();
        }
    }
}
