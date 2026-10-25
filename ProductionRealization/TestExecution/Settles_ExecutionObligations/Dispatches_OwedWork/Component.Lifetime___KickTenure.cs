// ◆ Caller-side kick: at most one admitted independent worker launch at a time, off the caller's path, and its own
//   retirement.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;

namespace Mega.TestExecution.Settles_ExecutionObligations.Dispatches_OwedWork
{
    // [Constraint] Lifetime: Open, then Closed by Retire (terminal, never reopened). One attempt slot: Kick admits an
    //   attempt only while Open and the slot is empty, stamps the attempt's one cut from LaunchBudget at admission
    //   (never restamped) and runs IIndependentLaunch.LaunchIndependent on this owner's own activity, so the caller
    //   never waits; otherwise Busy or Closed, and nothing is admitted or remembered for that request. A finished
    //   attempt replaces the one retained result and advances the finished count, then frees the slot. Retire closes
    //   admission first, then joins the admitted attempt within the caller's own cut and token: Retired once it has
    //   returned, otherwise Owed; it never waits for the launched worker, its census or any video.
    // [Constraint] Excludes: deciding what work is owed, writing anything, or coalescing different requests into one
    //   dispatch.
    internal sealed class KickTenure : IWorkKick, IKickRetirement
    {
        private readonly IIndependentLaunch _launch;
        private readonly WorkerLaunchTerms _terms;
        private readonly TimeProvider _time;

        internal KickTenure(IIndependentLaunch launch, WorkerLaunchTerms terms, TimeProvider time)
        {
            _launch = launch;
            _terms = terms;
            _time = time;
        }

        public KickAnswer Kick(KickRequest request) { throw new NotImplementedException(); }
        public KickRetireAnswer Retire(MonotonicCut cut, CancellationToken cancellation) { throw new NotImplementedException(); }
    }
}
