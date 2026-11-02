//◆ Serves authenticated runtime requests and reports retirement to its root.
//◆ Best-known arts: interface segregation; authenticated IPC.
//◇ Minimal sufficiency: one host-side channel; no general request router.
using System.Threading;

namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime
{
    public interface IScriptServer
    {
        //◆ StartServing [REQ-002, REQ-014]: Accept only the authenticated exact peer over a bounded framed
        //◆  channel and dispatch to run control.
        ServeAnswer StartServing(ServeRequest request, CancellationToken cancellation);

        //◆ RetireServer [REQ-034]: Answer Retired only after the runner's connection is gone, frame
        //◆  admission is closed and the run control answered Retired (it owns nothing more and its Workers are joined),
        //◆  so the process may exit; otherwise Owed within the budget; never a runner acknowledgement, a terminal or a
        //◆  gate release; write nothing after release.
        ServeRetireAnswer Retire(ServeRetireRequest request, CancellationToken cancellation);
    }
}
