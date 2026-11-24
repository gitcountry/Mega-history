//◆ Scope: Counts retry pauses and invokes the case's step without waiting.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Translates_FixtureCalls;

namespace Mega.Tests.TestRunnerIntegration.Connects_FitSharpToRuntime.Translates_FixtureCalls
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
