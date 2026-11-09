//◆ Scope:        Exposes one bounded pause before a permitted runtime re-ask.
//◆ Best-known arts: cooperative waiting; bounded backoff.
//◇ Minimal sufficiency: wait only; retry eligibility remains the fixture protocol's.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Serves_FitSharpFixture
{
    internal interface IRetryPause
    {
        //◆ Duty:
        //◆   Actor:      Retry pause.
        //◆   Do:         Wait on the supplied clock until the first of one bounded interval, cut lapse or caller
        //◆               withdrawal.

        //◆ Duty:
        //◆   When:       After the pause returns.
        //◆   Actor:      Retry caller.
        //◆   Do:         Check elapsed time again before re-asking under the same cut.
        void Pause(MonotonicCut cut, CancellationToken cancellation);
    }
}
