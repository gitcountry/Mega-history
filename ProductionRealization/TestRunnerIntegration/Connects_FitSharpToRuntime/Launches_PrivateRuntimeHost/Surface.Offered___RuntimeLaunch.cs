//◆ Scope:        Launches one private runtime host and retains its exact cleanup duty.
//◆ Best-known arts: exact process ownership; separation of responsibilities.
//◇ Minimal sufficiency: launch and release only; no host supervisor.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Launches_PrivateRuntimeHost
{
    public interface IRuntimeLaunch
    {
        //◆ Precondition: Start is called once per fixture.

        //◆ Duty:
        //◆   Actor:      Launch owner.
        //◆   Do:         Reserve startup and cleanup before resources can appear. Before publishing Started, clean only
        //◆               the failed launch's exact child. After publishing Started, retain passive exact-pin release
        //◆               and keep driving it even without a later fixture call or Dispose.
        RuntimeLaunchAnswer Start(string scriptIdentity, LaunchBootstrap bootstrap, MonotonicCut cut, CancellationToken cancellation);

        //◆ Duty:
        //◆   Actor:      Launch owner.
        //◆   Do:         Close Start admission and observe setup, exact-pin use and cleanup within this call's cut.

        //◆ Meaning:
        //◆   From:       Retired.
        //◆   Warrants:   All setup, publication, native/control activity and wake/disposal resources joined.

        //◆ Meaning:
        //◆   From:       Owed.
        //◆   Warrants:   Autonomous cleanup continues.
        //◆   Excludes:   A reason to block the next-test release gate.
        RuntimeLaunchRetireAnswer Retire(MonotonicCut cut, CancellationToken cancellation);
    }

}
