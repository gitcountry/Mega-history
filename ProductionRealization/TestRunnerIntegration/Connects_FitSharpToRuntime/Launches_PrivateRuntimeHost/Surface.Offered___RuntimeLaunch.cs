//◆ Launches one private runtime host and retains its exact cleanup duty.
//◆ Best-known arts: exact process ownership; separation of responsibilities.
//◇ Minimal sufficiency: launch and release only; no host supervisor.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;

namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Launches_PrivateRuntimeHost
{
    public interface IRuntimeLaunch
    {
        //◆ Precondition: once per fixture; reserve startup/cleanup ownership before resources can appear.
        //◆  Before Started publication, a failed start cleans only its own child; after Started publication cleanup is
        //◆  passive exact-exit pin release, never rollback by kill. The owner drives it even with no later fixture call
        //◆  or Dispose hook.
        RuntimeLaunchAnswer Start(string scriptIdentity, LaunchBootstrap bootstrap, MonotonicCut cut, CancellationToken cancellation);

        //◆ close Start admission and observe/join this launch's setup, exact-pin use and cleanup activity
        //◆  within this call's cut. Owed does not cancel the autonomous cleanup or block the next-test release gate;
        //◆  Retired only when all setup, publication, native/control activity and owned wake/disposal resources
        //◆  actually joined.
        RuntimeLaunchRetireAnswer Retire(MonotonicCut cut, CancellationToken cancellation);
    }

}
