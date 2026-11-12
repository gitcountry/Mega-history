//◆ Scope: Constructs private-host launch from exact process-control and observation capabilities.
using System;
using Mega.TestExecution.Controls_OwnedProcesses;

namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Launches_PrivateRuntimeHost
{
    public static class UnitFactory
    {
        public static IRuntimeLaunch Create(IOwnedProcessControl processes, IOwnedProcessRead read, string hostImage, TimeProvider time)
        {
            return new PrivateHostLaunch(processes, read, hostImage, time);
        }
    }
}
