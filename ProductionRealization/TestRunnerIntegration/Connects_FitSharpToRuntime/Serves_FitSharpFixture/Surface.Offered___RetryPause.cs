//◆ Exposes one bounded pause before a permitted runtime re-ask.
//◆ Best-known arts: cooperative waiting; bounded backoff.
//◇ Minimal sufficiency: wait only; retry eligibility remains the fixture protocol's.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Serves_FitSharpFixture
{
    internal interface IRetryPause
    {
        //◆ returns once one bounded interval has elapsed on the supplied clock, the cut has lapsed or the
        //◆  caller withdrew, whichever comes first; it decides nothing and never extends the cut, and the caller checks
        //◆  elapsed time again before its next ask.
        void Pause(MonotonicCut cut, CancellationToken cancellation);
    }
}
