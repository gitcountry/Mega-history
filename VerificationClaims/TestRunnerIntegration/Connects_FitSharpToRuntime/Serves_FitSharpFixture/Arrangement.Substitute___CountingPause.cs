// ◆ A retry pause that waits for nothing: it counts each pause and runs the case's own step, such as advancing the
//   case's clock past a budget.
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
