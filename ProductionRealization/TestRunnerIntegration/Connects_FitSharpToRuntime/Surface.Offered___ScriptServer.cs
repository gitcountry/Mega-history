//◆ Scope:        Serves authenticated runtime requests and reports retirement to its root.
//◆ Best-known arts: interface segregation; authenticated IPC.
//◇ Minimal sufficiency: one host-side channel; no general request router.
using System.Threading;

namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime
{
    public interface IScriptServer
    {
        //◆ StartServing [REQ-002, REQ-014]
        //◆ Duty:
        //◆   Actor:      Script server.
        //◆   Do:         Accept only the authenticated exact peer over the bounded framed channel and dispatch its
        //◆               requests to run control.
        ServeAnswer StartServing(ServeRequest request, CancellationToken cancellation);

        //◆ RetireServer [REQ-034]
        //◆ Meaning:
        //◆   From:       Retired.
        //◆   Warrants:   The runner connection is gone, frame admission closed, and run control retired with its
        //◆               workers joined. The host process may exit.
        //◆   Excludes:   Runner acknowledgement, terminal outcome or gate release.

        //◆ Duty:
        //◆   Actor:      Script server.
        //◆   Do:         Return Owed within the budget while a retirement prerequisite remains unconfirmed. Write
        //◆               nothing after release.
        ServeRetireAnswer Retire(ServeRetireRequest request, CancellationToken cancellation);
    }
}
