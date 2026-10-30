//◆ Inert construction of the private runtime host launch.
using System;
using Mega.TestExecution.Controls_OwnedProcesses;

namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Launches_PrivateRuntimeHost
{
    //◆ used only by Connects_FitSharpToRuntime's box composition or this unit's own unit test
    //◆  (boundary guard MEGA003); each call builds new instances and forwards no operation.
    public static class UnitFactory
    {
        public static IRuntimeLaunch Create(IOwnedProcessControl processes, IOwnedProcessRead read, string hostImage, TimeProvider time)
        {
            return new PrivateHostLaunch(processes, read, hostImage, time);
        }
    }
}
