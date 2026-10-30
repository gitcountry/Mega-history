// ◆ Construction surface of unit Launches_PrivateRuntimeHost (box Connects_FitSharpToRuntime): inert wiring of its own
//   components and Adapters.
using System;
using Mega.TestExecution.Controls_OwnedProcesses;

namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Launches_PrivateRuntimeHost
{
    // [Constraint] used only by Connects_FitSharpToRuntime's box composition, its own unit test and the unit test of
    //   Serves_FitSharpFixture through Create, whose every offer that unit's factory receives (boundary guard MEGA003);
    //   each call builds new instances and forwards no operation.
    public static class UnitFactory
    {
        // [Constraint] the private host launch.
        public static IRuntimeLaunch Create(IOwnedProcessControl processes, IOwnedProcessRead read, string hostImage, TimeProvider time)
        {
            return new PrivateHostLaunch(processes, read, hostImage, time);
        }
    }
}
