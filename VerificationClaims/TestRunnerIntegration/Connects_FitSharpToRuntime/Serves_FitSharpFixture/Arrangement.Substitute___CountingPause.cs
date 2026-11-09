//◆ Scope:        Counts retry pauses and invokes the case's step without waiting.
//◆ Best-known arts: deterministic collaborator substitute.
//◇ Minimal sufficiency: no sleep or timer; the case advances its own clock.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Serves_FitSharpFixture;

namespace Mega.Tests.TestRunnerIntegration.Connects_FitSharpToRuntime.Serves_FitSharpFixture
{
    internal sealed class CountingPause : IRetryPause
    {
        internal int Pauses;
        internal Action OnPause;

        public void Pause(MonotonicCut cut, CancellationToken cancellation)
        {
            Pauses++;
            if (OnPause != null) OnPause();
        }
    }
}
