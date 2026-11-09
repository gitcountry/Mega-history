//◆ Scope:        Scripts the one independent-launch port this kick receives and can hold its call open.
//◆ Best-known arts: recording test double; deterministic rendezvous rather than timing.
//◇ Minimal sufficiency: one bounded hold and one scripted answer; no clock, queue or worker simulation.
using System;
using System.Threading;
using Mega.TestExecution.Controls_OwnedProcesses;

namespace Mega.Tests.TestExecution.Settles_ExecutionObligations.Dispatches_OwedWork
{
    //◆ Scope:
    //◆   Owns:       Record exact launch arguments and cut, return the scripted result and hold the call at an
    //◆               observable rendezvous.
    //◆   Excludes:   Operating-system launch, worker identity and process custody.
    internal sealed class HeldIndependentLaunch : IIndependentLaunch, IDisposable
    {
        private static readonly TimeSpan HoldBound = TimeSpan.FromSeconds(30);
        private readonly ManualResetEventSlim _release = new ManualResetEventSlim(true);
        private readonly ManualResetEventSlim _entered = new ManualResetEventSlim(false);
        private readonly object _gate = new object();
        private int _calls;
        private bool _returned;
        private IndependentLaunchRequest _received;

        internal IndependentLaunchResult Result { get; set; }
        internal bool Throws { get; set; }
        internal int Calls { get { lock (_gate) return _calls; } }
        internal IndependentLaunchRequest Received { get { lock (_gate) return _received; } }

        internal void Hold() { _release.Reset(); }
        internal void Release() { _release.Set(); }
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

        //◆ Duty:
        //◆   Actor:      The owning arrangement.
        //◆   Do:         Dispose both gates only after retirement positively observed the launch call end. Retain both
        //◆               gates while a waiter can still be inside.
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
