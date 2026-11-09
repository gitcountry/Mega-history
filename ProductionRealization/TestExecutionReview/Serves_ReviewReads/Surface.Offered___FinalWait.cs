//◆ Scope:        Wait for explicit executions under one original budget without starting recovery or evidence work.
//◆ Best-known arts: bounded polling; separation of observation and mutation.
//◇ Minimal sufficiency: readiness determines the four documented exits; no monitor service is introduced.
using System.Threading;
namespace Mega.TestExecutionReview.Serves_ReviewReads
{
    public interface IFinalWait
    {
        //◆ Meaning:
        //◆   From:       Exit 0.
        //◆   Warrants:   Every selected execution has verified local final review, or the selection was explicitly
        //◆               empty.
        //◆   Excludes:   Automation success or complete evidence.
        //◆ Meaning:
        //◆   From:       Exit 1.
        //◆   Warrants:   At least one execution has terminal finalization failure.
        //◆ Meaning:
        //◆   From:       Exit 2.
        //◆   Warrants:   Selection, discovery or report failed.
        //◆ Meaning:
        //◆   From:       Exit 3.
        //◆   Warrants:   The deadline or cancellation left the selection unresolved. A zero-budget nonempty selection
        //◆               is unresolved.
        //◆ Invariant:    Mixed selection uses precedence 2, 1, 3, 0. Expiry leaves automation outcome and pending work
        //◆               intact.
        FinalWaitAnswer Wait(FinalWaitRequest request, CancellationToken cancellation);
    }
}
