//◆ Wait for explicitly selected executions under one original budget without starting recovery or evidence work.
//◆ Best-known arts: bounded polling; separation of observation and mutation.
//◇ Minimal sufficiency: readiness determines the four documented exits; no monitor service is introduced.
using System.Threading;
namespace Mega.TestExecutionReview.Serves_ReviewReads
{
    public interface IFinalWait
    {
        //◆ Exit0 means every selected execution has verified local final review, even failed automation or degraded
        //◆ evidence.
        //◆ Exit1 is terminal finalization failure; Exit2 is invalid/discovery/report failure.
        //◆ Exit3 is unresolved/cancelled or zero-budget nonempty.
        //◆ Precedence is 2,1,3,0; explicit empty selection is Exit0.
        //◆ Wait expiry never changes outcome or discards work.
        FinalWaitAnswer Wait(FinalWaitRequest request, CancellationToken cancellation);
    }
}
